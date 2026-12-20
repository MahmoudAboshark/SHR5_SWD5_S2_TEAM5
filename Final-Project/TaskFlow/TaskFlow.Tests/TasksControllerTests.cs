using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Controllers;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.Services;
using TaskFlow.ViewModels;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    public class TasksControllerTests
    {
        private static (TasksController Controller, AppDbContext Context) Create(int? userId = 1)
        {
            var ctx = CreateContext();
            var controller = new TasksController(new TaskService(ctx), new ProjectService(ctx), new TeamMemberService(ctx))
                .WithUser(userId);
            return (controller, ctx);
        }

        // ---------- UpdateStatus (Kanban drag and drop) ----------

        [Fact]
        public async Task UpdateStatus_ValidMove_ReturnsOkAndPersists()
        {
            var (controller, ctx) = Create();
            var project = await AddProjectAsync(ctx, ownerId: 1);
            var task = await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo);

            var result = await controller.UpdateStatus(task.Id, TaskStatusEnum.InProgress);

            Assert.IsType<OkObjectResult>(result);
            Assert.Equal(TaskStatusEnum.InProgress, (await ctx.Tasks.FindAsync(task.Id))!.Status);
        }

        [Fact]
        public async Task UpdateStatus_SkippingAColumn_ReturnsBadRequestAndKeepsStatus()
        {
            var (controller, ctx) = Create();
            var project = await AddProjectAsync(ctx, ownerId: 1);
            var task = await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo);

            var result = await controller.UpdateStatus(task.Id, TaskStatusEnum.Completed);

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal(TaskStatusEnum.ToDo, (await ctx.Tasks.FindAsync(task.Id))!.Status);
        }

        [Fact]
        public async Task UpdateStatus_UnknownTask_ReturnsNotFound()
        {
            var (controller, _) = Create();

            var result = await controller.UpdateStatus(999, TaskStatusEnum.InProgress);

            Assert.IsType<NotFoundObjectResult>(result);
        }

        [Fact]
        public async Task UpdateStatus_UndefinedStatus_ReturnsBadRequest()
        {
            var (controller, ctx) = Create();
            var project = await AddProjectAsync(ctx, ownerId: 1);
            var task = await AddTaskAsync(ctx, project.Id);

            var result = await controller.UpdateStatus(task.Id, (TaskStatusEnum)99);

            Assert.IsType<BadRequestObjectResult>(result);
        }

        // ---------- Board ----------

        [Fact]
        public async Task Board_GroupsTasksIntoThreeColumns()
        {
            var (controller, ctx) = Create(userId: 7);
            var project = await AddProjectAsync(ctx, ownerId: 7);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.InProgress);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.Completed);

            var result = await controller.Board(projectId: null);

            var model = Assert.IsType<BoardViewModel>(Assert.IsType<ViewResult>(result).Model);
            Assert.Equal(3, model.Columns.Count);
            Assert.Equal(2, model.Columns.Single(c => c.Status == TaskStatusEnum.ToDo).Tasks.Count);
            Assert.Single(model.Columns.Single(c => c.Status == TaskStatusEnum.InProgress).Tasks);
            Assert.Single(model.Columns.Single(c => c.Status == TaskStatusEnum.Completed).Tasks);
            Assert.Equal(7, model.CurrentUserId);
        }

        [Fact]
        public async Task Board_WithProjectId_OnlyShowsThatProjectsTasks()
        {
            var (controller, ctx) = Create();
            var first = await AddProjectAsync(ctx, "First", 1);
            var second = await AddProjectAsync(ctx, "Second", 1);
            await AddTaskAsync(ctx, first.Id);
            await AddTaskAsync(ctx, second.Id);
            await AddTaskAsync(ctx, second.Id);

            var result = await controller.Board(second.Id);

            var model = Assert.IsType<BoardViewModel>(Assert.IsType<ViewResult>(result).Model);
            Assert.Equal(2, model.Columns.Sum(c => c.Tasks.Count));
        }

        // ---------- Create / Delete ----------

        [Fact]
        public async Task Create_InvalidModel_ReturnsViewWithDropdownData()
        {
            var (controller, ctx) = Create();
            await AddProjectAsync(ctx, ownerId: 1);
            controller.ModelState.AddModelError("Title", "Title is required.");
            var form = new TaskFormViewModel();

            var result = await controller.Create(form);

            var view = Assert.IsType<ViewResult>(result);
            Assert.Same(form, view.Model);
            Assert.Single(form.Projects);
            Assert.Empty(await ctx.Tasks.ToListAsync());
        }

        [Fact]
        public async Task Create_PastDueDate_ReturnsViewWithModelError()
        {
            var (controller, ctx) = Create();
            var project = await AddProjectAsync(ctx, ownerId: 1);
            var form = new TaskFormViewModel
            {
                Title = "Late task",
                ProjectId = project.Id,
                DueDate = DateTime.Today.AddDays(-1)
            };

            var result = await controller.Create(form);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.Empty(await ctx.Tasks.ToListAsync());
        }

        [Fact]
        public async Task Create_Valid_PersistsTaskAndRedirectsToIndex()
        {
            var (controller, ctx) = Create();
            var project = await AddProjectAsync(ctx, ownerId: 1);
            var form = new TaskFormViewModel
            {
                Title = "  Write docs  ",
                ProjectId = project.Id,
                Priority = TaskPriority.High,
                DueDate = DateTime.Today.AddDays(3)
            };

            var result = await controller.Create(form);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            var saved = Assert.Single(await ctx.Tasks.ToListAsync());
            Assert.Equal("Write docs", saved.Title);
            Assert.Equal(TaskStatusEnum.ToDo, saved.Status);
        }

        [Fact]
        public async Task Delete_RemovesTask()
        {
            var (controller, ctx) = Create();
            var project = await AddProjectAsync(ctx, ownerId: 1);
            var task = await AddTaskAsync(ctx, project.Id);

            var result = await controller.Delete(task.Id);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Empty(await ctx.Tasks.ToListAsync());
        }

        [Fact]
        public async Task Edit_UnknownTask_ReturnsNotFound()
        {
            var (controller, _) = Create();

            var result = await controller.Edit(123);

            Assert.IsType<NotFoundResult>(result);
        }

        // ---------- Index filtering ----------

        [Fact]
        public async Task Index_SearchAndStatusFilter_ReturnOnlyMatchingTasks()
        {
            var (controller, ctx) = Create();
            var project = await AddProjectAsync(ctx, ownerId: 1);
            ctx.Tasks.AddRange(
                new TaskItem { Title = "Fix login bug", ProjectId = project.Id, Status = TaskStatusEnum.InProgress, DueDate = DateTime.Today },
                new TaskItem { Title = "Fix navbar", ProjectId = project.Id, Status = TaskStatusEnum.ToDo, DueDate = DateTime.Today },
                new TaskItem { Title = "Write docs", ProjectId = project.Id, Status = TaskStatusEnum.InProgress, DueDate = DateTime.Today });
            await ctx.SaveChangesAsync();

            var result = await controller.Index(new TaskFilterViewModel { Search = "fix", Status = TaskStatusEnum.InProgress });

            var model = Assert.IsType<TaskFilterViewModel>(Assert.IsType<ViewResult>(result).Model);
            var task = Assert.Single(model.Tasks);
            Assert.Equal("Fix login bug", task.Title);
        }

        [Fact]
        public async Task Create_AssigningToSomeoneOutsideMyTeams_IsRejected()
        {
            var (controller, ctx) = Create(userId: 1);
            await AddUserAsync(ctx, "Me"); // id 1
            var project = await AddProjectAsync(ctx, ownerId: 1);
            var stranger = await AddUserAsync(ctx, "Stranger");

            var result = await controller.Create(new TaskFlow.ViewModels.TaskFormViewModel
            {
                Title = "Do it", ProjectId = project.Id, AssignedToUserId = stranger.Id,
                DueDate = DateTime.Today.AddDays(2)
            });

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.Empty(await ctx.Tasks.ToListAsync());
        }

        [Fact]
        public async Task Create_AssigningToAMemberOfATeamILead_Works_AndMemberSeesAndMovesIt()
        {
            var ctx = CreateContext();
            var leader = await AddUserAsync(ctx, "Leader");
            var member = await AddUserAsync(ctx, "Member");
            var team = new Teamwork { Name = "T", CreatedByUserId = leader.Id };
            ctx.Teamworks.Add(team);
            ctx.TeamworkMembers.Add(new TeamworkMember { Teamwork = team, UserId = leader.Id, Role = UserRoles.Leader });
            ctx.TeamworkMembers.Add(new TeamworkMember { Teamwork = team, UserId = member.Id, Role = UserRoles.Member });
            await ctx.SaveChangesAsync();
            var project = await AddProjectAsync(ctx, ownerId: leader.Id);
            var leaderCtl = new TasksController(new TaskService(ctx), new ProjectService(ctx), new TeamMemberService(ctx),
                null!, new TeamworkService(ctx)).WithUser(leader.Id);

            var result = await leaderCtl.Create(new TaskFlow.ViewModels.TaskFormViewModel
            {
                Title = "Write report", ProjectId = project.Id, AssignedToUserId = member.Id,
                DueDate = DateTime.Today.AddDays(2)
            });

            Assert.IsType<RedirectToActionResult>(result);
            var task = Assert.Single(await ctx.Tasks.ToListAsync());
            Assert.Equal(member.Id, task.AssignedToUserId);

            // The member sees it on their list and can move it; the leader sees the new status
            var memberCtl = new TasksController(new TaskService(ctx), new ProjectService(ctx), new TeamMemberService(ctx))
                .WithUser(member.Id);
            var index = Assert.IsType<TaskFlow.ViewModels.TaskFilterViewModel>(
                Assert.IsType<ViewResult>(await memberCtl.Index(new TaskFlow.ViewModels.TaskFilterViewModel())).Model);
            Assert.Single(index.Tasks);
            Assert.IsType<OkObjectResult>(await memberCtl.UpdateStatus(task.Id, TaskStatusEnum.InProgress));
            Assert.Equal(TaskStatusEnum.InProgress, (await ctx.Tasks.FindAsync(task.Id))!.Status);
        }
    }
}
