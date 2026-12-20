namespace TaskFlow.ViewModels
{
    // Everything the dashboard page shows. The task counters and the overdue / upcoming lists
    // come from DashboardService; the project and member figures are added by HomeController.
    public class HomeViewModel
    {
        public DashboardViewModel Dashboard { get; set; } = new();

        public int TotalProjects { get; set; }
        public int ActiveProjects { get; set; }
        public int CompletedProjects { get; set; }
        public int TotalMembers { get; set; }

        public List<ProjectCardViewModel> RecentProjects { get; set; } = new();

        // Low, Medium, High
        public int[] PriorityCounts { get; set; } = new int[3];

        public int OpenTasks => Dashboard.ToDoCount + Dashboard.InProgressCount;
    }
}
