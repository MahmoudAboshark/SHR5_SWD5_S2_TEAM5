using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Infrastructure;
using TaskFlow.Services;
using TaskFlow.ViewModels;
using AppUser = TaskFlow.Models.User;

namespace TaskFlow.Controllers
{
    // Login / Register are the only pages that can be opened without being signed in.
    public class AccountController : Controller
    {
        private readonly IAuthService _auth;
        private readonly IAccountActivationService? _activation;
        private readonly IVerificationCodeService? _codes;

        // Kept so the existing tests that call new AccountController(authService) still compile
        public AccountController(IAuthService auth)
        {
            _auth = auth;
        }

        [ActivatorUtilitiesConstructor]
        public AccountController(IAuthService auth, IAccountActivationService activation, IVerificationCodeService codes)
        {
            _auth = auth;
            _activation = activation;
            _codes = codes;
        }

        // GET: /Account/Login
        // The login page is always English, whatever the language cookie says (product decision).
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            AppText.ForceEnglish();
            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        // POST: /Account/Login
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            AppText.ForceEnglish();
            if (!ModelState.IsValid) return View(model);

            var user = await _auth.ValidateCredentialsAsync(model.Email, model.Password);
            if (user == null)
            {
                // Same message for "unknown email" and "wrong password" on purpose
                ModelState.AddModelError(string.Empty, AppText.Get("Errors.InvalidCredentials"));
                return View(model);
            }

            // Only an activated account can sign in
            if (!user.IsActive)
            {
                TempData["Info"] = AppText.Get("Flash.ConfirmEmailFirst");
                return RedirectToAction(nameof(ConfirmEmail), new { email = user.Email });
            }

            await SignInAsync(user, model.RememberMe);

            if (IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl!);

            return RedirectToAction("Index", "Home");
        }

