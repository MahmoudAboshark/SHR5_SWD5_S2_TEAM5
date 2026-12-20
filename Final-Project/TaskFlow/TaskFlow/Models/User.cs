using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Models
{
    public static class UserRoles
    {
        public const string Leader = "Leader";
        public const string Member = "Member";
    }

    public class User
    {
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        // Optional profile photo, stored under wwwroot (e.g. /uploads/avatars/<file>).
        // Null means the views fall back to the colored-initial avatar.
        [MaxLength(260)]
        public string? AvatarPath { get; set; }

        public DateTime CreatedAt { get; set; } = AppClock.Now;

        [Required, MaxLength(20)]
        public string Role { get; set; } = UserRoles.Member;

        public bool IsActive { get; set; } = false;

        // Navigation Properties
        public ICollection<Project> CreatedProjects { get; set; } = new List<Project>();
        public ICollection<ProjectMember> ProjectMembers { get; set; } = new List<ProjectMember>();
        public ICollection<TaskItem> AssignedTasks { get; set; } = new List<TaskItem>();
    }
}