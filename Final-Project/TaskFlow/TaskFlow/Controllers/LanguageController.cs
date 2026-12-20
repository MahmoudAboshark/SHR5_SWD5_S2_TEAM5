using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Infrastructure;

namespace TaskFlow.Controllers
{
    // AR / EN switch. The choice is stored in the cookie that RequestLocalization reads on every request.
    [AllowAnonymous]
    public class LanguageController : Controller
    {
        private static readonly string[] Supported = { "ar", "en" };

        // POST: /Language/Set
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Set(string? culture, string? returnUrl)
        {
            var value = (culture ?? string.Empty).Trim().ToLowerInvariant();
            if (!Supported.Contains(value)) value = "ar";

            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(value, value)),
                new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax
                });

            return Redirect(IsLocalUrl(returnUrl) ? returnUrl! : "/");
        }

        // Only redirect back into this site
        private bool IsLocalUrl(string? url) => UrlHelpers.IsLocal(Url, url);
    }
}
