using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Infrastructure;
using TaskFlow.Services;
using TaskFlow.ViewModels;

namespace TaskFlow.Controllers
{
    // Invite acceptance only. Invites are created by Teamwork Leaders from the Teamwork
    // page (see TeamworkController.Invite).
    public class InvitesController : Controller
    {
        private readonly IInviteService _invites;

        public InvitesController(IInviteService invites)
        {
            _invites = invites;
        }

        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> Accept(string? token)
        {
            var invite = await _invites.FindValidAsync(token ?? string.Empty);
            if (invite == null) return View(new InviteAcceptViewModel());

            // An existing account joins by signing in, then pressing Join
            if (await _invites.HasAccountAsync(invite.Email))
            {
                if (User.Identity?.IsAuthenticated != true)
                    return RedirectToAction("Login", "Account",
                        new { returnUrl = Url.Action("Accept", "Invites", new { token }) });

                return View(new InviteAcceptViewModel
                {
                    Token = token!,
                    Email = invite.Email,
                    ExistingAccount = true,
                    TeamName = invite.Teamwork?.Name ?? string.Empty
                });
            }

            return View(new InviteAcceptViewModel { Token = token!, Email = invite.Email });
        }

        // POST: an existing user, signed in, joins the team from the invite
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> JoinExisting(string? token)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            try
            {
                var team = await _invites.JoinExistingAsync(token ?? string.Empty, userId.Value);
                TempData["SuccessMessage"] = AppText.Format("Flash.TeamJoined", team.Name);
                return RedirectToAction("Details", "Teamwork", new { id = team.Id });
            }
            catch (BusinessRuleException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToAction("Index", "Home");
            }
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Accept(InviteAcceptViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                await _invites.AcceptAsync(model.Token, model.FullName, model.Password);
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(model);
            }

            TempData["SuccessMessage"] = AppText.Get("Flash.AccountReady");
            return RedirectToAction("Login", "Account");
        }
    }
}
