using System.Security.Claims;

namespace TaskFlow.Infrastructure
{
    public static class ClaimsPrincipalExtensions
    {
        // The signed-in user's database id (stored in the NameIdentifier claim at login).
        public static int? GetUserId(this ClaimsPrincipal principal)
        {
            var value = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(value, out var id) ? id : (int?)null;
        }

        public static string GetEmail(this ClaimsPrincipal principal) =>
            principal.FindFirst(ClaimTypes.Email)?.Value ?? string.Empty;
    }
}
