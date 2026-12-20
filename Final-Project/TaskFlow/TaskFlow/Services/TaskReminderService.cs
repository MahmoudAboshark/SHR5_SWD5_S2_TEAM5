using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Infrastructure;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    // One reminder per task: when it is due today or tomorrow and not completed, the assignee gets a
    // bell notification and an email. DueReminderSentAt makes sure it is never sent twice.
    public class TaskReminderService : ITaskReminderService
    {
        private readonly AppDbContext _context;
        private readonly IAppEmailSender _email;
        private readonly ILogger<TaskReminderService> _logger;

        public TaskReminderService(AppDbContext context, IAppEmailSender email, ILogger<TaskReminderService> logger)
        {
            _context = context;
            _email = email;
            _logger = logger;
        }

        public async Task<int> SendDueRemindersAsync()
        {
            var today = AppClock.Today;
            var limit = today.AddDays(2); // DueDate < today + 2 days means due today or tomorrow

            var due = await _context.Tasks
                .Include(t => t.AssignedToUser)
                .Where(t => t.AssignedToUserId != null
                            && t.Status != TaskStatusEnum.Completed
                            && t.DueReminderSentAt == null
                            && t.DueDate >= today && t.DueDate < limit)
                .ToListAsync();
            if (due.Count == 0) return 0;

            var emails = new List<(string To, string Subject, string Body)>();
            foreach (var task in due)
            {
                var user = task.AssignedToUser!;
                var title = task.Title.Length > 200 ? task.Title.Substring(0, 200) : task.Title;
                task.DueReminderSentAt = AppClock.Now;
                _context.Notifications.Add(new Notification
                {
                    UserId = user.Id,
                    MessageKey = "Notif.TaskDueSoon",
                    TaskId = task.Id,
                    TaskTitle = title,
                    CreatedAt = AppClock.Now
                });

                // Both languages in one email: the account has no stored language
                var ar = new CultureInfo("ar");
                var en = new CultureInfo("en");
                var dueText = task.DueDate.ToString("dd MMM yyyy", en);
                var subject = string.Format(en, AppText.Get("Email.DueSoonSubject", en), title);
                var body = string.Format(ar, AppText.Get("Email.DueSoonBody", ar), user.FullName, title, dueText)
                           + "\n\n-----\n\n"
                           + string.Format(en, AppText.Get("Email.DueSoonBody", en), user.FullName, title, dueText);
                emails.Add((user.Email, subject, body));
            }

            // Save first: if the email provider is down the reminder is still in the bell and is not retried forever
            await _context.SaveChangesAsync();

            foreach (var (to, subject, body) in emails)
            {
                try { await _email.SendAsync(to, subject, body); }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Due reminder email to {To} failed", to);
                }
            }
            return due.Count;
        }
    }

    // Checks every 10 minutes. Cheap: one indexed-free query over open tasks due in the next 2 days.
    public class TaskReminderBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<TaskReminderBackgroundService> _logger;

        public TaskReminderBackgroundService(IServiceScopeFactory scopes, ILogger<TaskReminderBackgroundService> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var reminders = scope.ServiceProvider.GetRequiredService<ITaskReminderService>();
                    await reminders.SendDueRemindersAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Task reminder run failed");
                }

                try { await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken); }
                catch (OperationCanceledException) { }
            }
        }
    }
}
