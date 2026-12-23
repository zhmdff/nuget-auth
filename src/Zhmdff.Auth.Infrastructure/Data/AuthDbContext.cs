using Microsoft.EntityFrameworkCore;

namespace Zhmdff.Auth;

public class AuthDbContext<TUser> : DbContext where TUser : BaseAuthUser
{
    /// <summary>
    /// Set once at startup from <see cref="DatabaseOptions.ExcludeSoftDeletedFromUniqueIndexes"/> by
    /// AddAuthPackageCore. Read in <see cref="OnModelCreating"/>, which EF invokes before DI-scoped
    /// options are available to the context — a static is the simplest way to thread the setting through.
    /// </summary>
    public static bool ExcludeSoftDeletedFromUniqueIndexes { get; set; } = true;

    public AuthDbContext(DbContextOptions options) : base(options)
    {
    }

    protected AuthDbContext()
    {
    }

    public virtual DbSet<TUser> Users { get; set; } = null!;
    public virtual DbSet<UserSocialAccount> UserSocialAccounts { get; set; } = null!;
    public virtual DbSet<RefreshToken> RefreshTokens { get; set; } = null!;
    public virtual DbSet<AuditLog> AuditLogs { get; set; } = null!;
    public virtual DbSet<Role> Roles { get; set; } = null!;
    public virtual DbSet<Permission> Permissions { get; set; } = null!;
    public virtual DbSet<RolePermission> RolePermissions { get; set; } = null!;
    public virtual DbSet<UserRole> UserRoles { get; set; } = null!;
    public virtual DbSet<PasswordResetOtp> PasswordResetOtps { get; set; } = null!;
    public virtual DbSet<PasswordHistory> PasswordHistories { get; set; } = null!;
    public virtual DbSet<DeviceTrustToken> DeviceTrustTokens { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // User indexes — provider-aware filtered indexes
        var isNpgsql = Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;

        modelBuilder.Entity<BaseAuthUser>(entity =>
        {
            entity.HasKey(u => u.Id);

            // PostgreSQL: NULLs are distinct in unique indexes by default (no filter needed)
            // SQL Server: needs IS NOT NULL filter to allow multiple nulls
            // Both (when ExcludeSoftDeletedFromUniqueIndexes): exclude soft-deleted rows so a
            // deleted user's username/email/phone can be reused
            var emailIdx = entity.HasIndex(u => u.NormalizedEmail).IsUnique();
            var usernameIdx = entity.HasIndex(u => u.NormalizedUserName).IsUnique();
            var phoneIdx = entity.HasIndex(u => u.NormalizedPhoneNumber).IsUnique();

            if (isNpgsql)
            {
                if (ExcludeSoftDeletedFromUniqueIndexes)
                {
                    emailIdx.HasFilter("is_deleted = false");
                    usernameIdx.HasFilter("is_deleted = false");
                    phoneIdx.HasFilter("is_deleted = false");
                }
            }
            else
            {
                var deletedClause = ExcludeSoftDeletedFromUniqueIndexes ? " AND [IsDeleted] = 0" : "";
                emailIdx.HasFilter($"[NormalizedEmail] IS NOT NULL{deletedClause}");
                usernameIdx.HasFilter($"[NormalizedUserName] IS NOT NULL{deletedClause}");
                phoneIdx.HasFilter($"[NormalizedPhoneNumber] IS NOT NULL{deletedClause}");
            }

            entity.HasMany(u => u.SocialAccounts)
                  .WithOne(sa => sa.User)
                  .HasForeignKey(sa => sa.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(u => u.RefreshTokens)
                  .WithOne()
                  .HasForeignKey(rt => rt.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(u => u.UserRoles)
                  .WithOne()
                  .HasForeignKey(ur => ur.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TUser>();

        // UserSocialAccount
        modelBuilder.Entity<UserSocialAccount>(entity =>
        {
            entity.HasKey(sa => sa.Id);
            entity.HasIndex(sa => sa.UserId);
            entity.HasIndex(sa => new { sa.Provider, sa.ProviderUserId }).IsUnique();
        });

        // RefreshToken
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => t.TokenFamily);
        });

        // DeviceTrustToken
        modelBuilder.Entity<DeviceTrustToken>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => t.UserId);

            entity.HasOne<TUser>()
                  .WithMany()
                  .HasForeignKey(t => t.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // AuditLog
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.HasIndex(l => l.Timestamp);
            entity.HasIndex(l => l.UserId);
            entity.HasIndex(l => l.ActionType);
        });

        // Role
        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.NormalizedName).IsUnique();
        });

        // Permission
        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.NormalizedName).IsUnique();
        });

        // RolePermission composite PK
        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.HasKey(rp => new { rp.RoleId, rp.PermissionId });

            entity.HasOne(rp => rp.Role)
                  .WithMany(r => r.RolePermissions)
                  .HasForeignKey(rp => rp.RoleId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(rp => rp.Permission)
                  .WithMany(p => p.RolePermissions)
                  .HasForeignKey(rp => rp.PermissionId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // UserRole composite PK
        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.HasKey(ur => new { ur.UserId, ur.RoleId });

            entity.HasOne(ur => ur.Role)
                  .WithMany(r => r.UserRoles)
                  .HasForeignKey(ur => ur.RoleId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // PasswordResetOtp
        modelBuilder.Entity<PasswordResetOtp>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.HasIndex(o => o.UserId);
            entity.HasIndex(o => o.ExpiresAt);
            entity.HasIndex(o => new { o.UserId, o.IsUsed, o.ExpiresAt });
#if !NET7_0_OR_GREATER
            entity.Property(o => o.AttemptCount).IsConcurrencyToken();
#endif
        });

        // PasswordHistory
        modelBuilder.Entity<PasswordHistory>(entity =>
        {
            entity.HasKey(h => h.Id);
            entity.HasIndex(h => h.UserId);
            entity.HasIndex(h => h.CreatedAt);
        });
    }
}
