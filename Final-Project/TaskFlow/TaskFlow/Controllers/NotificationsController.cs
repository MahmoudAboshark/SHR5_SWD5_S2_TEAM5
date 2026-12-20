using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Infrastructure;
using TaskFlow.Services;

namespace TaskFlow.Controllers
{
    // The topbar bell: a dropdown lists the newest notifications, opening one marks it
    // read, and "mark all read" clears the badge.
    [Authorize]
    public class NotificationsController : Controller
    {
        private readonly INotificationService _notifications;

        public NotificationsController(INotificationService notifications)
        {
            _notifications = notifications;
        }

        // POST: /Notifications/MarkRead/5  (then go to the task the notification is about)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkRead(int id, string? returnUrl = null)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            await _notifications.MarkReadAsync(id, userId.Value);
            return Redirect(returnUrl != null && Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
        }

        // POST: /Notifications/MarkAllRead
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllRead(string? returnUrl = null)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            await _notifications.MarkAllReadAsync(userId.Value);
            return Redirect(returnUrl != null && Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
        }
    }
}
