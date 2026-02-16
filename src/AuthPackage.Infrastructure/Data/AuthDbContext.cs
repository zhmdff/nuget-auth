using AuthPackage.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace AuthPackage.Infrastructure.Data;

public class AuthDbContext<TUser> : DbContext where TUser : BaseAuthUser
{
    public AuthDbContext(DbContextOptions options) : base(options)
    {
    }

    protected AuthDbContext()
    {
    }

    public virtual DbSet<TUser> Users { get; set; } = null!;
    public virtual DbSet<RefreshToken> RefreshTokens { get; set; } = null!;
    public virtual DbSet<AuditLog> AuditLogs { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TUser>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique().HasFilter("[Email] IS NOT NULL");
            entity.HasIndex(u => u.Username).IsUnique().HasFilter("[Username] IS NOT NULL");
            entity.HasIndex(u => u.PhoneNumber).IsUnique().HasFilter("[PhoneNumber] IS NOT NULL");
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => t.TokenFamily);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasIndex(l => l.Timestamp);
            entity.HasIndex(l => l.UserId);
        });
    }
}
