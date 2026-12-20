using TaskFlow.Models;
using TaskFlow.ViewModels;

namespace TaskFlow.Services
{
    public interface IProjectService
    {
        Task<List<Project>> GetAllAsync();
        Task<Project?> GetByIdAsync(int id);
        Task<Project> CreateAsync(Project project);
        Task<bool> UpdateAsync(Project project);
        Task<bool> DeleteAsync(int id);
        Task<double> GetCompletionPercentageAsync(int projectId);
    }

    public interface ITaskService
    {
        Task<List<TaskItem>> GetAllAsync();
        Task<TaskItem?> GetByIdAsync(int id);
        Task<TaskItem> CreateAsync(TaskItem task);
        Task<bool> UpdateAsync(TaskItem task);
        Task<bool> DeleteAsync(int id);
        Task<List<TaskItem>> FilterAsync(TaskStatusEnum? status = null, TaskPriority? priority = null,
            int? projectId = null, int? assignedToUserId = null);
        Task<bool> ChangeStatusAsync(int taskId, TaskStatusEnum newStatus);
    }

    public interface ITeamMemberService
    {
        // Users
        Task<List<User>> GetAllUsersAsync();
        Task<User?> GetUserByIdAsync(int id);
        Task<User> CreateUserAsync(User user);
        Task<bool> UpdateUserAsync(User user);
        Task<bool> DeleteUserAsync(int id);

        // Changes a user's app-wide role. Throws BusinessRuleException for an unknown role.
        Task<bool> ChangeUserRoleAsync(int id, string role);

        // Project members
        Task<List<ProjectMember>> GetMembersByProjectAsync(int projectId);
        Task<ProjectMember> AddMemberAsync(int projectId, int userId, string role = "Member");
        Task<bool> UpdateMemberRoleAsync(int memberId, string role);
        Task<bool> RemoveMemberAsync(int memberId);

        // Tasks assigned to a user
        Task<List<TaskItem>> GetTasksByUserAsync(int userId);
    }

    public interface IDashboardService
    {
        Task<DashboardViewModel> GetDashboardAsync(int upcomingDays = 3, int? userId = null);
    }

    public interface IAuthService
    {
        // Returns the user when the email/password pair is valid, otherwise null
        Task<User?> ValidateCredentialsAsync(string email, string password);

        // Creates a new user with a hashed password. Throws BusinessRuleException if the email is taken.
        Task<User> RegisterAsync(string fullName, string email, string password);

        // Updates the display name. Returns the updated user, or null when the id is unknown.
        Task<User?> UpdateProfileAsync(int userId, string fullName);

        // Changes the password after checking the current one. False when the user is unknown
        // or the current password does not match.
        Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword);

        // Sets (or clears) the user's profile photo path. Returns the updated user, or null
        // when the id is unknown.
        Task<User?> UpdateAvatarAsync(int userId, string? avatarPath);
    }

    // Task attachments (point 6)
    // Comments on a task (project owner and assignee)
    public interface ICommentService
    {
        Task<List<TaskComment>> GetForTaskAsync(int taskId);
        Task<TaskComment> AddAsync(int taskId, int userId, string body);
        // Returns the task id, or null when the comment does not exist or the user may not delete it
        Task<int?> DeleteAsync(int commentId, int userId);
        Task<bool> CanDeleteAsync(TaskComment comment, int userId);
    }

    // "Due tomorrow" reminders: a bell notification plus an email to the assignee
    public interface ITaskReminderService
    {
        Task<int> SendDueRemindersAsync();
    }

    public interface IAttachmentService
    {
        Task<List<TaskAttachment>> GetForTaskAsync(int taskId);
        Task<TaskAttachment?> GetByIdAsync(int id);

        // Validates size, extension and MIME type, writes the file under wwwroot/uploads and saves the row.
        // Throws BusinessRuleException when the file is not allowed.
        Task<TaskAttachment> SaveAsync(int taskId, int userId, IFormFile file);

        Task<bool> DeleteAsync(int id);

        // Full path on disk, or null when the file is missing
        string? GetPhysicalPath(TaskAttachment attachment);

        Task DeleteFilesForTaskAsync(int taskId);
        Task DeleteFilesForProjectAsync(int projectId);

        // Owner of the project or the member the task is assigned to
        Task<bool> CanViewTaskAsync(int taskId, int userId);

        // Uploader, or the Leader who owns the project
        Task<bool> CanDeleteAsync(TaskAttachment attachment, int userId);
    }

    // In-app notifications (bell in the topbar)
    public interface INotificationService
    {
        Task NotifyTaskAssignedAsync(int userId, int taskId, string taskTitle);
        Task<List<Notification>> GetLatestForUserAsync(int userId, int take = 10);
        Task<int> GetUnreadCountAsync(int userId);
        Task<bool> MarkReadAsync(int notificationId, int userId);
        Task<int> MarkAllReadAsync(int userId);
    }

    // Teamworks: a team workspace whose creator leads it (point 10 redesign).
    public interface ITeamworkService
    {
        // Creates a Teamwork; the creator becomes its Leader.
        Task<Teamwork> CreateAsync(int userId, string name);
        Task<List<TeamworkMember>> GetMembershipsForUserAsync(int userId);
        Task<Teamwork?> GetAsync(int teamworkId);
        Task<bool> IsMemberAsync(int teamworkId, int userId);
        Task<bool> IsLeaderAsync(int teamworkId, int userId);
        // User ids of everyone in the teams this user leads (including the user)
        Task<List<int>> GetLedTeamMemberIdsAsync(int leaderId);
        Task<List<TeamworkMember>> GetMembersAsync(int teamworkId);
    }

    // Attendance by QR code (point 9), scoped to a Teamwork: the Teamwork's Leaders open
    // sessions, its Members check in.
    public interface IAttendanceService
    {
        Task<AttendanceSession> CreateAsync(int teamworkId, int leaderId, string title, DateTime startsAt, int durationMinutes, int days = 1);
        Task<List<AttendanceSession>> GetSessionsForTeamworkAsync(int teamworkId);
        Task<AttendanceSession?> GetSessionAsync(int sessionId);
        Task<AttendanceSession?> GetSessionForLeaderAsync(int sessionId, int leaderId);
        Task<List<AttendanceRecord>> GetRecordsAsync(int sessionId);
        Task<List<TeamworkMember>> GetTeamworkMembersAsync(int teamworkId);
        Task<bool> IsInTeamworkAsync(int teamworkId, int userId);
        Task<List<AttendanceRecord>> GetHistoryForUserAsync(int userId);
        Task<CheckInOutcome> CheckInAsync(string? token, int userId);
        Task<bool> CloseAsync(int sessionId, int leaderId);
        Task<string> BuildCsvAsync(int sessionId);
        // CSV with one row per day and member for every session of the same daily series
        Task<string> BuildSeriesCsvAsync(int sessionId);
        // Sends the "please register your attendance" notification for sessions that have started
        Task<int> SendDueRemindersAsync();
        // Sessions of the user's teams that are open right now
        Task<List<OpenSessionInfo>> GetOpenSessionsForUserAsync(int userId);
        // The user's tasks for a day: due that day or earlier and not completed, or in progress
        Task<List<TaskItem>> GetTasksForDayAsync(int userId, DateTime day);
    }
}