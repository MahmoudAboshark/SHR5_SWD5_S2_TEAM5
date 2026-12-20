using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Models
{
    // One attendance window opened by a Leader. Members check in by scanning the QR code,
    // which points at /Attendance/CheckIn?token=... .
    public class AttendanceSession
    {
        public int Id { get; set; }

        [Required, MaxLength(150)]
        public string Title { get; set; } = string.Empty;

        // When the session starts. The session expires at StartsAt + DurationMinutes.
        public DateTime StartsAt { get; set; }

        public int DurationMinutes { get; set; } = 15;

        // Random token in the QR link. Short lived (the session duration) and only useful for this session.
        [Required, MaxLength(64)]
        public string Token { get; set; } = string.Empty;

        public int LeaderId { get; set; }
        public User Leader { get; set; } = null!;

        // The Teamwork this session belongs to (null only on sessions created before
        // Teamworks existed).
        public int? TeamworkId { get; set; }
        public Teamwork? Teamwork { get; set; }

        public DateTime CreatedAt { get; set; } = AppClock.Now;

        // Daily attendance: every day of a series is its own session with its own QR token.
        // Sessions created together share a SeriesId (null for a one-off session).
        public Guid? SeriesId { get; set; }

        // When the "please register your attendance" notification went out to the team
        public DateTime? NotifiedAt { get; set; }

        // Set when the Leader closes the session early
        public DateTime? ClosedAt { get; set; }

        public ICollection<AttendanceRecord> Records { get; set; } = new List<AttendanceRecord>();

        [NotMapped]
        public DateTime ExpiresAt => StartsAt.AddMinutes(DurationMinutes);

        [NotMapped]
        public bool IsClosed => ClosedAt.HasValue;

        [NotMapped]
        public bool IsExpired => AppClock.Now > ExpiresAt;

        [NotMapped]
        public bool IsOpen => !IsClosed && !IsExpired;
    }
}
