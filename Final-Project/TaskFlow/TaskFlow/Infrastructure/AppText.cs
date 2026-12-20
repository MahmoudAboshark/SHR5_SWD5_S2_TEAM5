using System.Globalization;
using System.Resources;
using TaskFlow.Resources;

namespace TaskFlow.Infrastructure
{
    // Localized text for the code that is not a Razor view: controllers (the TempData flash
    // messages and the ModelState errors) and services (the BusinessRuleException messages the
    // user ends up seeing on screen).
    //
    // The strings live in Resources/SharedResource.resx (English) and Resources/SharedResource.ar.resx
    // (Arabic), the same two files the views read through IStringLocalizer, so a message follows the
    // AR/EN switch exactly like the pages do: RequestLocalizationMiddleware sets CurrentUICulture
    // for the request from the language cookie before any controller or service runs.
    //
    // A plain ResourceManager lookup instead of an injected IStringLocalizer on purpose: the
    // services and controllers keep the constructor signatures the existing tests already use.
    public static class AppText
    {
        private static readonly ResourceManager Resources =
            new("TaskFlow.Resources.SharedResource", typeof(SharedResource).Assembly);

        // The resource value for the key in the language of the current request.
        // A missing key returns the key itself, so a typo shows up in the page instead of throwing.
        public static string Get(string key) =>
            Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;

        // The value for one specific language, for text that is not tied to a request (background emails)
        public static string Get(string key, CultureInfo culture) =>
            Resources.GetString(key, culture) ?? key;

        // Same, for a message with placeholders, e.g. "Invite sent to {0}."
        public static string Format(string key, params object?[] args) =>
            string.Format(CultureInfo.CurrentUICulture, Get(key), args);

        // The auth pages (login, register, confirm email, forgot/reset password) ignore the
        // AR/EN cookie and always render in English; the rest of the site follows the cookie.
        public static void ForceEnglish()
        {
            var en = new CultureInfo("en");
            CultureInfo.CurrentCulture = en;
            CultureInfo.CurrentUICulture = en;
        }
    }
}
