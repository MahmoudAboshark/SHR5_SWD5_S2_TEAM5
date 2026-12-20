using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Models
{
    // An in-app notification for one user (bell icon in the topbar). The text is rendered
    // localized from MessageKey + TaskTitle, so it follows the reader's language.
    public class Notification
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        // Localization key used for the text, e.g. "Notif.TaskAssigned"
        [Required, MaxLength(60)]
        public string MessageKey { get; set; } = string.Empty;

        // Denormalized for display: the task the notification is about (null clears the link)
        public int? TaskId { get; set; }

        [MaxLength(200)]
        public string? TaskTitle { get; set; }


        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; } = AppClock.Now;
    }
}
