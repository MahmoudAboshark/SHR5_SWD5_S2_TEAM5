using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Infrastructure;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    // Comments on a task. Only the project owner and the assignee can read or write them,
    // the same people who can open the task page. Rules are enforced here, not only in the view.
    public class CommentService : ICommentService
    {
        private readonly AppDbContext _context;
        public CommentService(AppDbContext context) => _context = context;

        public async Task<List<TaskComment>> GetForTaskAsync(int taskId) =>
            await _context.TaskComments
                .Include(c => c.User)
                .AsNoTracking()
                .Where(c => c.TaskItemId == taskId)
                .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                .ToListAsync();

        public async Task<TaskComment> AddAsync(int taskId, int userId, string body)
        {
            body = (body ?? string.Empty).Trim();
            if (body.Length == 0)
                throw new BusinessRuleException(AppText.Get("Errors.CommentEmpty"));
            if (body.Length > TaskComment.MaxLength)
                throw new BusinessRuleException(AppText.Get("Errors.CommentTooLong"));

            var task = await _context.Tasks.Include(t => t.Project).FirstOrDefaultAsync(t => t.Id == taskId);
            if (task == null || (task.AssignedToUserId != userId && task.Project.CreatedByUserId != userId))
                throw new BusinessRuleException(AppText.Get("Errors.CommentNotAllowed"));

            var comment = new TaskComment { TaskItemId = taskId, UserId = userId, Body = body, CreatedAt = AppClock.Now };
            _context.TaskComments.Add(comment);

            // Tell the other person on the task (owner <-> assignee), never the author
            var title = task.Title.Length > 200 ? task.Title.Substring(0, 200) : task.Title;
            var others = new HashSet<int>();
            if (task.AssignedToUserId.HasValue) others.Add(task.AssignedToUserId.Value);
            if (task.Project.CreatedByUserId.HasValue) others.Add(task.Project.CreatedByUserId.Value);
            others.Remove(userId);
            foreach (var other in others)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = other,
                    MessageKey = "Notif.TaskCommented",
                    TaskId = task.Id,
                    TaskTitle = title,
                    CreatedAt = AppClock.Now
                });
            }

            await _context.SaveChangesAsync();
            return comment;
        }

        public async Task<bool> CanDeleteAsync(TaskComment comment, int userId)
        {
            if (comment.UserId == userId) return true;
            return await _context.Tasks.AsNoTracking()
                .AnyAsync(t => t.Id == comment.TaskItemId && t.Project.CreatedByUserId == userId);
        }

        public async Task<int?> DeleteAsync(int commentId, int userId)
        {
            var comment = await _context.TaskComments.FirstOrDefaultAsync(c => c.Id == commentId);
            if (comment == null || !await CanDeleteAsync(comment, userId)) return null;

            var taskId = comment.TaskItemId;
            _context.TaskComments.Remove(comment);
            await _context.SaveChangesAsync();
            return taskId;
        }
    }
}
