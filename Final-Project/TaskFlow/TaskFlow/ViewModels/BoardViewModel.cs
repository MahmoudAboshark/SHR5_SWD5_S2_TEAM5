using Microsoft.AspNetCore.Mvc.Rendering;
using TaskFlow.Models;

namespace TaskFlow.ViewModels
{
    public class BoardColumn
    {
        public TaskStatusEnum Status { get; set; }
        public string Title { get; set; } = string.Empty;
        public List<TaskItem> Tasks { get; set; } = new();
    }

    // Kanban board: one column per task status (To Do, In Progress, Completed)
    public class BoardViewModel
    {
        public int? ProjectId { get; set; }
        public int? CurrentUserId { get; set; }
        public List<BoardColumn> Columns { get; set; } = new();
        public IEnumerable<SelectListItem> Projects { get; set; } = new List<SelectListItem>();
    }
}
