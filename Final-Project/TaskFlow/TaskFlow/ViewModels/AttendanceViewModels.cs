using System.ComponentModel.DataAnnotations;
using TaskFlow.Models;
using TaskFlow.Services;

namespace TaskFlow.ViewModels
{
    public class AttendanceSessionListItemViewModel
    {
        public AttendanceSession Session { get; set; } = null!;
        public int AttendeeCount { get; set; }
        public int TeamSize { get; set; }
    }

    public class AttendanceIndexViewModel
    {
        public List<AttendanceSessionListItemViewModel> Sessions { get; set; } = new();
        public int TeamSize { get; set; }
    }

    public class AttendanceCreateViewModel
    {
        public int TeamworkId { get; set; }
        public string TeamworkName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter a title.")]
        [StringLength(150, MinimumLength = 2)]
        [Display(Name = "Title")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please choose the date and time.")]
        [Display(Name = "Starts at")]
        public DateTime StartsAt { get; set; } = AppClock.Now;

        [Range(1, 480, ErrorMessage = "The duration must be between 1 and 480 minutes.")]
        [Display(Name = "Duration (minutes)")]
        public int DurationMinutes { get; set; } = AttendanceService.DefaultDurationMinutes;

        // Daily attendance: 1 = a single session, N = one session per day for N days
        [Range(1, 60, ErrorMessage = "Days must be between 1 and 60.")]
        [Display(Name = "Days")]
        public int Days { get; set; } = 1;
    }

    public class AttendancePersonViewModel
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? AvatarPath { get; set; }
        public DateTime? RecordedAt { get; set; }
    }

    public class AttendanceSessionViewModel
    {
        public AttendanceSession Session { get; set; } = null!;
        public string CheckInUrl { get; set; } = string.Empty;
        public List<AttendancePersonViewModel> Attended { get; set; } = new();
        public List<AttendancePersonViewModel> Missing { get; set; } = new();
        public int TeamSize { get; set; }
    }

    public class CheckInViewModel
    {
        public CheckInStatus Status { get; set; }
        public string? SessionTitle { get; set; }
        public DateTime? RecordedAt { get; set; }
        // The member's tasks for the day, shown once they are registered
        public List<TaskItem> Tasks { get; set; } = new();
    }

    public class AttendanceTodayViewModel
    {
        public List<OpenSessionInfo> Sessions { get; set; } = new();
        public List<TaskItem> Tasks { get; set; } = new();
    }

    public class AttendanceHistoryViewModel
    {
        public List<AttendanceRecord> Records { get; set; } = new();
    }
}
