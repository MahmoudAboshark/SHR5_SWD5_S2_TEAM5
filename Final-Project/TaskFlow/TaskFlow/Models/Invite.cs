using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Models
{
    public class Invite
    {
        public int Id { get; set; }

        [Required, MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        // SHA-256 of the token that was emailed (the token itself is never stored)
        [Required, MaxLength(100)]
        public string TokenHash { get; set; } = string.Empty;

        public int LeaderId { get; set; }
        public User Leader { get; set; } = null!;

        // The Teamwork the invited person joins as a Member (null only on invites
        // created before Teamworks existed).
        public int? TeamworkId { get; set; }
        public Teamwork? Teamwork { get; set; }

        public DateTime ExpiresAt { get; set; }
        public DateTime? UsedAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}