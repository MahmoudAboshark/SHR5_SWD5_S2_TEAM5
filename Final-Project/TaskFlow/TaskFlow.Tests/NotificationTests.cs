using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.Services;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    public class NotificationTests
    {
        [Fact]
        public async Task TaskCreate_WithAssignee_NotifiesTheAssignee()
        {
            var ctx = CreateContext();
            var project = await AddProjectAsync(ctx);
            var assignee = await AddUserAsync(ctx, "Assignee", "assignee@gmail.com");
            var service = new TaskService(ctx);

            await service.CreateAsync(new TaskItem
            {
                Title = "Fix the bug",
                ProjectId = project.Id,
                DueDate = DateTime.Today.AddDays(3),
                AssignedToUserId = assignee.Id
            });

            var notification = Assert.Single(await ctx.Notifications.ToListAsync());
            Assert.Equal(assignee.Id, notification.UserId);
            Assert.Equal("Notif.TaskAssigned", notification.MessageKey);
            Assert.Equal("Fix the bug", notification.TaskTitle);
            Assert.False(notification.IsRead);
        }

        [Fact]
        public async Task TaskCreate_Unassigned_NotifiesNobody()
        {
            var ctx = CreateContext();
            var project = await AddProjectAsync(ctx);
            var service = new TaskService(ctx);

            await service.CreateAsync(new TaskItem
            {
                Title = "No owner",
                ProjectId = project.Id,
                DueDate = DateTime.Today.AddDays(3)
            });

            Assert.Empty(await ctx.Notifications.ToListAsync());
        }

        [Fact]
        public async Task TaskUpdate_Reassignment_NotifiesTheNewAssignee_OnlyWhenChanged()
        {
            var ctx = CreateContext();
            var project = await AddProjectAsync(ctx);
            var first = await AddUserAsync(ctx, "First", "first@gmail.com");
            var second = await AddUserAsync(ctx, "Second", "second@gmail.com");
            var service = new TaskService(ctx);

            var task = await service.CreateAsync(new TaskItem
            {
                Title = "Task",
                ProjectId = project.Id,
                DueDate = DateTime.Today.AddDays(3),
                AssignedToUserId = first.Id
            });
            Assert.Single(await ctx.Notifications.ToListAsync());

            // Saving without changing the assignee sends nothing new
            task.Description = "updated";
            await service.UpdateAsync(task);
            Assert.Single(await ctx.Notifications.ToListAsync());

            // Reassigning notifies the new assignee (reload detached so the original assignee is comparable)
            var detached = await ctx.Tasks.AsNoTracking().FirstAsync(t => t.Id == task.Id);
            detached.AssignedToUserId = second.Id;
            await service.UpdateAsync(detached);

            Assert.Equal(2, await ctx.Notifications.CountAsync());
            Assert.Equal(second.Id, (await ctx.Notifications.OrderByDescending(n => n.Id).FirstAsync()).UserId);
        }

        [Fact]
        public async Task MarkRead_OnlyAffectsTheRecipient_AndMarkAllReadClearsTheBadge()
        {
            var ctx = CreateContext();
            var user = await AddUserAsync(ctx, "User", "user@gmail.com");
            var other = await AddUserAsync(ctx, "Other", "other@gmail.com");
            var service = new NotificationService(ctx);

            await service.NotifyTaskAssignedAsync(user.Id, 1, "Task A");
            await service.NotifyTaskAssignedAsync(user.Id, 2, "Task B");
            await service.NotifyTaskAssignedAsync(other.Id, 3, "Task C");

            Assert.Equal(2, await service.GetUnreadCountAsync(user.Id));

            // Another user's notification cannot be marked read by this user
            var foreign = await ctx.Notifications.FirstAsync(n => n.UserId == other.Id);
            Assert.False(await service.MarkReadAsync(foreign.Id, user.Id));

            var own = await ctx.Notifications.FirstAsync(n => n.UserId == user.Id);
            Assert.True(await service.MarkReadAsync(own.Id, user.Id));
            Assert.Equal(1, await service.GetUnreadCountAsync(user.Id));

            Assert.Equal(1, await service.MarkAllReadAsync(user.Id));
            Assert.Equal(0, await service.GetUnreadCountAsync(user.Id));
            Assert.Equal(1, await service.GetUnreadCountAsync(other.Id));
        }
    }
}
