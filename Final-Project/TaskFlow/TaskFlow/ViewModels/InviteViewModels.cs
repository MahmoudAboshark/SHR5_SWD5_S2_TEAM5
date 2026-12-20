using System.ComponentModel.DataAnnotations;
using TaskFlow.Infrastructure;
using TaskFlow.Models;

namespace TaskFlow.ViewModels
{
    public class InviteCreateViewModel
    {
        [Required(ErrorMessage = AllowedEmailDomainsAttribute.DomainsMessage)]
        [AllowedEmailDomains(ErrorMessage = AllowedEmailDomainsAttribute.DomainsMessage)]
        public string Email { get; set; } = string.Empty;

    }

    public class InviteAcceptViewModel
    {
        public string Token { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;

        // The invited email already has an account: the page offers "Join" instead of a signup form
        public bool ExistingAccount { get; set; }
        public string TeamName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Full name is required.")]
        [StringLength(100, MinimumLength = 2)]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm your password.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}