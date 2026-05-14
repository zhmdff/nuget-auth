using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Zhmdff.Auth;

public class Role
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(100)]
    public string NormalizedName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public bool IsSystem { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
    public virtual ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}

public class Permission
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Format: Resource.Action e.g. Users.Read, Roles.Create
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(200)]
    public string NormalizedName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Resource part of Resource.Action (e.g. "Users")
    /// </summary>
    [MaxLength(100)]
    public string? Resource { get; set; }

    /// <summary>
    /// Action part of Resource.Action (e.g. "Read")
    /// </summary>
    [MaxLength(100)]
    public string? Action { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
}

public class RolePermission
{
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }

    [JsonIgnore]
    public virtual Role Role { get; set; } = null!;
    public virtual Permission Permission { get; set; } = null!;
}

public class UserRole
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public Guid? AssignedByUserId { get; set; }

    [JsonIgnore]
    public virtual Role Role { get; set; } = null!;
}

public static class AuthRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string User = "User";
}

public static class AuthPermissions
{
    public static class Users
    {
        public const string Read = "Users.Read";
        public const string Write = "Users.Write";
        public const string Delete = "Users.Delete";
    }

    public static class Roles
    {
        public const string Read = "Roles.Read";
        public const string Write = "Roles.Write";
    }
}
