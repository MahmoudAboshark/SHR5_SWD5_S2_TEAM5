using Microsoft.Extensions.Localization;
using TaskFlow.Models;
using TaskFlow.Resources;

namespace TaskFlow.Infrastructure
{
    // Localized labels for the enum-backed text the views show (status and priority badges).
    // UiHelpers keeps the English labels for code that has no localizer (controllers, tests).
    public static class UiText
    {
        public static string StatusLabel(IStringLocalizer<SharedResource> localizer, TaskStatusEnum status) => status switch
        {
            TaskStatusEnum.ToDo => localizer["Status.ToDo"],
            TaskStatusEnum.InProgress => localizer["Status.InProgress"],
            TaskStatusEnum.Completed => localizer["Status.Completed"],
            _ => status.ToString()
        };

        public static string PriorityLabel(IStringLocalizer<SharedResource> localizer, TaskPriority priority) => priority switch
        {
            TaskPriority.Low => localizer["Priority.Low"],
            TaskPriority.Medium => localizer["Priority.Medium"],
            TaskPriority.High => localizer["Priority.High"],
            _ => priority.ToString()
        };

        // ProjectCardViewModel.Status is "Planned", "Active", "Completed" or "Overdue"
        public static string ProjectStatusLabel(IStringLocalizer<SharedResource> localizer, string status) => status switch
        {
            "Completed" => localizer["Projects.Completed"],
            "Overdue" => localizer["Projects.Overdue"],
            "Planned" => localizer["Projects.Planned"],
            _ => localizer["Projects.Active"]
        };
    }
}
