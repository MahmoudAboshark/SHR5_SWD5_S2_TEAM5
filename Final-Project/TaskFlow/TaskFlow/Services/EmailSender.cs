using System.Net;
using System.Net.Mail;

namespace TaskFlow.Services
{
    public interface IAppEmailSender
    {
        Task SendAsync(string to, string subject, string body);
    }

    public class SmtpEmailSender : IAppEmailSender
    {
        private readonly IConfiguration _config;
        private readonly IHostEnvironment _env;
        private readonly ILogger<SmtpEmailSender> _logger;

        public SmtpEmailSender(IConfiguration config, IHostEnvironment env, ILogger<SmtpEmailSender> logger)
        {
            _config = config;
            _env = env;
            _logger = logger;
        }

        public async Task SendAsync(string to, string subject, string body)
        {
            var host = _config["Smtp:Host"];
            if (string.IsNullOrWhiteSpace(host))
            {
                if (_env.IsDevelopment())
                {
                    _logger.LogWarning("SMTP not configured. EMAIL to {To} | {Subject} | {Body}", to, subject, body);
                    return;
                }
                throw new InvalidOperationException("SMTP is not configured (Smtp:Host).");
            }

            var port = int.TryParse(_config["Smtp:Port"], out var p) ? p : 587;
            var user = _config["Smtp:User"];
            var password = _config["Smtp:Password"];
            var from = _config["Smtp:From"] ?? user ?? "no-reply@taskflow.local";

            using var client = new SmtpClient(host, port) { EnableSsl = true };
            if (!string.IsNullOrEmpty(user))
                client.Credentials = new NetworkCredential(user, password);

            // The name people see in their inbox. Defaults to TaskFlow; set Smtp:FromName to change it.
            var fromName = _config["Smtp:FromName"];
            if (string.IsNullOrWhiteSpace(fromName)) fromName = "TaskFlow";

            using var message = new MailMessage(new MailAddress(from, fromName.Trim()), new MailAddress(to))
            {
                Subject = subject,
                Body = body
            };
            await client.SendMailAsync(message);
        }
    }
}