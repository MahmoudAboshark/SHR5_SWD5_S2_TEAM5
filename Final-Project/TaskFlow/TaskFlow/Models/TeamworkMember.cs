using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Models
{
    // Membership of a user in a Teamwork. The creator is the Leader; invited people join
    // as Members. Only Leaders can invite and manage attendance sessions.
    public class TeamworkMember
    {
        public int Id { get; set; }

        public int TeamworkId { get; set; }
        public Teamwork Teamwork { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        // UserRoles.Leader or UserRoles.Member
        [Required, MaxLength(20)]
        public string Role { get; set; } = UserRoles.Member;

        public DateTime JoinedAt { get; set; } = AppClock.Now;
    }
}
