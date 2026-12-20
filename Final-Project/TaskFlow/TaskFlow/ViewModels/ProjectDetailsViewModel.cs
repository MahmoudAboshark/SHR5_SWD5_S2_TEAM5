using Microsoft.AspNetCore.Mvc.Rendering;
using TaskFlow.Models;

namespace TaskFlow.ViewModels
{
    public class ProjectDetailsViewModel
    {
        // Loaded with CreatedByUser, ProjectMembers (+User) and Tasks (+AssignedToUser)
        public Project Entity { get; set; } = null!;

        public ProjectCardViewModel Summary { get; set; } = new();

        // Users that are not yet members of the project (for the "add member" form)
        public IEnumerable<SelectListItem> AvailableUsers { get; set; } = new List<SelectListItem>();
    }
}
