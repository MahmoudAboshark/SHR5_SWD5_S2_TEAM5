using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Models
{
    // A Teamwork is a team workspace: whoever creates it leads it, members join by email
    // invitation, and attendance sessions (QR check-ins) happen inside it.
    public class Teamwork
    {
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public int CreatedByUserId { get; set; }
        public User CreatedBy { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = AppClock.Now;

        public List<TeamworkMember> Members { get; set; } = new List<TeamworkMember>();
    }
}
