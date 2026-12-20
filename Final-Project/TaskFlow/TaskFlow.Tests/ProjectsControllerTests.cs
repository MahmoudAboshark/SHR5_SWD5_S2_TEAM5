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
    public class ProjectsControllerTests
    {
        private static ProjectsController CreateController(AppDbContext ctx, int? userId) =>
            new ProjectsController(new ProjectService(ctx), new TeamMemberService(ctx)).WithUser(userId);

        [Fact]
        public async Task Create_Valid_SavesPersonalProject_OwnedByCreator_NobodyElseAdded()
        {
            var ctx = CreateContext();
            var creator = await AddUserAsync(ctx, "Creator One");
            var other = await AddUserAsync(ctx, "Other Person");
            var controller = CreateController(ctx, creator.Id);

            var form = new ProjectFormViewModel
            {
                Title = "Brand new project",
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddDays(14),
                MemberIds = new List<int> { other.Id }
            };

            var result = await controller.Create(form);

            Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
            var project = Assert.Single(await ctx.Projects.ToListAsync());
            Assert.Equal(creator.Id, project.CreatedByUserId);

            var members = await ctx.ProjectMembers.Where(m => m.ProjectId == project.Id).ToListAsync();
            // Personal space: the creator is the only person attached, MemberIds are ignored
            Assert.Equal("Admin", Assert.Single(members).Role);
            Assert.Equal(creator.Id, members.Single().UserId);
        }

        [Fact]
        public async Task Create_EndBeforeStart_ReturnsViewWithModelError_AndSavesNothing()
        {
            var ctx = CreateContext();
            var user = await AddUserAsync(ctx);
            var controller = CreateController(ctx, user.Id);

            var form = new ProjectFormViewModel
            {
                Title = "Backwards dates",
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddDays(-3)
            };

            var result = await controller.Create(form);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.Empty(await ctx.Projects.ToListAsync());
        }

        [Fact]
        public async Task Create_InvalidModelState_ReturnsViewWithNoOtherUsersOffered()
        {
            var ctx = CreateContext();
            var user = await AddUserAsync(ctx);
            var controller = CreateController(ctx, user.Id);
            controller.ModelState.AddModelError("Title", "Title is required.");
            var form = new ProjectFormViewModel();

            var result = await controller.Create(form);

            Assert.Same(form, Assert.IsType<ViewResult>(result).Model);
            Assert.Empty(form.Users);
        }

        [Fact]
        public async Task Edit_Valid_UpdatesProject_AndLeavesMembersAlone()
        {
            var ctx = CreateContext();
            var a = await AddUserAsync(ctx, "User A");
            var b = await AddUserAsync(ctx, "User B");
            var c = await AddUserAsync(ctx, "User C");
            var project = await AddProjectAsync(ctx, "Old title", a.Id);
            var members = new TeamMemberService(ctx);
            await members.AddMemberAsync(project.Id, a.Id);
            await members.AddMemberAsync(project.Id, b.Id);
            var controller = CreateController(ctx, a.Id);

            var form = new ProjectFormViewModel
            {
                Id = project.Id,
                Title = "New title",
                StartDate = project.StartDate,
                EndDate = project.EndDate,
                MemberIds = new List<int> { b.Id, c.Id }
            };

            var result = await controller.Edit(project.Id, form);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("New title", (await ctx.Projects.FindAsync(project.Id))!.Title);

            var userIds = (await ctx.ProjectMembers.Where(m => m.ProjectId == project.Id).ToListAsync())
                .Select(m => m.UserId)
                .OrderBy(id => id)
                .ToList();
            Assert.Equal(new List<int> { a.Id, b.Id }.OrderBy(id => id).ToList(), userIds);
        }

        [Fact]
        public async Task Edit_IdMismatch_ReturnsNotFound()
        {
            var ctx = CreateContext();
            var controller = CreateController(ctx, 1);

            var result = await controller.Edit(1, new ProjectFormViewModel { Id = 2 });

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Delete_RemovesProject()
        {
            var ctx = CreateContext();
            var project = await AddProjectAsync(ctx, ownerId: 1);
            var controller = CreateController(ctx, 1);

            var result = await controller.Delete(project.Id);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Empty(await ctx.Projects.ToListAsync());
        }

        [Fact]
        public async Task Details_UnknownProject_ReturnsNotFound()
        {
            var ctx = CreateContext();
            var controller = CreateController(ctx, 1);

            var result = await controller.Details(404);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_OffersNoOtherUsers_ProjectsArePersonal()
        {
            var ctx = CreateContext();
            var member = await AddUserAsync(ctx, "Already Member");
            await AddUserAsync(ctx, "Not Yet");
            var project = await AddProjectAsync(ctx, ownerId: member.Id);
            await new TeamMemberService(ctx).AddMemberAsync(project.Id, member.Id);
            var controller = CreateController(ctx, member.Id);

            var result = await controller.Details(project.Id);

            var model = Assert.IsType<ProjectDetailsViewModel>(Assert.IsType<ViewResult>(result).Model);
            Assert.Empty(model.AvailableUsers);
        }

        [Fact]
        public async Task Index_ShowsOnlyMyOwnProjects()
        {
            var ctx = CreateContext();
            var me = await AddUserAsync(ctx, "Me");
            var other = await AddUserAsync(ctx, "Other");
            await AddProjectAsync(ctx, "Mine", me.Id);
            await AddProjectAsync(ctx, "Theirs", other.Id);
            var controller = CreateController(ctx, me.Id);

            var model = Assert.IsAssignableFrom<IEnumerable<ProjectCardViewModel>>(
                Assert.IsType<ViewResult>(await controller.Index()).Model);

            Assert.Equal("Mine", Assert.Single(model).Title);
        }

        [Fact]
        public async Task Details_OfSomeoneElsesProject_IsForbidden()
        {
            var ctx = CreateContext();
            var me = await AddUserAsync(ctx, "Me");
            var other = await AddUserAsync(ctx, "Other");
            var project = await AddProjectAsync(ctx, "Theirs", other.Id);

            Assert.IsType<ForbidResult>(await CreateController(ctx, me.Id).Details(project.Id));
        }

        [Fact]
        public async Task Edit_And_Delete_OfSomeoneElsesProject_AreForbidden()
        {
            var ctx = CreateContext();
            var me = await AddUserAsync(ctx, "Me");
            var other = await AddUserAsync(ctx, "Other");
            var project = await AddProjectAsync(ctx, "Theirs", other.Id);
            var controller = CreateController(ctx, me.Id);

            Assert.IsType<ForbidResult>(await controller.Edit(project.Id));
            Assert.IsType<ForbidResult>(await controller.Delete(project.Id));
            Assert.Single(await ctx.Projects.ToListAsync());
        }

        [Fact]
        public void ProjectsAndTasksControllers_NoLongerRequireTheGlobalLeaderRole()
        {
            foreach (var type in new[] { typeof(ProjectsController), typeof(TasksController) })
            foreach (var method in type.GetMethods())
            {
                var attrs = method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
                    .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>();
                Assert.DoesNotContain(attrs, a => a.Roles == "Leader");
            }
        }

        [Fact]
        public void LayoutAndCss_NoLongerHideCreateLinksFromMembers()
        {
            var root = AppContext.BaseDirectory;
            while (root != null && !Directory.Exists(Path.Combine(root, "TaskFlow", "wwwroot"))) root = Path.GetDirectoryName(root);
            Assert.NotNull(root);
            Assert.DoesNotContain("role-member", File.ReadAllText(Path.Combine(root!, "TaskFlow", "wwwroot", "css", "site.css")));
            Assert.DoesNotContain("role-member", File.ReadAllText(Path.Combine(root!, "TaskFlow", "Views", "Shared", "_Layout.cshtml")));
        }
    }
}
