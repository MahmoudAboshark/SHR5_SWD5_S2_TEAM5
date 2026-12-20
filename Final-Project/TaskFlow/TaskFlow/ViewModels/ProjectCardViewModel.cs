using TaskFlow.Models;

namespace TaskFlow.ViewModels
{
    // Read-only summary of a project used by the dashboard, project list and member pages.
    // The Tasks collection of the entity must be loaded (ProjectService.GetAllAsync / GetByIdAsync do this).
    public class ProjectCardViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int TotalTasks { get; set; }
        public int CompletedTasks { get; set; }

        // Planned, Active, Completed or Overdue
        public string Status { get; set; } = "Active";

        public int Percent => TotalTasks == 0 ? 0 : (int)Math.Round(CompletedTasks * 100.0 / TotalTasks);

        public static ProjectCardViewModel FromEntity(Project project)
        {
            var total = project.Tasks.Count;
            var completed = project.Tasks.Count(t => t.Status == TaskStatusEnum.Completed);

            return new ProjectCardViewModel
            {
                Id = project.Id,
                Title = project.Title,
                Description = project.Description,
                StartDate = project.StartDate,
                EndDate = project.EndDate,
                TotalTasks = total,
                CompletedTasks = completed,
                Status = DeriveStatus(project.StartDate, project.EndDate, total, completed)
            };
        }

        public static string DeriveStatus(DateTime startDate, DateTime endDate, int totalTasks, int completedTasks)
        {
            var today = AppClock.Today;

            if (totalTasks > 0 && completedTasks == totalTasks) return "Completed";
            if (endDate.Date < today) return "Overdue";
            if (startDate.Date > today) return "Planned";
            return "Active";
        }
    }
}
