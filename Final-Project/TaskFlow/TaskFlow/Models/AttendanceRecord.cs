namespace TaskFlow.Models
{
    // One check-in. There is a unique index on (AttendanceSessionId, UserId) so a member
    // who scans twice only gets one row.
    public class AttendanceRecord
    {
        public int Id { get; set; }

        public int AttendanceSessionId { get; set; }
        public AttendanceSession AttendanceSession { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public DateTime RecordedAt { get; set; } = AppClock.Now;
    }
}
