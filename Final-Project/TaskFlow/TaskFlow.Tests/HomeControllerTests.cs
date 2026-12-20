using Microsoft.AspNetCore.Mvc;
using TaskFlow.Controllers;
using TaskFlow.Models;
using TaskFlow.Services;
using TaskFlow.ViewModels;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    public class HomeControllerTests
    {
        [Fact]
        public async Task Index_BuildsDashboardFromProjectsTasksAndMembers()
        {
            var ctx = CreateContext();
            var user = await AddUserAsync(ctx);

            var done = await AddProjectAsync(ctx, "All done", user.Id);
            await AddTaskAsync(ctx, done.Id, TaskStatusEnum.Completed, priority: TaskPriority.High);

            var active = await AddProjectAsync(ctx, "Still going", user.Id);
            await AddTaskAsync(ctx, active.Id, TaskStatusEnum.ToDo, dueInDays: -2, priority: TaskPriority.Low);
            await AddTaskAsync(ctx, active.Id, TaskStatusEnum.InProgress, dueInDays: 1, priority: TaskPriority.High);

            var controller = new HomeController(
                new DashboardService(ctx), new ProjectService(ctx), new TeamMemberService(ctx)).WithUser(user.Id);

            var result = await controller.Index();

            var model = Assert.IsType<HomeViewModel>(Assert.IsType<ViewResult>(result).Model);
            Assert.Equal(2, model.TotalProjects);
            Assert.Equal(1, model.CompletedProjects);
            Assert.Equal(0, model.TotalMembers); // nobody else is in a team I lead
            Assert.Equal(2, model.OpenTasks);
            Assert.Single(model.Dashboard.OverdueTasks);
            Assert.Single(model.Dashboard.UpcomingTasks);
            Assert.Equal(new[] { 1, 0, 2 }, model.PriorityCounts);
            Assert.Equal(2, model.RecentProjects.Count);
        }
    }
}
