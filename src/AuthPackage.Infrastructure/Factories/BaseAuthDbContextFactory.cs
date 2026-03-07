using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using AuthPackage.Core.Entities;
using AuthPackage.Infrastructure.Data;

namespace AuthPackage.Infrastructure.Factories;

/// <summary>
/// A base factory to simplify EF Core migration generation in consuming projects.
/// Prevents "DbContext not found" errors during `dotnet ef` CLI operations.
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
        var provider = configuration["AUTH_DB_PROVIDER"]?.ToLower() ?? "postgres";

        if (string.IsNullOrEmpty(connectionString))
        {
            throw new InvalidOperationException($"Design-time: Connection string '{_connectionStringKey}' not found in configuration or environment.");
        }

        if (provider == "mssql")
        {
            optionsBuilder.UseSqlServer(connectionString, x => x.MigrationsAssembly(_migrationsAssembly));
        }
        else
        {
            optionsBuilder.UseNpgsql(connectionString, x => x.MigrationsAssembly(_migrationsAssembly));
        }

        return (AuthDbContext<TUser>)Activator.CreateInstance(typeof(AuthDbContext<TUser>), optionsBuilder.Options)!;
    }
}
