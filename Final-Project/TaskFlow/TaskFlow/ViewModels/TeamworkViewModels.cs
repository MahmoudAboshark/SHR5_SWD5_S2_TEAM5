using System.ComponentModel.DataAnnotations;
using TaskFlow.Models;

namespace TaskFlow.ViewModels
{
    public class TeamworkListItemViewModel
    {
        public Teamwork Teamwork { get; set; } = null!;
        public string Role { get; set; } = UserRoles.Member;
    }

    public class TeamworkIndexViewModel
    {
        public List<TeamworkListItemViewModel> Memberships { get; set; } = new();
    }

    public class TeamworkCreateViewModel
    {
        [Required(ErrorMessage = "Please enter a name.")]
        [StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;
    }

    public class TeamworkDetailsViewModel
    {
        public Teamwork Teamwork { get; set; } = null!;
        public bool IsLeader { get; set; }
        public List<TeamworkMember> Members { get; set; } = new();
        public List<AttendanceSessionListItemViewModel> Sessions { get; set; } = new();
    }
}
