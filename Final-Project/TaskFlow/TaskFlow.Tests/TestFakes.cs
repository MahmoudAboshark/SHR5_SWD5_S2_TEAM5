// Nullable annotations are disabled in this file on purpose: the fakes below implement framework
// interfaces whose nullability annotations differ between versions.
#nullable disable

using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace TaskFlow.Tests
{
    // TempData backing store that keeps nothing (controllers only write to it in these tests)
    internal sealed class NullTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    // Records sign-in / sign-out calls so AccountController can be tested without real cookies
    internal sealed class FakeAuthenticationService : IAuthenticationService
    {
        public ClaimsPrincipal SignedInPrincipal { get; private set; }
        public bool SignedOut { get; private set; }

        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string scheme) =>
            Task.FromResult(AuthenticateResult.NoResult());

        public Task ChallengeAsync(HttpContext context, string scheme, AuthenticationProperties properties) =>
            Task.CompletedTask;

        public Task ForbidAsync(HttpContext context, string scheme, AuthenticationProperties properties) =>
            Task.CompletedTask;

        public Task SignInAsync(HttpContext context, string scheme, ClaimsPrincipal principal, AuthenticationProperties properties)
        {
            SignedInPrincipal = principal;
            return Task.CompletedTask;
        }

        public Task SignOutAsync(HttpContext context, string scheme, AuthenticationProperties properties)
        {
            SignedOut = true;
            return Task.CompletedTask;
        }
    }

    // RedirectToAction(...) reads controller.Url, which normally needs the full MVC routing services.
    // Tests only inspect the returned result, so this fake URL helper is enough.
    internal sealed class FakeUrlHelper : IUrlHelper
    {
        public ActionContext ActionContext => new ActionContext();

        public string Action(UrlActionContext actionContext) =>
            "/" + actionContext.Controller + "/" + actionContext.Action;

        public string Content(string contentPath) => contentPath;

        // Same rules as the framework's UrlHelper: one leading slash, no //, no /\, no control characters
        public bool IsLocalUrl(string url) =>
            !string.IsNullOrEmpty(url) && url[0] == '/' && !url.Any(char.IsControl)
            && (url.Length == 1 || (url[1] != '/' && url[1] != '\\'));

        public string Link(string routeName, object values) => "/";

        public string RouteUrl(UrlRouteContext routeContext) => "/";
    }
}