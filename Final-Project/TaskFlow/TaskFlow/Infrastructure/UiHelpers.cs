using TaskFlow.Models;

namespace TaskFlow.Infrastructure
{
    // Small presentation helpers shared by the Razor views (badge classes, labels, initials).
    public static class UiHelpers
    {
        public static string Initials(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";

            var letters = name
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2)
                .Select(part => char.ToUpperInvariant(part[0]))
                .ToArray();

            return new string(letters);
        }

        public static string StatusLabel(TaskStatusEnum status) => status switch
        {
            TaskStatusEnum.ToDo => "To Do",
            TaskStatusEnum.InProgress => "In Progress",
            TaskStatusEnum.Completed => "Completed",
            _ => status.ToString()
        };

        public static string StatusBadge(TaskStatusEnum status) => status switch
        {
            TaskStatusEnum.Completed => "status-done",
            TaskStatusEnum.InProgress => "status-in-progress",
            _ => "status-todo"
        };

        public static string StatusDot(TaskStatusEnum status) => status switch
        {
            TaskStatusEnum.Completed => "bg-success",
            TaskStatusEnum.InProgress => "bg-primary",
            _ => "bg-secondary"
        };

        public static string PriorityBadge(TaskPriority priority) => priority switch
        {
            TaskPriority.High => "priority-high",
            TaskPriority.Low => "priority-low",
            _ => "priority-medium"
        };

        // Project status is derived from its dates and tasks (see ProjectCardViewModel).
        public static string ProjectStatusBadge(string status) => status switch
        {
            "Completed" => "status-done",
            "Overdue" => "status-inactive",
            "Planned" => "status-todo",
            _ => "status-in-progress"
        };

        public static bool IsOverdue(TaskItem task) =>
            task.Status != TaskStatusEnum.Completed && task.DueDate.Date < AppClock.Today;
    }
}
