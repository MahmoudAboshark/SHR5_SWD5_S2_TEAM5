using Microsoft.EntityFrameworkCore;
using System.Reflection.Emit;
using TaskFlow.Models;

namespace TaskFlow.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Project> Projects { get; set; }
        public DbSet<ProjectMember> ProjectMembers { get; set; }
        public DbSet<TaskItem> Tasks { get; set; }
        public DbSet<VerificationCode> VerificationCodes { get; set; }
        public DbSet<Invite> Invites { get; set; }
        public DbSet<Teamwork> Teamworks { get; set; }
        public DbSet<TeamworkMember> TeamworkMembers { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<TaskAttachment> TaskAttachments { get; set; }
        public DbSet<TaskComment> TaskComments { get; set; }
        public DbSet<AttendanceSession> AttendanceSessions { get; set; }
        public DbSet<AttendanceRecord> AttendanceRecords { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Project -> CreatedByUser (Restrict cascade to avoid multiple cascade paths)
            modelBuilder.Entity<Project>()
                .HasOne(p => p.CreatedByUser)
                .WithMany(u => u.CreatedProjects)
                .HasForeignKey(p => p.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ProjectMember -> Project
            modelBuilder.Entity<ProjectMember>()
                .HasOne(pm => pm.Project)
                .WithMany(p => p.ProjectMembers)
                .HasForeignKey(pm => pm.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            // ProjectMember -> User
            modelBuilder.Entity<ProjectMember>()
                .HasOne(pm => pm.User)
                .WithMany(u => u.ProjectMembers)
                .HasForeignKey(pm => pm.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // TaskItem -> Project
            modelBuilder.Entity<TaskItem>()
                .HasOne(t => t.Project)
                .WithMany(p => p.Tasks)
                .HasForeignKey(t => t.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            // TaskItem -> AssignedToUser
            modelBuilder.Entity<TaskItem>()
                .HasOne(t => t.AssignedToUser)
                .WithMany(u => u.AssignedTasks)
                .HasForeignKey(t => t.AssignedToUserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<VerificationCode>()
                .HasOne(v => v.User)
                .WithMany()
                .HasForeignKey(v => v.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<VerificationCode>()
                .HasIndex(v => new { v.UserId, v.Purpose });

            modelBuilder.Entity<Invite>()
                .HasOne(i => i.Leader)
                .WithMany()
                .HasForeignKey(i => i.LeaderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Invite>()
                .HasIndex(i => i.TokenHash)
                .IsUnique();

            modelBuilder.Entity<Invite>()
                .HasOne(i => i.Teamwork)
                .WithMany()
                .HasForeignKey(i => i.TeamworkId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Teamwork>()
                .HasOne(t => t.CreatedBy)
                .WithMany()
                .HasForeignKey(t => t.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TeamworkMember>()
                .HasOne(m => m.Teamwork)
                .WithMany(t => t.Members)
                .HasForeignKey(m => m.TeamworkId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TeamworkMember>()
                .HasOne(m => m.User)
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TeamworkMember>()
                .HasIndex(m => new { m.TeamworkId, m.UserId })
                .IsUnique();

            modelBuilder.Entity<Notification>()
                .HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.IsRead });

            modelBuilder.Entity<AttendanceSession>()
                .HasOne(s => s.Teamwork)
                .WithMany()
                .HasForeignKey(s => s.TeamworkId)
                .OnDelete(DeleteBehavior.Restrict);

            // TaskAttachment -> TaskItem (deleting a task deletes its attachment rows)
            modelBuilder.Entity<TaskAttachment>()
                .HasOne(a => a.TaskItem)
                .WithMany(t => t.Attachments)
                .HasForeignKey(a => a.TaskItemId)
                .OnDelete(DeleteBehavior.Cascade);

            // TaskAttachment -> UploadedByUser (Restrict: a user with files cannot be deleted)
            modelBuilder.Entity<TaskAttachment>()
                .HasOne(a => a.UploadedByUser)
                .WithMany()
                .HasForeignKey(a => a.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TaskAttachment>()
                .HasIndex(a => a.TaskItemId);

            // TaskComment -> TaskItem (deleting a task deletes its comments)
            modelBuilder.Entity<TaskComment>()
                .HasOne(c => c.TaskItem)
                .WithMany(t => t.Comments)
                .HasForeignKey(c => c.TaskItemId)
                .OnDelete(DeleteBehavior.Cascade);

            // TaskComment -> User (Restrict: a user who commented cannot be deleted)
            modelBuilder.Entity<TaskComment>()
                .HasOne(c => c.User)
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TaskComment>()
                .HasIndex(c => c.TaskItemId);

            // AttendanceSession -> Leader
            modelBuilder.Entity<AttendanceSession>()
                .HasOne(s => s.Leader)
                .WithMany()
                .HasForeignKey(s => s.LeaderId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AttendanceSession>()
                .HasIndex(s => s.Token)
                .IsUnique();

            // AttendanceRecord -> Session (cascade) and -> User (restrict)
            modelBuilder.Entity<AttendanceRecord>()
                .HasOne(r => r.AttendanceSession)
                .WithMany(s => s.Records)
                .HasForeignKey(r => r.AttendanceSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<AttendanceRecord>()
                .HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // One row per member per session, even if the QR is scanned twice
            modelBuilder.Entity<AttendanceRecord>()
                .HasIndex(r => new { r.AttendanceSessionId, r.UserId })
                .IsUnique();
        }
    }
}