        // GET: /Account/Register
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            AppText.ForceEnglish();
            return View(new RegisterViewModel());
        }

        // POST: /Account/Register
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            AppText.ForceEnglish();
            if (!ModelState.IsValid) return View(model);

            AppUser user;
            try
            {
                user = await _auth.RegisterAsync(model.FullName, model.Email, model.Password);
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(nameof(model.Email), ex.Message);
                return View(model);
            }

            // The new account is inactive until the emailed code is confirmed
            try
            {
                await _codes!.SendCodeAsync(user, TaskFlow.Models.CodePurpose.Activation);
                TempData["Info"] = AppText.Format("Flash.CodeSentTo", user.Email);
            }
            catch (Exception)
            {
                TempData["Info"] = AppText.Get("Flash.CodeEmailFailed");
            }

            return RedirectToAction(nameof(ConfirmEmail), new { email = user.Email });
        }

        // GET: /Account/ConfirmEmail?email=...
        [AllowAnonymous]
        [HttpGet]
        public IActionResult ConfirmEmail(string? email = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");
            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(Login));

            AppText.ForceEnglish();
            return View(new ConfirmEmailViewModel { Email = email });
        }

        // POST: /Account/ConfirmEmail
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmEmail(ConfirmEmailViewModel model)
        {
            AppText.ForceEnglish();
            if (!ModelState.IsValid) return View(model);

            if (!await _activation!.ConfirmAsync(model.Email, model.Code))
            {
                ModelState.AddModelError(nameof(model.Code), AppText.Get("Errors.WrongOrExpiredCode"));
                return View(model);
            }

            TempData["SuccessMessage"] = AppText.Get("Flash.EmailConfirmed");
            return RedirectToAction(nameof(Login));
        }

        // POST: /Account/ResendCode
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendCode(string email)
        {
            AppText.ForceEnglish();
            var result = await _activation!.ResendAsync(email);

            if (result > 0)
                TempData["Info"] = AppText.Format("Flash.WaitBeforeNewCode", result);
            else
                TempData["Info"] = AppText.Get("Flash.CodeResent");

            return RedirectToAction(nameof(ConfirmEmail), new { email });
        }

        // POST: /Account/UpdateProfile (account modal in the layout)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(UpdateProfileViewModel model, string? returnUrl = null)
        {
            if (ModelState.IsValid)
            {
                var userId = User.GetUserId();
                var user = userId == null ? null : await _auth.UpdateProfileAsync(userId.Value, model.FullName);
                if (user != null)
                {
                    // Re-issue the cookie so the new name shows right away
                    var current = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    await SignInAsync(user, current?.Properties?.IsPersistent ?? false);
                    TempData["SuccessMessage"] = AppText.Get("Flash.ProfileUpdated");
                    return IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
                }
            }

            TempData["ErrorMessage"] = AppText.Get("Errors.ProfileUpdateFailed");
            return IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
        }

        // POST: /Account/UpdateAvatar (account modal in the layout)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateAvatar(IFormFile? avatar, string? returnUrl = null)
        {
            var userId = User.GetUserId();
            if (userId == null) return Forbid();

            if (avatar == null || avatar.Length == 0)
            {
                TempData["ErrorMessage"] = AppText.Get("Errors.AvatarRequired");
                return Redirect(returnUrl != null && IsLocalUrl(returnUrl) ? returnUrl : "/");
            }

            var extension = Path.GetExtension(avatar.FileName).ToLowerInvariant();
            if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp"))
            {
                TempData["ErrorMessage"] = AppText.Get("Errors.AvatarType");
                return Redirect(returnUrl != null && IsLocalUrl(returnUrl) ? returnUrl : "/");
            }
            if (avatar.Length > MaxAvatarBytes)
            {
                TempData["ErrorMessage"] = AppText.Get("Errors.AvatarSize");
                return Redirect(returnUrl != null && IsLocalUrl(returnUrl) ? returnUrl : "/");
            }

            var env = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
            var folder = Path.Combine(env.WebRootPath, "uploads", "avatars");
            Directory.CreateDirectory(folder);
            var fileName = userId.Value + "-" + Guid.NewGuid().ToString("N") + extension;
            var fullPath = Path.Combine(folder, fileName);

            await using (var stream = System.IO.File.Create(fullPath))
                await avatar.CopyToAsync(stream);

            var oldPath = User.FindFirst("avatar")?.Value;
            var updated = await _auth.UpdateAvatarAsync(userId.Value, "/uploads/avatars/" + fileName);
            if (updated == null) return Forbid();
            DeleteAvatarFile(env.WebRootPath, oldPath);

            // Refresh the cookie so the new photo shows immediately (same pattern as UpdateProfile)
            var current = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await SignInAsync(updated, current?.Properties?.IsPersistent ?? false);

            TempData["SuccessMessage"] = AppText.Get("Flash.AvatarUpdated");
            return Redirect(returnUrl != null && IsLocalUrl(returnUrl) ? returnUrl : "/");
        }

        // POST: /Account/RemoveAvatar (back to the colored initials)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveAvatar(string? returnUrl = null)
        {
            var userId = User.GetUserId();
            if (userId == null) return Forbid();

            var env = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
            var oldPath = User.FindFirst("avatar")?.Value;
            var updated = await _auth.UpdateAvatarAsync(userId.Value, null);
            if (updated == null) return Forbid();
            DeleteAvatarFile(env.WebRootPath, oldPath);

            var current = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await SignInAsync(updated, current?.Properties?.IsPersistent ?? false);

            TempData["SuccessMessage"] = AppText.Get("Flash.AvatarRemoved");
            return Redirect(returnUrl != null && IsLocalUrl(returnUrl) ? returnUrl : "/");
        }

        private static void DeleteAvatarFile(string webRoot, string? path)
        {
            // Only our own uploads folder, never anything else
            if (string.IsNullOrEmpty(path) || !path.StartsWith("/uploads/avatars/")) return;
            var full = Path.GetFullPath(Path.Combine(webRoot, path.TrimStart('/')));
            var folder = Path.GetFullPath(Path.Combine(webRoot, "uploads", "avatars")) + Path.DirectorySeparatorChar;
            if (full.StartsWith(folder) && System.IO.File.Exists(full))
            {
                try { System.IO.File.Delete(full); } catch { }
            }
        }

        private const long MaxAvatarBytes = 2L * 1024 * 1024; // 2 MB

        // POST: /Account/ChangePassword (account modal in the layout)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, string? returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = AppText.Get("Errors.PasswordChangeFailed");
                return IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
            }

            var userId = User.GetUserId();
            var ok = userId != null && await _auth.ChangePasswordAsync(userId.Value, model.CurrentPassword, model.NewPassword);
            TempData[ok ? "SuccessMessage" : "ErrorMessage"] =
                AppText.Get(ok ? "Flash.PasswordChanged" : "Errors.WrongPassword");

            return IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
        }

        // POST: /Account/Logout
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        private async Task SignInAsync(AppUser user, bool isPersistent)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role)
            };
            if (!string.IsNullOrEmpty(user.AvatarPath))
                claims.Add(new Claim("avatar", user.AvatarPath));

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties { IsPersistent = isPersistent });
        }

        // Only allow redirects back into this site (prevents open-redirect attacks)
        private bool IsLocalUrl(string? url) => UrlHelpers.IsLocal(Url, url);
    }
}