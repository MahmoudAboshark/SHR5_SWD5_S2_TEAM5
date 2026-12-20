using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.ViewModels;

namespace TaskFlow.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly AppDbContext _context;
        public DashboardService(AppDbContext context) => _context = context;

        // One definition for every number on the dashboard when userId is set:
        // "my tasks" = tasks of projects I created + tasks assigned to me.
        // "my projects" = projects I created. "team members" = other people in teams I lead.
        // userId = null means everything (used by tests and tools only).
        public async Task<DashboardViewModel> GetDashboardAsync(int upcomingDays = 3, int? userId = null)
        {
            var today = AppClock.Today;
            var limit = today.AddDays(upcomingDays);

            var scope = _context.Tasks.AsQueryable();
            if (userId.HasValue)
            {
                var me = userId.Value;
                scope = scope.Where(t => t.AssignedToUserId == me || t.Project.CreatedByUserId == me);
            }

            var counts = await scope
                .GroupBy(t => t.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();

            int Count(TaskStatusEnum s) => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0;

            var priorities = await scope
                .GroupBy(t => t.Priority)
                .Select(g => new { Priority = g.Key, Count = g.Count() })
                .ToListAsync();

            int PCount(TaskPriority p) => priorities.FirstOrDefault(c => c.Priority == p)?.Count ?? 0;

            var overdue = await scope
                .Include(t => t.Project).Include(t => t.AssignedToUser)
                .AsNoTracking()
                .Where(t => t.DueDate < today && t.Status != TaskStatusEnum.Completed)
                .OrderBy(t => t.DueDate)
                .ToListAsync();

            var upcoming = await scope
                .Include(t => t.Project).Include(t => t.AssignedToUser)
                .AsNoTracking()
                .Where(t => t.DueDate >= today && t.DueDate <= limit && t.Status != TaskStatusEnum.Completed)
                .OrderBy(t => t.DueDate)
                .ToListAsync();

            int teamMembers;
            if (userId.HasValue)
            {
                var me = userId.Value;
                var ledTeams = _context.TeamworkMembers
                    .Where(m => m.UserId == me && m.Role == UserRoles.Leader)
                    .Select(m => m.TeamworkId);
                teamMembers = await _context.TeamworkMembers
                    .Where(m => ledTeams.Contains(m.TeamworkId) && m.UserId != me)
                    .Select(m => m.UserId).Distinct().CountAsync();
            }
            else
            {
                teamMembers = await _context.Users.CountAsync();
            }

            return new DashboardViewModel
            {
                ToDoCount = Count(TaskStatusEnum.ToDo),
                InProgressCount = Count(TaskStatusEnum.InProgress),
                CompletedCount = Count(TaskStatusEnum.Completed),
                TotalTasks = counts.Sum(c => c.Count),
                PriorityCounts = new[] { PCount(TaskPriority.Low), PCount(TaskPriority.Medium), PCount(TaskPriority.High) },
                TeamMemberCount = teamMembers,
                OverdueTasks = overdue,
                UpcomingTasks = upcoming
            };
        }
    }
}
