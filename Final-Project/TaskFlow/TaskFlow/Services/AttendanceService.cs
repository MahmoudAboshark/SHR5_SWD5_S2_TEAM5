using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Infrastructure;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    public enum CheckInStatus
    {
        Recorded,
        AlreadyRecorded,
        UnknownToken,
        Expired,
        Closed,
        NotInTeam,
        NotStarted
    }

    public class CheckInOutcome
    {
        public CheckInStatus Status { get; init; }
        public string? SessionTitle { get; init; }
        public DateTime? RecordedAt { get; init; }
    }

    public class OpenSessionInfo
    {
        public AttendanceSession Session { get; init; } = null!;
        public string TeamName { get; init; } = string.Empty;
        public DateTime? RecordedAt { get; init; }
    }

    // Attendance sessions opened by a Leader and the check-ins of their team members.
    // The QR code carries only the session token; every rule below is checked on the server.
    public class AttendanceService : IAttendanceService
    {
        public const int DefaultDurationMinutes = 15;
        public const int MaxDurationMinutes = 480;
        public const int MaxDays = 60;

        private readonly AppDbContext _context;

        public AttendanceService(AppDbContext context) => _context = context;

        public async Task<AttendanceSession> CreateAsync(int teamworkId, int leaderId, string title, DateTime startsAt, int durationMinutes, int days = 1)
        {
            title = (title ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(title))
                throw new BusinessRuleException(AppText.Get("Errors.SessionTitleRequired"));

            if (durationMinutes < 1 || durationMinutes > MaxDurationMinutes)
                throw new BusinessRuleException(AppText.Get("Errors.DurationRange"));

            if (days < 1 || days > MaxDays)
                throw new BusinessRuleException(AppText.Get("Errors.DaysRange"));

            // Only a Leader of this Teamwork may open attendance sessions
            var isLeader = await _context.TeamworkMembers
                .AnyAsync(m => m.TeamworkId == teamworkId && m.UserId == leaderId && m.Role == UserRoles.Leader);
            if (!isLeader)
                throw new BusinessRuleException(AppText.Get("Errors.NotTeamworkLeader"));

            title = title.Length > 150 ? title.Substring(0, 150) : title;
            var seriesId = days > 1 ? Guid.NewGuid() : (Guid?)null;
            var created = new List<AttendanceSession>();

            // Daily attendance: one session per day, each with its own QR token
            for (var day = 0; day < days; day++)
            {
                var dayTitle = days > 1 ? $"{title} ({day + 1}/{days})" : title;
                created.Add(new AttendanceSession
                {
                    Title = dayTitle.Length > 150 ? dayTitle.Substring(0, 150) : dayTitle,
                    StartsAt = startsAt.AddDays(day),
                    DurationMinutes = durationMinutes,
                    Token = NewToken(),
                    LeaderId = leaderId,
                    TeamworkId = teamworkId,
                    SeriesId = seriesId,
                    CreatedAt = AppClock.Now
                });
            }

            _context.AttendanceSessions.AddRange(created);
            await _context.SaveChangesAsync();
            return created[0];
        }

        public async Task<List<AttendanceSession>> GetSessionsForTeamworkAsync(int teamworkId) =>
            await _context.AttendanceSessions
                .Include(s => s.Records)
                .AsNoTracking()
                .Where(s => s.TeamworkId == teamworkId)
                .OrderByDescending(s => s.StartsAt)
                .ToListAsync();

        public Task<AttendanceSession?> GetSessionAsync(int sessionId) =>
            _context.AttendanceSessions
                .Include(s => s.Leader)
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == sessionId);

        // A session is visible to (and closable by) any Leader of its Teamwork
        public async Task<AttendanceSession?> GetSessionForLeaderAsync(int sessionId, int leaderId)
        {
            var session = await _context.AttendanceSessions
                .Include(s => s.Leader)
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == sessionId);
            if (session == null || !session.TeamworkId.HasValue) return null;

            var isLeader = await _context.TeamworkMembers.AsNoTracking()
                .AnyAsync(m => m.TeamworkId == session.TeamworkId.Value && m.UserId == leaderId
                            && m.Role == UserRoles.Leader);
            return isLeader ? session : null;
        }

        public async Task<List<AttendanceRecord>> GetRecordsAsync(int sessionId) =>
            await _context.AttendanceRecords
                .Include(r => r.User)
                .AsNoTracking()
                .Where(r => r.AttendanceSessionId == sessionId)
                .OrderBy(r => r.RecordedAt)
                .ToListAsync();

        public async Task<List<TeamworkMember>> GetTeamworkMembersAsync(int teamworkId) =>
            await _context.TeamworkMembers
                .Include(m => m.User)
                .AsNoTracking()
                .Where(m => m.TeamworkId == teamworkId)
                .OrderBy(m => m.User.FullName)
                .ToListAsync();

        public Task<bool> IsInTeamworkAsync(int teamworkId, int userId) =>
            _context.TeamworkMembers
                .AsNoTracking()
                .AnyAsync(m => m.TeamworkId == teamworkId && m.UserId == userId);

        public async Task<List<AttendanceRecord>> GetHistoryForUserAsync(int userId) =>
            await _context.AttendanceRecords
                .Include(r => r.AttendanceSession)
                .AsNoTracking()
                .Where(r => r.UserId == userId)
                .OrderByDescending(r => r.RecordedAt)
                .ToListAsync();

        public async Task<CheckInOutcome> CheckInAsync(string? token, int userId)
        {
            var value = (token ?? string.Empty).Trim();
            if (value.Length == 0)
                return new CheckInOutcome { Status = CheckInStatus.UnknownToken };

            var session = await _context.AttendanceSessions.FirstOrDefaultAsync(s => s.Token == value);
            if (session == null)
                return new CheckInOutcome { Status = CheckInStatus.UnknownToken };

            if (session.IsClosed)
                return new CheckInOutcome { Status = CheckInStatus.Closed, SessionTitle = session.Title };

            if (session.IsExpired)
                return new CheckInOutcome { Status = CheckInStatus.Expired, SessionTitle = session.Title };

            if (AppClock.Now < session.StartsAt)
                return new CheckInOutcome { Status = CheckInStatus.NotStarted, SessionTitle = session.Title };

            if (!session.TeamworkId.HasValue
                || !await IsInTeamworkAsync(session.TeamworkId.Value, userId))
                return new CheckInOutcome { Status = CheckInStatus.NotInTeam, SessionTitle = session.Title };

            var existing = await _context.AttendanceRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.AttendanceSessionId == session.Id && r.UserId == userId);

            if (existing != null)
                return new CheckInOutcome
                {
                    Status = CheckInStatus.AlreadyRecorded,
                    SessionTitle = session.Title,
                    RecordedAt = existing.RecordedAt
                };

            var record = new AttendanceRecord
            {
                AttendanceSessionId = session.Id,
                UserId = userId,
                RecordedAt = AppClock.Now
            };

            _context.AttendanceRecords.Add(record);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Two scans at the same moment: the unique index kept one row, so report the one that won
                _context.Entry(record).State = EntityState.Detached;
                var winner = await _context.AttendanceRecords.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.AttendanceSessionId == session.Id && r.UserId == userId);
                if (winner == null) throw;
                return new CheckInOutcome
                {
                    Status = CheckInStatus.AlreadyRecorded,
                    SessionTitle = session.Title,
                    RecordedAt = winner.RecordedAt
                };
            }

            return new CheckInOutcome
            {
                Status = CheckInStatus.Recorded,
                SessionTitle = session.Title,
                RecordedAt = record.RecordedAt
            };
        }

        public async Task<bool> CloseAsync(int sessionId, int leaderId)
        {
            var session = await _context.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == sessionId);
            if (session == null || !session.TeamworkId.HasValue) return false;

            var isLeader = await _context.TeamworkMembers.AsNoTracking()
                .AnyAsync(m => m.TeamworkId == session.TeamworkId.Value && m.UserId == leaderId
                            && m.Role == UserRoles.Leader);
            if (!isLeader) return false;

            if (!session.ClosedAt.HasValue)
            {
                session.ClosedAt = AppClock.Now;
                await _context.SaveChangesAsync();
            }

            return true;
        }

        // One CSV with the members who attended and the members who did not
        public async Task<string> BuildCsvAsync(int sessionId)
        {
            var session = await GetSessionAsync(sessionId)
                ?? throw new BusinessRuleException(AppText.Get("Errors.AttendanceSessionNotFound"));

            var records = await GetRecordsAsync(sessionId);
            var team = session.TeamworkId.HasValue
                ? (await GetTeamworkMembersAsync(session.TeamworkId.Value)).Select(m => m.User).ToList()
                : new List<User>();

            var attended = records.ToDictionary(r => r.UserId);
            var builder = new StringBuilder();

            builder.AppendLine("Session,Date,Member,Email,Status,Check-in time");

            foreach (var record in records)
            {
                builder.AppendLine(string.Join(",",
                    Csv(session.Title),
                    Csv(session.StartsAt.ToString("yyyy-MM-dd HH:mm")),
                    Csv(record.User?.FullName ?? string.Empty),
                    Csv(record.User?.Email ?? string.Empty),
                    Csv("Attended"),
                    Csv(record.RecordedAt.ToString("yyyy-MM-dd HH:mm"))));
            }

            foreach (var member in team.Where(m => !attended.ContainsKey(m.Id)))
            {
                builder.AppendLine(string.Join(",",
                    Csv(session.Title),
                    Csv(session.StartsAt.ToString("yyyy-MM-dd HH:mm")),
                    Csv(member.FullName),
                    Csv(member.Email),
                    Csv("Missing"),
                    Csv(string.Empty)));
            }

            return builder.ToString();
        }

        public async Task<string> BuildSeriesCsvAsync(int sessionId)
        {
            var session = await GetSessionAsync(sessionId)
                ?? throw new BusinessRuleException(AppText.Get("Errors.AttendanceSessionNotFound"));
            if (!session.SeriesId.HasValue) return await BuildCsvAsync(sessionId);

            var days = await _context.AttendanceSessions
                .Include(s => s.Records).ThenInclude(r => r.User)
                .AsNoTracking()
                .Where(s => s.SeriesId == session.SeriesId)
                .OrderBy(s => s.StartsAt)
                .ToListAsync();
            var team = session.TeamworkId.HasValue
                ? (await GetTeamworkMembersAsync(session.TeamworkId.Value)).Select(m => m.User).ToList()
                : new List<User>();

            var builder = new StringBuilder();
            builder.AppendLine("Day,Date,Member,Email,Status,Check-in time");
            var n = 0;
            foreach (var day in days)
            {
                n++;
                var attended = day.Records.ToDictionary(r => r.UserId);
                foreach (var member in team.OrderBy(m => m.FullName))
                {
                    attended.TryGetValue(member.Id, out var record);
                    builder.AppendLine(string.Join(",",
                        Csv(n.ToString()),
                        Csv(day.StartsAt.ToString("yyyy-MM-dd")),
                        Csv(member.FullName),
                        Csv(member.Email),
                        Csv(record != null ? "Attended" : "Missing"),
                        Csv(record?.RecordedAt.ToString("yyyy-MM-dd HH:mm") ?? string.Empty)));
                }
            }
            return builder.ToString();
        }

        public async Task<int> SendDueRemindersAsync()
        {
            var now = AppClock.Now;
            var due = (await _context.AttendanceSessions
                    .Where(s => s.NotifiedAt == null && s.ClosedAt == null && s.StartsAt <= now && s.TeamworkId != null)
                    .ToListAsync())
                .ToList();

            var sent = 0;
            foreach (var session in due)
            {
                session.NotifiedAt = now;
                if (session.IsExpired) continue; // missed window: nothing to remind about

                var memberIds = await _context.TeamworkMembers.AsNoTracking()
                    .Where(m => m.TeamworkId == session.TeamworkId)
                    .Select(m => m.UserId)
                    .ToListAsync();
                foreach (var userId in memberIds)
                {
                    _context.Notifications.Add(new Notification
                    {
                        UserId = userId,
                        MessageKey = "Notif.AttendanceOpen",
                        TaskTitle = session.Title.Length > 200 ? session.Title.Substring(0, 200) : session.Title,
                        CreatedAt = now
                    });
                    sent++;
                }
            }

            if (due.Count > 0) await _context.SaveChangesAsync();
            return sent;
        }

        public async Task<List<OpenSessionInfo>> GetOpenSessionsForUserAsync(int userId)
        {
            var now = AppClock.Now;
            var teamIds = await _context.TeamworkMembers.AsNoTracking()
                .Where(m => m.UserId == userId).Select(m => m.TeamworkId).ToListAsync();

            var sessions = (await _context.AttendanceSessions
                    .Include(s => s.Teamwork)
                    .Include(s => s.Records)
                    .AsNoTracking()
                    .Where(s => s.TeamworkId != null && teamIds.Contains(s.TeamworkId.Value)
                                && s.ClosedAt == null && s.StartsAt <= now)
                    .ToListAsync())
                .Where(s => s.IsOpen)
                .OrderBy(s => s.StartsAt)
                .ToList();

            return sessions.Select(s => new OpenSessionInfo
            {
                Session = s,
                TeamName = s.Teamwork?.Name ?? string.Empty,
                RecordedAt = s.Records.FirstOrDefault(r => r.UserId == userId)?.RecordedAt
            }).ToList();
        }

        public async Task<List<TaskItem>> GetTasksForDayAsync(int userId, DateTime day)
        {
            var end = day.Date.AddDays(1);
            return await _context.Tasks
                .Include(t => t.Project)
                .AsNoTracking()
                .Where(t => t.AssignedToUserId == userId && t.Status != TaskStatusEnum.Completed
                            && t.DueDate >= day.Date && t.DueDate < end)
                .OrderBy(t => t.DueDate)
                .ToListAsync();
        }

        private static string NewToken() =>
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(18))
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');

        private static string Csv(string? value)
        {
            var text = value ?? string.Empty;
            // A cell that starts with = + - @ (or a tab / CR) is run as a formula by Excel; a leading quote stops that
            if (text.Length > 0 && (text[0] is '=' or '+' or '-' or '@' or '\t' or '\r'))
                text = "'" + text;
            if (!text.Contains(',') && !text.Contains('"') && !text.Contains('\n') && !text.Contains('\r'))
                return text;

            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }
    }
}
