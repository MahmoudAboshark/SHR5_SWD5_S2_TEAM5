using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Controllers;
using TaskFlow.Infrastructure;
using TaskFlow.Models;
using TaskFlow.Services;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    // v5.3.2: fixes from the QA review
    public class V532Tests
    {
        private sealed class NoEmail : IAppEmailSender
        {
            public Task SendAsync(string to, string subject, string body) => Task.CompletedTask;
        }

        private static async Task<(TaskFlow.Data.AppDbContext Ctx, User Leader, User Member, Teamwork Team)> TeamAsync()
        {
            var ctx = CreateContext();
            var leader = await AddUserAsync(ctx, "Leader", "lead@gmail.com");
            var member = await AddUserAsync(ctx, "Member", "mem@gmail.com");
            var team = new Teamwork { Name = "T", CreatedByUserId = leader.Id };
            ctx.Teamworks.Add(team);
            ctx.TeamworkMembers.Add(new TeamworkMember { Teamwork = team, UserId = leader.Id, Role = UserRoles.Leader });
            ctx.TeamworkMembers.Add(new TeamworkMember { Teamwork = team, UserId = member.Id, Role = UserRoles.Member });
            await ctx.SaveChangesAsync();
            return (ctx, leader, member, team);
        }

        [Fact]
        public async Task ProjectOwnerWithMemberRole_CanViewAndDeleteAttachments_OnTasksAssignedToOthers()
        {
            var (ctx, owner, other, _) = await TeamAsync();
            owner.Role = UserRoles.Member; // the global role must not matter
            await ctx.SaveChangesAsync();
            var project = await AddProjectAsync(ctx, ownerId: owner.Id);
            var task = await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo, assignedTo: other.Id);
            var attachment = new TaskAttachment { TaskItemId = task.Id, OriginalFileName = "a.pdf", StoredFileName = "x.pdf", ContentType = "application/pdf", UploadedByUserId = other.Id };
            ctx.TaskAttachments.Add(attachment);
            await ctx.SaveChangesAsync();
            var service = new AttachmentService(ctx, null!, null!);

            Assert.True(await service.CanViewTaskAsync(task.Id, owner.Id));
            Assert.True(await service.CanDeleteAsync(attachment, owner.Id));
        }

        [Fact]
        public async Task Code_IsBurnedAfterFiveWrongGuesses_EvenIfTheSixthIsRight()
        {
            var ctx = CreateContext();
            var user = await AddUserAsync(ctx, "U", "u@gmail.com");
            var hasher = new PasswordHasher<User>();
            var service = new VerificationCodeService(ctx, hasher, new NoEmail());
            ctx.VerificationCodes.Add(new VerificationCode
            {
                UserId = user.Id, Purpose = CodePurpose.Activation, CodeHash = hasher.HashPassword(user, "123456"),
                ExpiresAt = DateTime.UtcNow.AddMinutes(10)
            });
            await ctx.SaveChangesAsync();

            for (var i = 0; i < VerificationCodeService.MaxAttempts; i++)
                Assert.False(await service.VerifyAsync(user, CodePurpose.Activation, "000000"));

            Assert.False(await service.VerifyAsync(user, CodePurpose.Activation, "123456"));
        }

        [Fact]
        public async Task Code_StillWorksAfterFewerWrongGuesses()
        {
            var ctx = CreateContext();
            var user = await AddUserAsync(ctx, "U", "u@gmail.com");
            var hasher = new PasswordHasher<User>();
            var service = new VerificationCodeService(ctx, hasher, new NoEmail());
            ctx.VerificationCodes.Add(new VerificationCode
            {
                UserId = user.Id, Purpose = CodePurpose.Activation, CodeHash = hasher.HashPassword(user, "123456"),
                ExpiresAt = DateTime.UtcNow.AddMinutes(10)
            });
            await ctx.SaveChangesAsync();

            for (var i = 0; i < VerificationCodeService.MaxAttempts - 1; i++)
                Assert.False(await service.VerifyAsync(user, CodePurpose.Activation, "000000"));

            Assert.True(await service.VerifyAsync(user, CodePurpose.Activation, "123456"));
        }

        [Fact]
        public async Task CheckIn_BeforeTheStartTime_IsRejected_AndAfterItIsAccepted()
        {
            var (ctx, leader, member, team) = await TeamAsync();
            var service = new AttendanceService(ctx);
            var later = await service.CreateAsync(team.Id, leader.Id, "Later", DateTime.Now.AddHours(2), 30);
            var now = await service.CreateAsync(team.Id, leader.Id, "Now", DateTime.Now.AddMinutes(-1), 30);

            Assert.Equal(CheckInStatus.NotStarted, (await service.CheckInAsync(later.Token, member.Id)).Status);
            Assert.Empty(ctx.AttendanceRecords);
            Assert.Equal(CheckInStatus.Recorded, (await service.CheckInAsync(now.Token, member.Id)).Status);
        }

        [Fact]
        public async Task Csv_StartsFormulaCellsWithAQuote()
        {
            var (ctx, leader, member, team) = await TeamAsync();
            member.FullName = "=HYPERLINK(\"http://x\")";
            await ctx.SaveChangesAsync();
            var service = new AttendanceService(ctx);
            var session = await service.CreateAsync(team.Id, leader.Id, "S", DateTime.Now.AddMinutes(-1), 30);

            var csv = await service.BuildCsvAsync(session.Id);

            Assert.DoesNotContain(",=HYPERLINK", csv);
            Assert.Contains("'=HYPERLINK", csv);
        }

        [Fact]
        public async Task CsvExport_BeginsWithTheUtf8Bom()
        {
            var (ctx, leader, _, team) = await TeamAsync();
            var attendance = new AttendanceService(ctx);
            var session = await attendance.CreateAsync(team.Id, leader.Id, "جلسة", DateTime.Now.AddMinutes(-1), 30);
            var controller = new AttendanceController(attendance, new TeamworkService(ctx)).WithUser(leader.Id);

            var file = Assert.IsType<FileContentResult>(await controller.Export(session.Id));
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, file.FileContents.Take(3).ToArray());

            var series = Assert.IsType<FileContentResult>(await controller.ExportSeries(session.Id));
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, series.FileContents.Take(3).ToArray());
        }

        [Theory]
        [InlineData("/Tasks")]
        [InlineData("/")]
        public void LocalUrl_AcceptsSitePaths(string url) => Assert.True(UrlHelpers.IsLocal(null, url));

        [Theory]
        [InlineData("//evil.example")]
        [InlineData("/\\evil.example")]
        [InlineData("/\t/evil.example")]
        [InlineData("/\n/evil.example")]
        [InlineData("https://evil.example")]
        [InlineData("")]
        public void LocalUrl_RejectsEverythingElse(string url) => Assert.False(UrlHelpers.IsLocal(null, url));

        [Fact]
        public async Task TasksForToday_OnlyListsTasksDueToday()
        {
            var (ctx, _, member, team) = await TeamAsync();
            var project = await AddProjectAsync(ctx, ownerId: member.Id);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo, dueInDays: 0, assignedTo: member.Id);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.InProgress, dueInDays: 5, assignedTo: member.Id);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo, dueInDays: -3, assignedTo: member.Id);

            var today = await new AttendanceService(ctx).GetTasksForDayAsync(member.Id, DateTime.Now);

            Assert.Single(today);
        }

        [Fact]
        public async Task Dashboard_UsesOneScope_OwnProjectsAndAssignedTasks()
        {
            var (ctx, leader, member, _) = await TeamAsync();
            var mine = await AddProjectAsync(ctx, "Mine", leader.Id);
            var theirs = await AddProjectAsync(ctx, "Theirs", member.Id);
            await AddTaskAsync(ctx, mine.Id, TaskStatusEnum.ToDo, priority: TaskPriority.High);                           // counts: my project
            await AddTaskAsync(ctx, theirs.Id, TaskStatusEnum.InProgress, priority: TaskPriority.Low, assignedTo: leader.Id); // counts: assigned to me
            await AddTaskAsync(ctx, theirs.Id, TaskStatusEnum.ToDo, priority: TaskPriority.Medium, assignedTo: member.Id);    // does not count
            var service = new DashboardService(ctx);

            var d = await service.GetDashboardAsync(userId: leader.Id);

            Assert.Equal(2, d.TotalTasks);
            Assert.Equal(new[] { 1, 0, 1 }, d.PriorityCounts);
            Assert.Equal(1, d.TeamMemberCount); // the other person in the team I lead
        }

        [Fact]
        public async Task AssigningATaskToMyself_SendsMeANotification()
        {
            var (ctx, leader, _, _) = await TeamAsync();
            var project = await AddProjectAsync(ctx, ownerId: leader.Id);

            await new TaskService(ctx).CreateAsync(new TaskItem
            {
                Title = "Mine", ProjectId = project.Id, AssignedToUserId = leader.Id, DueDate = DateTime.Today.AddDays(1)
            });

            var n = Assert.Single(ctx.Notifications);
            Assert.Equal(leader.Id, n.UserId);
        }
    }
}
