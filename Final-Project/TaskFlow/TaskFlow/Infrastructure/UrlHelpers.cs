using Microsoft.AspNetCore.Mvc;

namespace TaskFlow.Infrastructure
{
    public static class UrlHelpers
    {
        // True only for a path on this site. Uses the framework check when a UrlHelper exists,
        // and the same rules (plus control characters) when it does not (unit tests).
        public static bool IsLocal(IUrlHelper? url, string? target)
        {
            if (string.IsNullOrEmpty(target)) return false;
            if (url != null) return url.IsLocalUrl(target);

            if (target[0] != '/') return false;
            if (target.Any(char.IsControl)) return false;
            if (target.Length == 1) return true;
            return target[1] != '/' && target[1] != '\\';
        }

        // Absolute link for a QR code or an email. App:PublicBaseUrl (e.g. https://taskflow.example.com)
        // wins when set, so links stay correct behind a proxy; otherwise the current request is used.
        public static string Absolute(Controller controller, string action, string ctrl, object values)
        {
            var baseUrl = controller.HttpContext?.RequestServices?
                .GetService<IConfiguration>()?["App:PublicBaseUrl"];

            if (!string.IsNullOrWhiteSpace(baseUrl)
                && Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                var path = controller.Url.Action(action, ctrl, values) ?? "/";
                return uri.GetLeftPart(UriPartial.Path).TrimEnd('/') + path;
            }

            return controller.Url.Action(action, ctrl, values, controller.Request.Scheme)!;
        }
    }
}
