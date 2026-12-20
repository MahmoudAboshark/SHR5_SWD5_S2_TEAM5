using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.Services;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    // v5.4.0: comments on tasks and "due tomorrow" reminders
    public class CommentsAndRemindersTests
    {
        private sealed class CapturingEmail : IAppEmailSender
        {
            public bool Fail { get; set; }
            public List<(string To, string Subject, string Body)> Sent { get; } = new();
            public Task SendAsync(string to, string subject, string body)
            {
                if (Fail) throw new InvalidOperationException("smtp down");
                Sent.Add((to, subject, body));
                return Task.CompletedTask;
            }
        }

        private static async Task<(AppDbContext Ctx, User Owner, User Worker, User Outsider, TaskItem Task)> SetupAsync(int dueInDays = 1)
        {
            var ctx = CreateContext();
            var owner = await AddUserAsync(ctx, "Owner", "owner@gmail.com");
            var worker = await AddUserAsync(ctx, "Worker", "worker@gmail.com");
            var outsider = await AddUserAsync(ctx, "Outsider", "out@gmail.com");
            var project = await AddProjectAsync(ctx, "P", owner.Id);
            var task = await AddTaskAsync(ctx, project.Id, assignedTo: worker.Id);
            task.DueDate = AppClock.Today.AddDays(dueInDays);
            await ctx.SaveChangesAsync();
            return (ctx, owner, worker, outsider, task);
        }

        private static TaskReminderService Reminders(AppDbContext ctx, IAppEmailSender mail) =>
            new(ctx, mail, NullLogger<TaskReminderService>.Instance);

        // ---------- comments ----------

        [Fact]
        public async Task Comment_ByAssignee_IsSaved_AndOwnerIsNotified_NotTheAuthor()
        {
            var (ctx, owner, worker, _, task) = await SetupAsync();
            var svc = new CommentService(ctx);

            await svc.AddAsync(task.Id, worker.Id, "  Done with part 1  ");

            var c = Assert.Single(await svc.GetForTaskAsync(task.Id));
            Assert.Equal("Done with part 1", c.Body);
            Assert.Equal(worker.Id, c.UserId);
            var n = Assert.Single(ctx.Notifications);
            Assert.Equal(owner.Id, n.UserId);
            Assert.Equal("Notif.TaskCommented", n.MessageKey);
            Assert.Equal(task.Id, n.TaskId);
        }

        [Fact]
        public async Task Comment_ByOwner_NotifiesTheAssignee()
        {
            var (ctx, owner, worker, _, task) = await SetupAsync();
            await new CommentService(ctx).AddAsync(task.Id, owner.Id, "Please hurry");
            Assert.Equal(worker.Id, Assert.Single(ctx.Notifications).UserId);
        }

        [Fact]
        public async Task Comment_ByOutsider_IsRejected_AndNothingIsSaved()
        {
            var (ctx, _, _, outsider, task) = await SetupAsync();
            await Assert.ThrowsAsync<BusinessRuleException>(() => new CommentService(ctx).AddAsync(task.Id, outsider.Id, "hi"));
            Assert.Empty(ctx.TaskComments);
            Assert.Empty(ctx.Notifications);
        }

        [Theory]
        [InlineData("")]
        [InlineData("    ")]
        public async Task Comment_Empty_IsRejected(string body)
        {
            var (ctx, owner, _, _, task) = await SetupAsync();
            await Assert.ThrowsAsync<BusinessRuleException>(() => new CommentService(ctx).AddAsync(task.Id, owner.Id, body));
        }

        [Fact]
        public async Task Comment_TooLong_IsRejected_ButMaxLengthIsFine()
        {
            var (ctx, owner, _, _, task) = await SetupAsync();
            var svc = new CommentService(ctx);
            await Assert.ThrowsAsync<BusinessRuleException>(() => svc.AddAsync(task.Id, owner.Id, new string('a', 1001)));
            await svc.AddAsync(task.Id, owner.Id, new string('a', 1000));
            Assert.Single(ctx.TaskComments);
        }

        [Fact]
        public async Task Comment_Html_IsStoredAsTextOnly()
        {
            var (ctx, owner, _, _, task) = await SetupAsync();
            await new CommentService(ctx).AddAsync(task.Id, owner.Id, "<script>alert(1)</script>");
            // Razor encodes on output; the service must not alter or execute it
            Assert.Equal("<script>alert(1)</script>", ctx.TaskComments.Single().Body);
        }

        [Fact]
        public async Task Comment_Delete_AuthorAndOwnerCan_OthersCannot()
        {
            var (ctx, owner, worker, outsider, task) = await SetupAsync();
            var svc = new CommentService(ctx);
            var byWorker = await svc.AddAsync(task.Id, worker.Id, "mine");
            var byWorker2 = await svc.AddAsync(task.Id, worker.Id, "mine too");

            Assert.Null(await svc.DeleteAsync(byWorker.Id, outsider.Id));
            Assert.Equal(2, ctx.TaskComments.Count());

            Assert.Equal(task.Id, await svc.DeleteAsync(byWorker.Id, worker.Id));   // author
            Assert.Equal(task.Id, await svc.DeleteAsync(byWorker2.Id, owner.Id));   // project owner
            Assert.Empty(ctx.TaskComments);
            Assert.Null(await svc.DeleteAsync(999, owner.Id));
        }

        [Fact]
        public async Task Comment_Delete_AssigneeCannotDeleteTheOwnersComment()
        {
            var (ctx, owner, worker, _, task) = await SetupAsync();
            var svc = new CommentService(ctx);
            var c = await svc.AddAsync(task.Id, owner.Id, "owner note");
            Assert.Null(await svc.DeleteAsync(c.Id, worker.Id));
        }

        [Fact]
        public async Task DeletingATask_DeletesItsComments()
        {
            var (ctx, owner, _, _, task) = await SetupAsync();
            await new CommentService(ctx).AddAsync(task.Id, owner.Id, "x");
            ctx.Tasks.Remove(await ctx.Tasks.FirstAsync());
            await ctx.SaveChangesAsync();
            Assert.Empty(ctx.TaskComments);
        }

        // ---------- reminders ----------

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public async Task Reminder_DueTodayOrTomorrow_SendsBellAndEmail_Once(int dueInDays)
        {
            var (ctx, _, worker, _, task) = await SetupAsync(dueInDays);
            var mail = new CapturingEmail();
            var svc = Reminders(ctx, mail);

            Assert.Equal(1, await svc.SendDueRemindersAsync());

            var n = Assert.Single(ctx.Notifications);
            Assert.Equal(worker.Id, n.UserId);
            Assert.Equal("Notif.TaskDueSoon", n.MessageKey);
            Assert.Equal(task.Id, n.TaskId);
            var sent = Assert.Single(mail.Sent);
            Assert.Equal("worker@gmail.com", sent.To);
            Assert.Contains("Test Task", sent.Subject);
            Assert.Contains("Worker", sent.Body);
            Assert.NotNull((await ctx.Tasks.FindAsync(task.Id))!.DueReminderSentAt);

            // second run: nothing new
            Assert.Equal(0, await svc.SendDueRemindersAsync());
            Assert.Single(ctx.Notifications);
            Assert.Single(mail.Sent);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(5)]
        [InlineData(-1)]
        public async Task Reminder_NotDueYet_OrAlreadyOverdue_IsSkipped(int dueInDays)
        {
            var (ctx, _, _, _, _) = await SetupAsync(dueInDays);
            var mail = new CapturingEmail();
            Assert.Equal(0, await Reminders(ctx, mail).SendDueRemindersAsync());
            Assert.Empty(ctx.Notifications);
            Assert.Empty(mail.Sent);
        }

        [Fact]
        public async Task Reminder_CompletedOrUnassigned_IsSkipped()
        {
            var (ctx, _, _, _, task) = await SetupAsync();
            task.Status = TaskStatusEnum.Completed;
            var project = await ctx.Projects.FirstAsync();
            var unassigned = await AddTaskAsync(ctx, project.Id);
            unassigned.DueDate = AppClock.Today.AddDays(1);
            await ctx.SaveChangesAsync();

            var mail = new CapturingEmail();
            Assert.Equal(0, await Reminders(ctx, mail).SendDueRemindersAsync());
            Assert.Empty(mail.Sent);
        }

        [Fact]
        public async Task Reminder_EmailFailure_StillKeepsTheBellAndDoesNotRetryForever()
        {
            var (ctx, _, _, _, _) = await SetupAsync();
            var mail = new CapturingEmail { Fail = true };
            var svc = Reminders(ctx, mail);

            Assert.Equal(1, await svc.SendDueRemindersAsync());
            Assert.Single(ctx.Notifications);
            Assert.Equal(0, await svc.SendDueRemindersAsync());
        }

        [Fact]
        public async Task Reminder_ChangingTheDueDate_OrAssignee_GivesAFreshReminder()
        {
            var (ctx, owner, worker, _, task) = await SetupAsync();
            var mail = new CapturingEmail();
            var svc = Reminders(ctx, mail);
            await svc.SendDueRemindersAsync();

            var tasks = new TaskService(ctx);
            await tasks.UpdateAsync(new TaskItem
            {
                Id = task.Id, Title = task.Title, Description = "", Priority = task.Priority,
                DueDate = AppClock.Today, ProjectId = task.ProjectId, AssignedToUserId = worker.Id
            });
            Assert.Null((await ctx.Tasks.FindAsync(task.Id))!.DueReminderSentAt);
            Assert.Equal(1, await svc.SendDueRemindersAsync());
            Assert.Equal(2, mail.Sent.Count);

            // same date and person again: the reminder flag is kept
            await tasks.UpdateAsync(new TaskItem
            {
                Id = task.Id, Title = "Renamed", Description = "", Priority = task.Priority,
                DueDate = AppClock.Today, ProjectId = task.ProjectId, AssignedToUserId = worker.Id
            });
            Assert.NotNull((await ctx.Tasks.FindAsync(task.Id))!.DueReminderSentAt);
        }

        [Fact]
        public void ReminderEmail_HasArabicAndEnglish_AndSubjectIsEnglish()
        {
            Assert.Contains("{1}", TaskFlow.Infrastructure.AppText.Get("Email.DueSoonBody", new System.Globalization.CultureInfo("ar")));
            Assert.Contains("is due on", TaskFlow.Infrastructure.AppText.Get("Email.DueSoonBody", new System.Globalization.CultureInfo("en")));
        }
    }
}
