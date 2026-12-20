using TaskFlow.Models;

namespace TaskFlow.ViewModels
{
    public class DashboardViewModel
    {
        public int TotalTasks { get; set; }
        public int ToDoCount { get; set; }
        public int InProgressCount { get; set; }
        public int CompletedCount { get; set; }
        // Low, Medium, High (same task scope as the status counters)
        public int[] PriorityCounts { get; set; } = new int[3];
        public int TeamMemberCount { get; set; }
        public List<TaskItem> OverdueTasks { get; set; } = new();
        public List<TaskItem> UpcomingTasks { get; set; } = new();
    }
}