using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Zhmdff.Auth.Tests;

/// <summary>The real service graph on a SQLite file. Every <see cref="CallAsync"/> gets its own scope, like an HTTP request.</summary>
public sealed class SqliteAuthHost : IDisposable
{
    public const string Password = "Password123!";
    public static readonly RequestMetadata Metadata = new("127.0.0.1", "test");

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"auth_{Guid.NewGuid():N}.db");
    private readonly ServiceProvider _services;

    public CapturingMailSender Mail { get; } = new();

    public SqliteAuthHost(Action<AuthPackageOptions>? configure = null, Action<IServiceCollection>? register = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Jwt:SecretKey"] = new string('k', 48),
            ["Auth:Jwt:Issuer"] = "test",
            ["Auth:Jwt:Audience"] = "test",
            ["Auth:Database:Provider"] = "sqlite",
            ["Auth:Database:ConnectionString"] = $"Data Source={_dbPath}",
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IMailSender>(_ => Mail);
        register?.Invoke(services);
        services.AddAuthPackageInternal<ZhmdffAuthUser>(config, o =>
        {
            o.PasswordReset.Enabled = true;
            o.PasswordReset.ResendCooldownSeconds = 0;
            o.Password.BcryptWorkFactor = 4;
            configure?.Invoke(o);
        });
        _services = services.BuildServiceProvider();

        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AuthDbContext<ZhmdffAuthUser>>().Database.EnsureCreated();
    }

    public async Task<T> CallAsync<T>(Func<IAuthService<ZhmdffAuthUser>, Task<T>> call)
    {
        using var scope = _services.CreateScope();
        return await call(scope.ServiceProvider.GetRequiredService<IAuthService<ZhmdffAuthUser>>());
    }

    public async Task<T> ServiceAsync<TService, T>(Func<TService, Task<T>> call) where TService : notnull
    {
        using var scope = _services.CreateScope();
        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public async Task<T> DbAsync<T>(Func<AuthDbContext<ZhmdffAuthUser>, Task<T>> call)
    {
        using var scope = _services.CreateScope();
        return await call(scope.ServiceProvider.GetRequiredService<AuthDbContext<ZhmdffAuthUser>>());
    }

    public Task<ZhmdffAuthUser> CreateUserAsync(string email, Action<ZhmdffAuthUser>? configure = null) =>
        DbAsync(db => AddUserAsync(db, email, configure));

    public Task UpdateUserAsync(Guid id, Action<ZhmdffAuthUser> change) => DbAsync(async db =>
    {
        change(await db.Users.SingleAsync(u => u.Id == id));
        return await db.SaveChangesAsync();
    });

    public static async Task<ZhmdffAuthUser> AddUserAsync(AuthDbContext<ZhmdffAuthUser> db, string email, Action<ZhmdffAuthUser>? configure = null)
    {
        var user = new ZhmdffAuthUser
        {
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password, 4),
            IsActive = true,
        };
        configure?.Invoke(user);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    /// <summary>Stores the waiting audit entries like the background service does.</summary>
    public Task FlushAuditAsync() =>
        ActivatorUtilities.CreateInstance<AuditFlushService>(_services).PersistAsync(DrainAudit());

    /// <summary>Audit entries written so far that no background service has stored yet.</summary>
    public List<AuditLog> DrainAudit()
    {
        var logs = new List<AuditLog>();
        var reader = _services.GetRequiredService<System.Threading.Channels.Channel<AuditLog>>().Reader;
        while (reader.TryRead(out var log)) logs.Add(log);
        return logs;
    }

    public Task<ZhmdffAuthUser> GetUserAsync(Guid id) => DbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == id));

    public void Dispose()
    {
        _services.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    public sealed class CapturingMailSender : IMailSender
    {
        public List<string> Codes { get; } = new();
        public List<string> Subjects { get; } = new();
        public bool IsDown { get; set; }

        public Task SendAsync(string to, string subject, string htmlBody)
        {
            if (IsDown) throw new InvalidOperationException("mail server is down");
            Subjects.Add(subject);
            Codes.Add(Regex.Match(htmlBody, @">(\d{6})<").Groups[1].Value);
            return Task.CompletedTask;
        }
    }
}
