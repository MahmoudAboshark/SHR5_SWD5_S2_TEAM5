using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    public class NotificationService : INotificationService
    {
        private readonly AppDbContext _context;
        public NotificationService(AppDbContext context) => _context = context;

        public async Task NotifyTaskAssignedAsync(int userId, int taskId, string taskTitle)
        {
            _context.Notifications.Add(new Notification
            {
                UserId = userId,
                MessageKey = "Notif.TaskAssigned",
                TaskId = taskId,
                TaskTitle = taskTitle.Length > 200 ? taskTitle.Substring(0, 200) : taskTitle,
                CreatedAt = AppClock.Now
            });
            await _context.SaveChangesAsync();
        }

        public async Task<List<Notification>> GetLatestForUserAsync(int userId, int take = 10) =>
            await _context.Notifications
                .AsNoTracking()
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .Take(take)
                .ToListAsync();

        public Task<int> GetUnreadCountAsync(int userId) =>
            _context.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead);

        public async Task<bool> MarkReadAsync(int notificationId, int userId)
        {
            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId);
            if (notification == null) return false;
            if (!notification.IsRead)
            {
                notification.IsRead = true;
                await _context.SaveChangesAsync();
            }
            return true;
        }

        public async Task<int> MarkAllReadAsync(int userId)
        {
            var unread = await _context.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ToListAsync();
            foreach (var notification in unread) notification.IsRead = true;
            await _context.SaveChangesAsync();
            return unread.Count;
        }
    }
}
