using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Infrastructure;
using TaskFlow.Services;
using TaskFlow.ViewModels;

namespace TaskFlow.Controllers
{
    [AllowAnonymous]
    public class PasswordController : Controller
    {
        private readonly IPasswordResetService _reset;

        public PasswordController(IPasswordResetService reset)
        {
            _reset = reset;
        }

        // GET: /Password/Forgot
        [HttpGet]
        public IActionResult Forgot()
        {
            AppText.ForceEnglish();
            return View(new ForgotPasswordViewModel());
        }

        // POST: /Password/Forgot
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Forgot(ForgotPasswordViewModel model)
        {
            AppText.ForceEnglish();
            if (!ModelState.IsValid) return View(model);

            try
            {
                await _reset.RequestAsync(model.Email);
            }
            catch (Exception)
            {
                // Same answer whether or not the email exists or the mail server failed
            }

            TempData["Info"] = AppText.Get("Flash.ResetCodeSent");
            return RedirectToAction(nameof(Reset), new { email = model.Email.Trim() });
        }

        // GET: /Password/Reset?email=...
        [HttpGet]
        public IActionResult Reset(string? email = null)
        {
            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(Forgot));

            AppText.ForceEnglish();
            return View(new ResetPasswordViewModel { Email = email });
        }

        // POST: /Password/Reset
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reset(ResetPasswordViewModel model)
        {
            AppText.ForceEnglish();
            if (!ModelState.IsValid) return View(model);

            if (!await _reset.ResetAsync(model.Email, model.Code, model.NewPassword))
            {
                ModelState.AddModelError(nameof(model.Code), AppText.Get("Errors.WrongOrExpiredCode"));
                return View(model);
            }

            TempData["SuccessMessage"] = AppText.Get("Flash.PasswordChanged");
            return RedirectToAction("Login", "Account");
        }
    }
}