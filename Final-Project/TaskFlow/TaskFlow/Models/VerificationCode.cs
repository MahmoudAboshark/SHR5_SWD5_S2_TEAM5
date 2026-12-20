using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Models
{
    public static class CodePurpose
    {
        public const string Activation = "Activation";
        public const string PasswordReset = "PasswordReset";
    }

    public class VerificationCode
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, MaxLength(30)]
        public string Purpose { get; set; } = CodePurpose.Activation;

        [Required]
        public string CodeHash { get; set; } = string.Empty;

        // Wrong guesses so far; the code is invalidated after MaxAttempts
        public int Attempts { get; set; }

        public DateTime ExpiresAt { get; set; }
        public DateTime? UsedAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}