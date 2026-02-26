using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using AuthPackage.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AuthPackage.Seeder;

public class SuperAdminSeeder<TUser> : IHostedService where TUser : BaseAuthUser, new()
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SuperAdminSeeder<TUser>> _logger;

    public SuperAdminSeeder(IServiceProvider serviceProvider, ILogger<SuperAdminSeeder<TUser>> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<AuthPackageOptions>>().Value;

        if (!options.SuperAdmin.CreateIfNotExists)
        {
            _logger.LogInformation("[SuperAdminSeeder] AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS is false. Skipping.");
            return;
        }

        var userRepo = scope.ServiceProvider.GetRequiredService<IUserRepository<TUser>>();
        var roleRepo = scope.ServiceProvider.GetRequiredService<IRoleRepository>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var auditLogger = scope.ServiceProvider.GetRequiredService<IAuditLogger>();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuthDbContext<TUser>>();

        // Validate required ENV values
        if (string.IsNullOrWhiteSpace(options.SuperAdmin.Password))
        {
            _logger.LogError("[SuperAdminSeeder] AUTH_SUPERADMIN_PASSWORD is not set. Seeder aborted.");
            return;
        }

        if (string.IsNullOrWhiteSpace(options.SuperAdmin.Username) &&
            string.IsNullOrWhiteSpace(options.SuperAdmin.Email))
        {
            _logger.LogError("[SuperAdminSeeder] AUTH_SUPERADMIN_USERNAME or AUTH_SUPERADMIN_EMAIL must be set. Seeder aborted.");
            return;
        }

        // Check if any SuperAdmin role exists
        var superAdminRoleExists = await userRepo.AnyWithRoleAsync(SuperAdminOptions.RoleName);
        if (superAdminRoleExists)
        {
            _logger.LogInformation("[SuperAdminSeeder] SuperAdmin user already exists. Skipping seed.");
            return;
        }

        // Ensure SuperAdmin role exists
        var roleName = SuperAdminOptions.RoleName;
        var existingRole = await roleRepo.GetByNameAsync(roleName.ToUpperInvariant());
        if (existingRole == null)
        {
            existingRole = await roleRepo.CreateAsync(new Role
            {
                Name = roleName,
                NormalizedName = roleName.ToUpperInvariant(),
                Description = "Full system access. Bypasses all permission checks.",
                IsSystem = true,
                CreatedAt = DateTime.UtcNow
            });
            _logger.LogInformation("[SuperAdminSeeder] Created SuperAdmin role.");
        }

        // Hash password (never log it)
        var plainPassword = options.SuperAdmin.Password;
        var passwordHash = passwordHasher.HashPassword(plainPassword);

        // Zero out the plain password from options (best-effort for managed runtime)
        // Note: C# strings are immutable; we null out our reference only.
        plainPassword = null!;

        var superAdmin = new TUser
        {
            UserName = options.SuperAdmin.Username,
            NormalizedUserName = options.SuperAdmin.Username?.Trim().ToUpperInvariant(),
            Email = options.SuperAdmin.Email,
            NormalizedEmail = options.SuperAdmin.Email?.Trim().ToUpperInvariant(),
            PhoneNumber = options.SuperAdmin.Phone,
            NormalizedPhoneNumber = options.SuperAdmin.Phone,
            FullName = "SuperAdmin",
            PasswordHash = passwordHash,
            IsActive = true,
            IsDeleted = false,
            EmailConfirmed = true,
            PhoneNumberConfirmed = !string.IsNullOrEmpty(options.SuperAdmin.Phone),
            CreatedAt = DateTime.UtcNow
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await userRepo.CreateAsync(superAdmin);
            await dbContext.SaveChangesAsync(cancellationToken);

            await roleRepo.AssignRoleToUserAsync(superAdmin.Id, existingRole.Id, null);

            await auditLogger.LogAsync(
                "SuperAdminSeed", true, "User",
                superAdmin.Id.ToString(), null, superAdmin.Id, "SYSTEM", "AuthPackage.Seeder");

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("[SuperAdminSeeder] SuperAdmin user created successfully. UserId={UserId}", superAdmin.Id);
        }
        catch (Exception ex)
        {
            try { await transaction.RollbackAsync(cancellationToken); } catch { }
            _logger.LogError(ex, "[SuperAdminSeeder] Failed to seed SuperAdmin user.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
