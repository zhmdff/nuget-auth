using AuthPackage.Core.Entities;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Design;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;

namespace AuthPackage.Infrastructure.DesignTime;

/// <summary>
/// Registers a custom IMigrationsCodeGenerator that automatically injects
/// "using AuthPackage.Core.Entities;" into all generated migration files.
/// This prevents consumers from having to manually add the using directive.
/// </summary>
public class AuthDesignTimeServices : IDesignTimeServices
{
    public void ConfigureDesignTimeServices(IServiceCollection serviceCollection)
    {
        var descriptor = serviceCollection.FirstOrDefault(d => d.ServiceType == typeof(IMigrationsCodeGenerator));
        if (descriptor != null)
        {
            serviceCollection.Remove(descriptor);
            serviceCollection.AddSingleton<IMigrationsCodeGenerator>(sp =>
            {
                var inner = (IMigrationsCodeGenerator)ActivatorUtilities.CreateInstance(
                    sp, descriptor.ImplementationType!);
                return new AuthMigrationsCodeGenerator(inner);
            });
        }
    }
}

public class AuthMigrationsCodeGenerator : IMigrationsCodeGenerator
{
    private readonly IMigrationsCodeGenerator _inner;

    public AuthMigrationsCodeGenerator(IMigrationsCodeGenerator inner)
    {
        _inner = inner;
    }

    public string Language => _inner.Language;
    public string FileExtension => _inner.FileExtension;

    public string GenerateMigration(
        string? migrationNamespace,
        string migrationName,
        IReadOnlyList<MigrationOperation> upOperations,
        IReadOnlyList<MigrationOperation> downOperations)
    {
        return EnsureNamespace(
            _inner.GenerateMigration(migrationNamespace, migrationName, upOperations, downOperations));
    }

    public string GenerateMetadata(
        string? migrationNamespace,
        Type contextType,
        string migrationName,
        string migrationId,
        IModel targetModel)
    {
        return EnsureNamespace(
            _inner.GenerateMetadata(migrationNamespace, contextType, migrationName, migrationId, targetModel));
    }

    public string GenerateSnapshot(
        string? modelSnapshotNamespace,
        Type contextType,
        string modelSnapshotName,
        IModel model)
    {
        return EnsureNamespace(
            _inner.GenerateSnapshot(modelSnapshotNamespace, contextType, modelSnapshotName, model));
    }

    private static string EnsureNamespace(string code)
    {
        if (string.IsNullOrEmpty(code) || code.Contains("using AuthPackage.Core.Entities;"))
            return code;

        // Insert after "using Microsoft.EntityFrameworkCore;" if present
        const string anchor = "using Microsoft.EntityFrameworkCore;";
        if (code.Contains(anchor))
            return code.Replace(anchor, anchor + Environment.NewLine + "using AuthPackage.Core.Entities;");

        // Fallback: prepend
        return "using AuthPackage.Core.Entities;" + Environment.NewLine + code;
    }
}
