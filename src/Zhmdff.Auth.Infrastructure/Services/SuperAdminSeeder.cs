using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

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
        var options = scope.ServiceProvider.GetRequiredService<SuperAdminOptions>();

        if (!options.CreateIfNotExists)
        {
            _logger.LogInformation("[SuperAdminSeeder] SuperAdmin creation is disabled. Skipping.");
            return;
        }

        var userRepo = scope.ServiceProvider.GetRequiredService<IUserRepository<TUser>>();
        var roleRepo = scope.ServiceProvider.GetRequiredService<IRoleRepository>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var auditLogger = scope.ServiceProvider.GetRequiredService<IAuditLogger>();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuthDbContext<TUser>>();

        if (string.IsNullOrWhiteSpace(options.Password))
        {
            _logger.LogError("[SuperAdminSeeder] AUTH_SUPERADMIN_PASSWORD is not set. Seeder aborted.");
            return;
        }

        if (string.IsNullOrWhiteSpace(options.Username) && string.IsNullOrWhiteSpace(options.Email))
        {
            _logger.LogError("[SuperAdminSeeder] AUTH_SUPERADMIN_USERNAME or AUTH_SUPERADMIN_EMAIL must be set. Seeder aborted.");
            return;
        }

        var superAdminRoleExists = await userRepo.AnyWithRoleAsync(SuperAdminOptions.RoleName);
        if (superAdminRoleExists)
        {
            _logger.LogInformation("[SuperAdminSeeder] SuperAdmin user already exists. Skipping seed.");
            return;
        }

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

        var passwordHash = passwordHasher.HashPassword(options.Password);

        var superAdmin = new TUser
        {
            UserName = options.Username,
            NormalizedUserName = options.Username?.Trim().ToUpperInvariant(),
            Email = options.Email,
            NormalizedEmail = options.Email?.Trim().ToUpperInvariant(),
            PhoneNumber = options.Phone,
            NormalizedPhoneNumber = options.Phone,
            FullName = "SuperAdmin",
            PasswordHash = passwordHash,
            IsActive = true,
            IsDeleted = false,
            EmailConfirmed = true,
            PhoneNumberConfirmed = !string.IsNullOrEmpty(options.Phone),
            CreatedAt = DateTime.UtcNow
        };

        await DbTransactionHelper.ExecuteInTransactionAsync(dbContext, async () =>
        {
            // Seed other custom roles if Full preset is chosen
            if (options.SeedPreset == RoleSeedPreset.Full)
            {
                var customRoles = new[] { "Admin", "Moderator", "User" };
                foreach (var role in customRoles)
                {
                    var r = await roleRepo.GetByNameAsync(role.ToUpperInvariant());
                    if (r == null)
                    {
                        await roleRepo.CreateAsync(new Role
                        {
                            Name = role,
                            NormalizedName = role.ToUpperInvariant(),
                            Description = $"{role} role.",
                            IsSystem = false,
                            CreatedAt = DateTime.UtcNow
                        });
                        _logger.LogInformation($"[SuperAdminSeeder] Created {role} role.");
                    }
                }
            }

            await userRepo.CreateAsync(superAdmin);
            await dbContext.SaveChangesAsync(cancellationToken);

            await roleRepo.AssignRoleToUserAsync(superAdmin.Id, existingRole.Id, null);

            await auditLogger.LogAsync(
                actionType: "SuperAdminSeed",
                isSuccess: true,
                entityName: "User",
                entityId: superAdmin.Id.ToString(),
                userId: superAdmin.Id,
                ipAddress: "SYSTEM",
                userAgent: "Zhmdff.Auth",
                identifier: options.Email ?? options.Username);

            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Succeeded();
        }, ex =>
        {
            _logger.LogError(ex, "[SuperAdminSeeder] Failed to seed SuperAdmin user.");
            return "SuperAdmin seed failed";
        });

        _logger.LogInformation("[SuperAdminSeeder] SuperAdmin user created successfully. UserId={UserId}", superAdmin.Id);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}