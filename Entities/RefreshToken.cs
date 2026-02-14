using System.ComponentModel.DataAnnotations;

namespace AuthPackage.Entities
{
    public class RefreshToken
    {
        public int Id { get; set; }

        public int UserId { get; set; }

        [Required]
        [MaxLength(500)]
        public string TokenHash { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? TokenFamily { get; set; }

        [MaxLength(500)]
        public string? ReplacedByToken { get; set; }

        public DateTime ExpiresAt { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        
        public bool IsRevoked { get; set; } = false;
        
        public DateTime? RevokedAt { get; set; }

        [MaxLength(45)]
        public string? IpAddress { get; set; }

        [MaxLength(500)]
        public string? UserAgent { get; set; }
    }
}
