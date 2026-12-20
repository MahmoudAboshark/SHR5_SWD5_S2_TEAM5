using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Models;

namespace TaskFlow.Data
{
    // Sample data for local development. Program.cs only calls this when the environment is Development.
    public static class DbSeeder
    {
        // Every seeded user can log in with this password (development only!)
        public const string DemoPassword = "Password123!";

        // Value the earlier seeder stored instead of a real password hash
        private const string LegacyPlaceholderHash = "seed-hash";

        public static async Task SeedAsync(AppDbContext context)
        {
            var hasher = new PasswordHasher<User>();

            // Run only once: skip if users already exist (but repair placeholder passwords from older seeds)
            if (await context.Users.AnyAsync())
            {
                await RepairPlaceholderPasswordsAsync(context, hasher);
                return;
            }

            var today = AppClock.Today;

            // ----- Users (login-capable: password = DemoPassword) -----
            var users = new List<User>
            {
                new() { FullName = "Ahmed Ehab",  Email = "ahmed@taskflow.com" },
                new() { FullName = "Ahmed Ezzab", Email = "ezzab@taskflow.com" },
                new() { FullName = "Soheila",     Email = "soheila@taskflow.com" },
                new() { FullName = "Ragda",       Email = "ragda@taskflow.com" }
            };
            foreach (var user in users)
            {
                user.PasswordHash = hasher.HashPassword(user, DemoPassword);
                user.IsActive = true; // demo users can sign in right away
            }

            context.Users.AddRange(users);
            await context.SaveChangesAsync();

            // ----- Projects -----
            var projects = new List<Project>
            {
                new()
                {
                    Title = "Website Redesign",
                    Description = "Redesign the company website with a modern look.",
                    StartDate = today.AddDays(-20), EndDate = today.AddDays(30),
                    CreatedByUserId = users[0].Id
                },
                new()
                {
                    Title = "Mobile App Launch",
                    Description = "Build and release the first version of the mobile app.",
                    StartDate = today.AddDays(-10), EndDate = today.AddDays(60),
                    CreatedByUserId = users[1].Id
                },
                new()
                {
                    Title = "Internal Documentation",
                    Description = "Write onboarding and process documentation.",
                    StartDate = today, EndDate = today.AddDays(14),
                    CreatedByUserId = users[0].Id
                }
            };
            context.Projects.AddRange(projects);
            await context.SaveChangesAsync();

            // ----- Project members -----
            context.ProjectMembers.AddRange(
                new ProjectMember { ProjectId = projects[0].Id, UserId = users[0].Id, Role = "Admin" },
                new ProjectMember { ProjectId = projects[0].Id, UserId = users[2].Id, Role = "Member" },
                new ProjectMember { ProjectId = projects[0].Id, UserId = users[3].Id, Role = "Member" },
                new ProjectMember { ProjectId = projects[1].Id, UserId = users[1].Id, Role = "Admin" },
                new ProjectMember { ProjectId = projects[1].Id, UserId = users[0].Id, Role = "Member" },
                new ProjectMember { ProjectId = projects[2].Id, UserId = users[0].Id, Role = "Admin" },
                new ProjectMember { ProjectId = projects[2].Id, UserId = users[3].Id, Role = "Member" }
            );

            // ----- Tasks (mix of statuses, priorities, overdue and upcoming) -----
            context.Tasks.AddRange(
                // Website Redesign
                new TaskItem { Title = "Create wireframes",      Description = "Low-fidelity wireframes for all pages.", Priority = TaskPriority.High,   Status = TaskStatusEnum.Completed,  DueDate = today.AddDays(-5), ProjectId = projects[0].Id, AssignedToUserId = users[2].Id },
                new TaskItem { Title = "Design color palette",   Description = "Pick brand colors and fonts.",           Priority = TaskPriority.Medium, Status = TaskStatusEnum.Completed,  DueDate = today.AddDays(-3), ProjectId = projects[0].Id, AssignedToUserId = users[2].Id },
                new TaskItem { Title = "Build landing page",     Description = "Implement the landing page in HTML/CSS.", Priority = TaskPriority.High,   Status = TaskStatusEnum.InProgress, DueDate = today.AddDays(2),  ProjectId = projects[0].Id, AssignedToUserId = users[3].Id },
                new TaskItem { Title = "Fix navbar on mobile",   Description = "Navbar breaks on small screens.",         Priority = TaskPriority.Medium, Status = TaskStatusEnum.ToDo,       DueDate = today.AddDays(-1), ProjectId = projects[0].Id, AssignedToUserId = users[3].Id },
                new TaskItem { Title = "Write page content",     Description = "Final copy for every page.",              Priority = TaskPriority.Low,    Status = TaskStatusEnum.ToDo,       DueDate = today.AddDays(15), ProjectId = projects[0].Id, AssignedToUserId = null },

                // Mobile App Launch
                new TaskItem { Title = "Set up CI/CD pipeline",  Description = "Automated build and deploy.",             Priority = TaskPriority.High,   Status = TaskStatusEnum.InProgress, DueDate = today.AddDays(3),  ProjectId = projects[1].Id, AssignedToUserId = users[1].Id },
                new TaskItem { Title = "Implement login screen", Description = "Login UI and validation.",                Priority = TaskPriority.High,   Status = TaskStatusEnum.ToDo,       DueDate = today.AddDays(10), ProjectId = projects[1].Id, AssignedToUserId = users[0].Id },
                new TaskItem { Title = "Prepare store listing",  Description = "Screenshots and description.",            Priority = TaskPriority.Low,    Status = TaskStatusEnum.ToDo,       DueDate = today.AddDays(45), ProjectId = projects[1].Id, AssignedToUserId = null },

                // Internal Documentation
                new TaskItem { Title = "Write onboarding guide", Description = "Steps for new team members.",            Priority = TaskPriority.Medium, Status = TaskStatusEnum.InProgress, DueDate = today.AddDays(5),  ProjectId = projects[2].Id, AssignedToUserId = users[3].Id },
                new TaskItem { Title = "Document release process", Description = "How we ship to production.",           Priority = TaskPriority.Low,    Status = TaskStatusEnum.ToDo,       DueDate = today.AddDays(12), ProjectId = projects[2].Id, AssignedToUserId = users[0].Id }
            );

            // ----- Demo Teamwork: Ahmed leads it, everyone is a member -----
            var teamwork = new Teamwork
            {
                Name = "Website Team",
                CreatedByUserId = users[0].Id,
                CreatedAt = AppClock.Now
            };
            context.Teamworks.Add(teamwork);
            context.TeamworkMembers.Add(new TeamworkMember { Teamwork = teamwork, UserId = users[0].Id, Role = UserRoles.Leader });
            foreach (var u in users.Skip(1))
                context.TeamworkMembers.Add(new TeamworkMember { Teamwork = teamwork, UserId = u.Id, Role = UserRoles.Member });

            await context.SaveChangesAsync();
        }

        private static async Task RepairPlaceholderPasswordsAsync(AppDbContext context, PasswordHasher<User> hasher)
        {
            var placeholders = await context.Users
                .Where(u => u.PasswordHash == LegacyPlaceholderHash)
                .ToListAsync();

            if (placeholders.Count == 0) return;

            foreach (var user in placeholders)
                user.PasswordHash = hasher.HashPassword(user, DemoPassword);

            await context.SaveChangesAsync();
        }
    }
}