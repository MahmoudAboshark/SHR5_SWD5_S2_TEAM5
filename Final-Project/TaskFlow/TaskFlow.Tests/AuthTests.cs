using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Controllers;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.Services;
using TaskFlow.ViewModels;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    public class AuthServiceTests
    {
        private static AuthService CreateService(AppDbContext ctx) => new(ctx, new PasswordHasher<User>());

        [Fact]
        public async Task Register_StoresHashedPassword_AndLowercasedEmail()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);

            var user = await service.RegisterAsync("  Jane Doe ", "Jane@Example.COM", "secret123");

            Assert.True(user.Id > 0);
            Assert.Equal("Jane Doe", user.FullName);
            Assert.Equal("jane@example.com", user.Email);
            Assert.NotEqual("secret123", user.PasswordHash);
            Assert.NotEmpty(user.PasswordHash);
        }

        [Fact]
        public async Task Register_DuplicateEmail_Throws()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);
            await service.RegisterAsync("First", "dup@example.com", "secret123");

            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.RegisterAsync("Second", "DUP@example.com", "other-secret"));
        }

        [Fact]
        public async Task ValidateCredentials_CorrectPassword_ReturnsUser_EmailIsCaseInsensitive()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);
            var registered = await service.RegisterAsync("Jane", "jane@example.com", "secret123");

            var user = await service.ValidateCredentialsAsync(" JANE@example.com ", "secret123");

            Assert.NotNull(user);
            Assert.Equal(registered.Id, user!.Id);
        }

        [Fact]
        public async Task ValidateCredentials_WrongPassword_ReturnsNull()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);
            await service.RegisterAsync("Jane", "jane@example.com", "secret123");

            Assert.Null(await service.ValidateCredentialsAsync("jane@example.com", "wrong-password"));
        }

        [Fact]
        public async Task ValidateCredentials_UnknownEmail_ReturnsNull()
        {
            using var ctx = CreateContext();
            var service = CreateService(ctx);

            Assert.Null(await service.ValidateCredentialsAsync("nobody@example.com", "secret123"));
        }

        [Theory]
        [InlineData("seed-hash")]
        [InlineData("n/a")]
        [InlineData("")]
        public async Task ValidateCredentials_PlaceholderHash_NeverLogsIn(string placeholder)
        {
            using var ctx = CreateContext();
            ctx.Users.Add(new User { FullName = "Legacy", Email = "legacy@example.com", PasswordHash = placeholder });
            await ctx.SaveChangesAsync();
            var service = CreateService(ctx);

            Assert.Null(await service.ValidateCredentialsAsync("legacy@example.com", placeholder));
            Assert.Null(await service.ValidateCredentialsAsync("legacy@example.com", "anything"));
        }
    }

    public class AccountControllerTests
    {
        private static (AccountController Controller, AppDbContext Context, FakeAuthenticationService Auth) Create(int? userId = null)
        {
            var ctx = CreateContext();
            var fake = new FakeAuthenticationService();
            var services = new ServiceCollection()
                .AddSingleton<IAuthenticationService>(fake)
                .BuildServiceProvider();

            var controller = new AccountController(new AuthService(ctx, new PasswordHasher<User>()))
                .WithUser(userId, services: services);

            // RedirectToAction(...) reads controller.Url, which needs IUrlHelperFactory from the
            // MVC services. The tests only inspect the returned result, so a fake helper is enough.
            controller.Url = new FakeUrlHelper();

            return (controller, ctx, fake);
        }

        private static async Task SeedUserAsync(AppDbContext ctx)
        {
            var user = await new AuthService(ctx, new PasswordHasher<User>())
                .RegisterAsync("Jane Doe", "jane@example.com", "secret123");

            // Registering creates an inactive account; only an activated account can sign in,
            // so the login tests activate it here.
            user.IsActive = true;
            await ctx.SaveChangesAsync();
        }

        [Fact]
        public void Login_Get_Anonymous_ReturnsViewWithReturnUrl()
        {
            var (controller, _, _) = Create();

            var result = controller.Login("/Tasks");

            var model = Assert.IsType<LoginViewModel>(Assert.IsType<ViewResult>(result).Model);
            Assert.Equal("/Tasks", model.ReturnUrl);
        }

        [Fact]
        public void Login_Get_AlreadySignedIn_RedirectsToDashboard()
        {
            var (controller, _, _) = Create(userId: 5);

            var result = controller.Login();

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal("Home", redirect.ControllerName);
        }

        [Fact]
        public async Task Login_WrongPassword_ReturnsViewWithError_AndDoesNotSignIn()
        {
            var (controller, ctx, auth) = Create();
            await SeedUserAsync(ctx);

            var result = await controller.Login(new LoginViewModel { Email = "jane@example.com", Password = "nope" });

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.Null(auth.SignedInPrincipal);
        }

        [Fact]
        public async Task Login_ValidCredentials_SignsInWithClaims_AndRedirectsToDashboard()
        {
            var (controller, ctx, auth) = Create();
            await SeedUserAsync(ctx);

            var result = await controller.Login(new LoginViewModel { Email = "jane@example.com", Password = "secret123" });

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Home", redirect.ControllerName);
            Assert.NotNull(auth.SignedInPrincipal);
            Assert.Equal("Jane Doe", auth.SignedInPrincipal!.Identity!.Name);
            Assert.Equal("jane@example.com", auth.SignedInPrincipal.FindFirst(ClaimTypes.Email)!.Value);
            Assert.NotNull(auth.SignedInPrincipal.FindFirst(ClaimTypes.NameIdentifier));
        }

        [Fact]
        public async Task Login_LocalReturnUrl_RedirectsThere()
        {
            var (controller, ctx, _) = Create();
            await SeedUserAsync(ctx);

            var result = await controller.Login(new LoginViewModel
            {
                Email = "jane@example.com",
                Password = "secret123",
                ReturnUrl = "/Tasks/Board"
            });

            Assert.Equal("/Tasks/Board", Assert.IsType<RedirectResult>(result).Url);
        }

        [Theory]
        [InlineData("https://evil.example/phish")]
        [InlineData("//evil.example")]
        [InlineData("/\\evil.example")]
        public async Task Login_ExternalReturnUrl_IsIgnored(string returnUrl)
        {
            var (controller, ctx, _) = Create();
            await SeedUserAsync(ctx);

            var result = await controller.Login(new LoginViewModel
            {
                Email = "jane@example.com",
                Password = "secret123",
                ReturnUrl = returnUrl
            });

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Home", redirect.ControllerName);
        }

        [Fact]
        public async Task Register_Valid_CreatesAnInactiveUser_AndRedirectsToConfirmEmail()
        {
            var (controller, ctx, auth) = Create();

            var result = await controller.Register(new RegisterViewModel
            {
                FullName = "New Person",
                Email = "new@example.com",
                Password = "secret123",
                ConfirmPassword = "secret123"
            });

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("ConfirmEmail", redirect.ActionName);

            var user = Assert.Single(await ctx.Users.ToListAsync());
            Assert.False(user.IsActive);            // point 2: registering does not activate the account
            Assert.Null(auth.SignedInPrincipal);    // and it does not sign the new user in
        }

        [Fact]
        public async Task Register_DuplicateEmail_ReturnsViewWithError_AndDoesNotSignIn()
        {
            var (controller, ctx, auth) = Create();
            await SeedUserAsync(ctx);

            var result = await controller.Register(new RegisterViewModel
            {
                FullName = "Another Jane",
                Email = "jane@example.com",
                Password = "secret123",
                ConfirmPassword = "secret123"
            });

            Assert.IsType<ViewResult>(result);
            Assert.True(controller.ModelState.ContainsKey("Email"));
            Assert.Null(auth.SignedInPrincipal);
            Assert.Single(await ctx.Users.ToListAsync());
        }

        [Fact]
        public async Task Logout_SignsOut_AndRedirectsToLogin()
        {
            var (controller, _, auth) = Create(userId: 3);

            var result = await controller.Logout();

            Assert.True(auth.SignedOut);
            Assert.Equal("Login", Assert.IsType<RedirectToActionResult>(result).ActionName);
        }
    }

    // Every controller except Account (Login/Register) and the error page must require a signed-in user.
    public class AuthorizationAttributeTests
    {
        [Theory]
        [InlineData(typeof(HomeController))]
        [InlineData(typeof(ProjectsController))]
        [InlineData(typeof(TasksController))]
        [InlineData(typeof(TeamworkController))]
        [InlineData(typeof(AttendanceController))]
        [InlineData(typeof(AttachmentsController))]
        public void ProtectedControllers_HaveAuthorizeAttribute(Type controllerType)
        {
            Assert.NotEmpty(controllerType.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), inherit: true));
        }

        [Theory]
        [InlineData("Login")]
        [InlineData("Register")]
        public void AccountLoginAndRegister_AreAnonymous(string actionName)
        {
            var methods = typeof(AccountController).GetMethods().Where(m => m.Name == actionName);

            Assert.All(methods, m =>
                Assert.NotEmpty(m.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), inherit: true)));
        }

        [Fact]
        public void AccountLogout_RequiresAuthentication()
        {
            var method = typeof(AccountController).GetMethod("Logout")!;

            Assert.NotEmpty(method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), inherit: true));
        }
    }

    public class DbSeederTests
    {
        [Fact]
        public async Task Seed_CreatesSampleData_AndUsersCanLogInWithDemoPassword()
        {
            using var ctx = CreateContext();

            await DbSeeder.SeedAsync(ctx);

            Assert.Equal(4, await ctx.Users.CountAsync());
            Assert.Equal(3, await ctx.Projects.CountAsync());
            Assert.Equal(10, await ctx.Tasks.CountAsync());
            Assert.Equal(7, await ctx.ProjectMembers.CountAsync());

            var auth = new AuthService(ctx, new PasswordHasher<User>());
            Assert.NotNull(await auth.ValidateCredentialsAsync("ahmed@taskflow.com", DbSeeder.DemoPassword));
        }

        [Fact]
        public async Task Seed_RunTwice_DoesNotDuplicateData()
        {
            using var ctx = CreateContext();

            await DbSeeder.SeedAsync(ctx);
            await DbSeeder.SeedAsync(ctx);

            Assert.Equal(4, await ctx.Users.CountAsync());
            Assert.Equal(3, await ctx.Projects.CountAsync());
            Assert.Equal(10, await ctx.Tasks.CountAsync());
        }

        [Fact]
        public async Task Seed_RepairsPlaceholderPasswordsLeftByAnOlderSeed()
        {
            using var ctx = CreateContext();
            ctx.Users.Add(new User { FullName = "Old Seed", Email = "old@taskflow.com", PasswordHash = "seed-hash" });
            await ctx.SaveChangesAsync();

            await DbSeeder.SeedAsync(ctx);

            Assert.Equal(1, await ctx.Users.CountAsync()); // existing data is not re-seeded
            var auth = new AuthService(ctx, new PasswordHasher<User>());
            Assert.NotNull(await auth.ValidateCredentialsAsync("old@taskflow.com", DbSeeder.DemoPassword));
        }
    }
}