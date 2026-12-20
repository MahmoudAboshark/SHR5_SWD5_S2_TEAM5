using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Models;

namespace TaskFlow.Data
{
    // Development only (Program.cs calls it only when the environment is Development).
    // Deletes every user and all related data, then creates exactly one account:
    // the Leader below, already activated, with the password from the configuration key Seed:AdminPassword.
    // It only runs when Seed:ResetOnStartup is true. If the password key is empty nothing is deleted and nothing is created.
    // The old DbSeeder is kept as it is, because the existing tests use it.
    public static class DevDatabaseReset
    {
        public const string AdminEmail = "mahamed22440@gmail.com";

        public static async Task RunAsync(AppDbContext context, IConfiguration config, ILogger logger)
        {
            // Opt-in: wiping the database must be asked for explicitly (Seed:ResetOnStartup=true)
            if (!config.GetValue<bool>("Seed:ResetOnStartup"))
            {
                logger.LogInformation("Development database reset is off (set Seed:ResetOnStartup=true to run it).");
                return;
            }

            var password = config["Seed:AdminPassword"];
            if (string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning(
                    "Development database reset skipped: Seed:AdminPassword is empty. Nothing was deleted.");
                return;
            }

            await using var transaction = await context.Database.BeginTransactionAsync();

            // Children first, because of the Restrict foreign keys
            await context.AttendanceRecords.ExecuteDeleteAsync();
            await context.AttendanceSessions.ExecuteDeleteAsync();
            await context.TaskAttachments.ExecuteDeleteAsync();
            await context.Tasks.ExecuteDeleteAsync();
            await context.ProjectMembers.ExecuteDeleteAsync();
            await context.Projects.ExecuteDeleteAsync();
            await context.Invites.ExecuteDeleteAsync();
            await context.TeamworkMembers.ExecuteDeleteAsync();
            await context.Teamworks.ExecuteDeleteAsync();
            await context.VerificationCodes.ExecuteDeleteAsync();
            await context.Users.ExecuteDeleteAsync();

            var admin = new User
            {
                FullName = "Admin",
                Email = AdminEmail,
                Role = UserRoles.Leader,
                IsActive = true,
                CreatedAt = AppClock.Now
            };
            admin.PasswordHash = new PasswordHasher<User>().HashPassword(admin, password);

            context.Users.Add(admin);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            logger.LogWarning(
                "Development database reset done: all users and data deleted, admin {Email} created.", AdminEmail);
        }
    }
}