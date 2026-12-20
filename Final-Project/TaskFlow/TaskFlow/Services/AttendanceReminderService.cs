using Microsoft.Extensions.Hosting;

namespace TaskFlow.Services
{
    // Every 30 seconds: members of a team get a bell notification when one of its daily
    // attendance sessions has started, so they know to scan today's QR code.
    public class AttendanceReminderService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<AttendanceReminderService> _logger;

        public AttendanceReminderService(IServiceScopeFactory scopes, ILogger<AttendanceReminderService> logger)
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
                    var attendance = scope.ServiceProvider.GetRequiredService<IAttendanceService>();
                    await attendance.SendDueRemindersAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Attendance reminder run failed");
                }

                try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
                catch (OperationCanceledException) { }
            }
        }
    }
}
