using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Controllers;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.Services;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.ViewModels;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    public class AccountProfileTests
    {
        private static AuthService CreateService(AppDbContext ctx) => new(ctx, new PasswordHasher<User>());

        private static (AccountController Controller, FakeAuthenticationService Auth) CreateController(AppDbContext ctx, int? userId)
        {
            var fake = new FakeAuthenticationService();
            var services = new ServiceCollection()
                .AddSingleton<Microsoft.AspNetCore.Authentication.IAuthenticationService>(fake)
                .BuildServiceProvider();

            var controller = new AccountController(new AuthService(ctx, new PasswordHasher<User>()))
                .WithUser(userId, services: services);
            controller.Url = new FakeUrlHelper();
            return (controller, fake);
        }

        [Fact]
        public async Task UpdateProfile_TrimsAndSavesName()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);
            var user = await service.RegisterAsync("Old Name", "old@example.com", "secret123");

            var updated = await service.UpdateProfileAsync(user.Id, "  New Name  ");

            Assert.NotNull(updated);
            Assert.Equal("New Name", updated!.FullName);
            Assert.Equal("New Name", (await ctx.Users.FindAsync(user.Id))!.FullName);
        }

        [Fact]
        public async Task UpdateProfile_UnknownUser_ReturnsNull()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);

            Assert.Null(await service.UpdateProfileAsync(999, "Name"));
        }

        [Fact]
        public async Task UpdateProfile_TooShortName_Throws()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);
            var user = await service.RegisterAsync("Old Name", "old@example.com", "secret123");

            await Assert.ThrowsAsync<BusinessRuleException>(() => service.UpdateProfileAsync(user.Id, "x"));
        }

        [Fact]
        public async Task ChangePassword_CorrectCurrent_UpdatesHash()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);
            var user = await service.RegisterAsync("Jane Doe", "jane@example.com", "secret123");

            var ok = await service.ChangePasswordAsync(user.Id, "secret123", "newpass456");

            Assert.True(ok);
            Assert.NotNull(await service.ValidateCredentialsAsync("jane@example.com", "newpass456"));
            Assert.Null(await service.ValidateCredentialsAsync("jane@example.com", "secret123"));
        }

        [Fact]
        public async Task ChangePassword_WrongCurrent_ReturnsFalse()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);
            var user = await service.RegisterAsync("Jane Doe", "jane@example.com", "secret123");

            Assert.False(await service.ChangePasswordAsync(user.Id, "wrong", "newpass456"));
            Assert.NotNull(await service.ValidateCredentialsAsync("jane@example.com", "secret123"));
        }

        [Fact]
        public async Task ChangePassword_UnknownUser_ReturnsFalse()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);

            Assert.False(await service.ChangePasswordAsync(999, "whatever", "newpass456"));
        }

        [Fact]
        public async Task UpdateProfile_Valid_ResignsInAndRedirectsBack()
        {
            using var ctx = CreateContext();
            var user = await CreateService(ctx).RegisterAsync("Old Name", "old@example.com", "secret123");
            var (controller, auth) = CreateController(ctx, user.Id);

            var result = await controller.UpdateProfile(new UpdateProfileViewModel { FullName = "New Name" }, "/Tasks");

            var redirect = Assert.IsType<RedirectResult>(result);
            Assert.Equal("/Tasks", redirect.Url);
            Assert.True(controller.TempData.ContainsKey("SuccessMessage"));
            Assert.Equal("New Name", auth.SignedInPrincipal?.Identity?.Name);
        }

        [Fact]
        public async Task UpdateProfile_InvalidModel_RedirectsWithError()
        {
            using var ctx = CreateContext();
            var (controller, _) = CreateController(ctx, 1);
            controller.ModelState.AddModelError("FullName", "required");

            var result = await controller.UpdateProfile(new UpdateProfileViewModel { FullName = "" }, null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.True(controller.TempData.ContainsKey("ErrorMessage"));
        }

        [Fact]
        public async Task ChangePassword_WrongCurrent_SetsErrorMessage()
        {
            using var ctx = CreateContext();
            var user = await CreateService(ctx).RegisterAsync("Jane Doe", "jane@example.com", "secret123");
            var (controller, _) = CreateController(ctx, user.Id);

            var result = await controller.ChangePassword(
                new ChangePasswordViewModel { CurrentPassword = "wrong", NewPassword = "newpass456", ConfirmPassword = "newpass456" },
                null);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.True(controller.TempData.ContainsKey("ErrorMessage"));
        }

        [Fact]
        public async Task ChangePassword_CorrectCurrent_SetsSuccessMessage()
        {
            using var ctx = CreateContext();
            var user = await CreateService(ctx).RegisterAsync("Jane Doe", "jane@example.com", "secret123");
            var (controller, _) = CreateController(ctx, user.Id);

            var result = await controller.ChangePassword(
                new ChangePasswordViewModel { CurrentPassword = "secret123", NewPassword = "newpass456", ConfirmPassword = "newpass456" },
                null);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.True(controller.TempData.ContainsKey("SuccessMessage"));
        }
        [Fact]
        public async Task UpdateAvatar_SetsAndClearsThePath()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);
            var user = await service.RegisterAsync("Avatar User", "avatar@example.com", "secret123");

            var updated = await service.UpdateAvatarAsync(user.Id, "/uploads/avatars/1-abc.png");

            Assert.NotNull(updated);
            Assert.Equal("/uploads/avatars/1-abc.png", updated!.AvatarPath);

            var cleared = await service.UpdateAvatarAsync(user.Id, null);
            Assert.Null(cleared!.AvatarPath);
        }

        [Fact]
        public async Task UpdateAvatar_UnknownUser_ReturnsNull()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);

            Assert.Null(await service.UpdateAvatarAsync(999, "/uploads/avatars/x.png"));
        }

        [Fact]
        public async Task UpdateAvatar_RejectsUnsupportedFileType()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);
            var user = await service.RegisterAsync("Avatar User", "avatar2@example.com", "secret123");
            var (controller, _) = CreateController(ctx, user.Id);

            var file = new Microsoft.AspNetCore.Http.FormFile(
                new MemoryStream(new byte[] { 1, 2, 3 }), 0, 3, "avatar", "avatar.exe");

            var result = await controller.UpdateAvatar(file);

            Assert.IsType<Microsoft.AspNetCore.Mvc.RedirectResult>(result);
            Assert.True(controller.TempData.ContainsKey("ErrorMessage"));
            Assert.Null((await ctx.Users.FindAsync(user.Id))!.AvatarPath);
        }

    }
}
