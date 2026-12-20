using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using TaskFlow.Models;

namespace TaskFlow.ViewModels
{
    // Used by both Create and Edit project forms
    public class ProjectFormViewModel : IValidatableObject
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Title is required.")]
        [StringLength(150, MinimumLength = 3, ErrorMessage = "Title must be between 3 and 150 characters.")]
        public string Title { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "Description cannot exceed 1000 characters.")]
        public string? Description { get; set; } // optional: nullable so an empty field is not rejected as "required"

        [Required(ErrorMessage = "Start date is required.")]
        [DataType(DataType.Date)]
        [Display(Name = "Start Date")]
        public DateTime StartDate { get; set; } = AppClock.Today;

        [Required(ErrorMessage = "End date is required.")]
        [DataType(DataType.Date)]
        [Display(Name = "End Date")]
        public DateTime EndDate { get; set; } = AppClock.Today.AddDays(30);

        // Team members selected in the form (user ids)
        [Display(Name = "Team Members")]
        public List<int> MemberIds { get; set; } = new();

        // Dropdown data, filled by the controller (not posted back)
        public IEnumerable<SelectListItem> Users { get; set; } = new List<SelectListItem>();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (EndDate.Date < StartDate.Date)
            {
                yield return new ValidationResult(
                    "End date cannot be before the start date.",
                    new[] { nameof(EndDate) });
            }
        }

        public Project ToEntity() => new()
        {
            Id = Id,
            Title = Title.Trim(),
            Description = Description?.Trim() ?? string.Empty,
            StartDate = StartDate,
            EndDate = EndDate
        };

        public static ProjectFormViewModel FromEntity(Project p) => new()
        {
            Id = p.Id,
            Title = p.Title,
            Description = p.Description,
            StartDate = p.StartDate,
            EndDate = p.EndDate,
            MemberIds = p.ProjectMembers.Select(m => m.UserId).ToList()
        };
    }
}
