using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Models
{
    // A comment on a task, visible to the project owner and the assignee.
    public class TaskComment
    {
        public const int MaxLength = 1000;

        public int Id { get; set; }

        public int TaskItemId { get; set; }
        public TaskItem TaskItem { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, System.ComponentModel.DataAnnotations.MaxLength(MaxLength)]
        public string Body { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = AppClock.Now;
    }
}
