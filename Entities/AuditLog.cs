using System.ComponentModel.DataAnnotations;

namespace AuthPackage.Entities
{
    public class AuditLog
    {
        public int Id { get; set; }
        
        public int? UserId { get; set; }

        [Required]
        [MaxLength(50)]
        public string EventType { get; set; } = string.Empty;

        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
        
        public bool Success { get; set; }

        [MaxLength(500)]
        public string? FailureReason { get; set; }

        [MaxLength(45)]
        public string? IpAddress { get; set; }

        [MaxLength(500)]
        public string? UserAgent { get; set; }

        [MaxLength(100)]
        public string? Country { get; set; }

        [MaxLength(1000)]
        public string? AdditionalData { get; set; }
    }
}
