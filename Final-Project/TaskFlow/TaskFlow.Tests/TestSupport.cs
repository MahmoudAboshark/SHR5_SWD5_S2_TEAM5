using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Models;

namespace TaskFlow.Tests
{
    internal static class TestSupport
    {
        // A fresh in-memory database for every test
        public static AppDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new AppDbContext(options);
        }

        // Gives a controller an HttpContext (optionally signed in as the given user) and TempData
        public static T WithUser<T>(this T controller, int? userId, string name = "Test User",
            IServiceProvider? services = null) where T : Controller
        {
            var claims = new List<Claim>();
            if (userId.HasValue)
            {
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()));
                claims.Add(new Claim(ClaimTypes.Name, name));
            }

            var identity = userId.HasValue ? new ClaimsIdentity(claims, "TestAuth") : new ClaimsIdentity();
            var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
            if (services != null) httpContext.RequestServices = services;

            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, new NullTempDataProvider());
            return controller;
        }

        public static async Task<User> AddUserAsync(AppDbContext ctx, string name = "Test User", string? email = null)
        {
            var user = new User
            {
                FullName = name,
                Email = email ?? (name.Replace(" ", ".").ToLowerInvariant() + "@test.local"),
                PasswordHash = "x"
            };
            ctx.Users.Add(user);
            await ctx.SaveChangesAsync();
            return user;
        }

        public static async Task<Project> AddProjectAsync(AppDbContext ctx, string title = "Test Project", int? ownerId = null)
        {
            var project = new Project
            {
                Title = title,
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddDays(10),
                CreatedByUserId = ownerId
            };
            ctx.Projects.Add(project);
            await ctx.SaveChangesAsync();
            return project;
        }

        public static async Task<TaskItem> AddTaskAsync(AppDbContext ctx, int projectId,
            TaskStatusEnum status = TaskStatusEnum.ToDo, int dueInDays = 5, int? assignedTo = null,
            TaskPriority priority = TaskPriority.Medium)
        {
            var task = new TaskItem
            {
                Title = "Test Task",
                ProjectId = projectId,
                Status = status,
                Priority = priority,
                DueDate = DateTime.Today.AddDays(dueInDays),
                AssignedToUserId = assignedTo
            };
            ctx.Tasks.Add(task);
            await ctx.SaveChangesAsync();
            return task;
        }
    }
}
