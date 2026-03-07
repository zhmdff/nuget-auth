using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using AuthPackage.Core.Entities;
using AuthPackage.Infrastructure.Data;

namespace AuthPackage.Infrastructure.Factories;

/// <summary>
/// A base factory that enables EF Core migration CLI tools to locate and construct
/// <see cref="AuthDbContext{TUser}"/> at design time, without booting the full host.
/// <br/><br/>
/// <b>REQUIRED</b>: Your project must reference
/// <c>Microsoft.EntityFrameworkCore.Design</c> (any 8.x or 9.x version) for
/// <c>dotnet ef</c> commands to work. Add it with:
/// <code>dotnet add package Microsoft.EntityFrameworkCore.Design</code>
/// <br/><br/>
/// Usage: Inherit this class once in your backend project root:
/// <code>
/// public class AppDbContextFactory : BaseAuthDbContextFactory&lt;ApplicationUser&gt;
/// {
///     public AppDbContextFactory() : base("AUTH_DB_CONNECTION_STRING", "YourAssemblyName") { }
/// }
/// </code>
/// Then run: <c>dotnet ef migrations add InitialCreate --output-dir Migrations</c>
/// <br/><br/>
/// If you see <c>CS0246: 'ApplicationUser' not found</c> in the generated
/// Migrations/*.Designer.cs file, add <c>using AuthPackage.Core.Entities;</c>
/// to the top of that file manually — this is a known EF CLI generator quirk.
/// </summary>
public abstract class BaseAuthDbContextFactory<TUser> : IDesignTimeDbContextFactory<AuthDbContext<TUser>>
    where TUser : BaseAuthUser
{
    private readonly string _connectionStringKey;
    private readonly string _migrationsAssembly;

    protected BaseAuthDbContextFactory(string connectionStringKey = "AUTH_DB_CONNECTION_STRING", string migrationsAssembly = "backend")
    {
        _connectionStringKey = connectionStringKey;
        _migrationsAssembly = migrationsAssembly;
    }

    public AuthDbContext<TUser> CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var optionsBuilder = new DbContextOptionsBuilder<AuthDbContext<TUser>>();
        var connectionString = configuration[_connectionStringKey];
        var provider = configuration["AUTH_DB_PROVIDER"]?.Trim().ToLowerInvariant() ?? "postgres";

        if (string.IsNullOrEmpty(connectionString))
        {
            throw new InvalidOperationException(
                $"[Zhmdff.Auth] Design-time factory: Connection string key '{_connectionStringKey}' was not found. " +
                $"Ensure it is set in appsettings.json, appsettings.Development.json, or as an environment variable.");
        }

        if (provider == "mssql")
        {
            optionsBuilder.UseSqlServer(connectionString, x => x.MigrationsAssembly(_migrationsAssembly));
        }
        else
        {
            optionsBuilder.UseNpgsql(connectionString, x => x.MigrationsAssembly(_migrationsAssembly));
        }

        // Direct construction — avoids Activator.CreateInstance reflection fragility
        return new AuthDbContext<TUser>(optionsBuilder.Options);
    }
}
