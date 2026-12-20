using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.Services;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    // Point 6: the upload rules (size, extension, MIME) and who may delete a file.
    public class AttachmentTests : IDisposable
    {
        private sealed class FakeEnvironment : IWebHostEnvironment
        {
            public string WebRootPath { get; set; } =
                Path.Combine(Path.GetTempPath(), "taskflow-tests-" + Guid.NewGuid().ToString("N"));
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "TaskFlow.Tests";
            public string ContentRootPath { get; set; } = Path.GetTempPath();
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string EnvironmentName { get; set; } = "Development";
        }

        private readonly FakeEnvironment _env = new();

        public void Dispose()
        {
            if (Directory.Exists(_env.WebRootPath)) Directory.Delete(_env.WebRootPath, recursive: true);
        }

        private AttachmentService CreateService(AppDbContext ctx) =>
            new(ctx, _env, NullLogger<AttachmentService>.Instance);

        private static IFormFile Upload(string fileName, string contentType, int sizeBytes)
        {
            var bytes = new byte[sizeBytes];
            return new FormFile(new MemoryStream(bytes), 0, sizeBytes, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }

        private static async Task<(AppDbContext Ctx, User Leader, User Member, TaskItem Task)> SetupAsync()
        {
            var ctx = CreateContext();

            var leader = new User { FullName = "Leader", Email = "leader@gmail.com", PasswordHash = "x", Role = UserRoles.Leader, IsActive = true };
            var member = new User { FullName = "Member", Email = "member@gmail.com", PasswordHash = "x", Role = UserRoles.Member, IsActive = true };
            ctx.Users.AddRange(leader, member);
            await ctx.SaveChangesAsync();

            var project = await AddProjectAsync(ctx);
            project.CreatedByUserId = leader.Id;
            await ctx.SaveChangesAsync();

            var task = await AddTaskAsync(ctx, project.Id, assignedTo: member.Id);
            return (ctx, leader, member, task);
        }

        [Fact]
        public async Task Save_RejectsADisallowedExtension()
        {
            var (ctx, leader, _, task) = await SetupAsync();
            var service = CreateService(ctx);

            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.SaveAsync(task.Id, leader.Id, Upload("virus.exe", "application/octet-stream", 100)));
        }

        [Fact]
        public async Task Save_RejectsAFileWhoseMimeTypeDoesNotMatchTheExtension()
        {
            var (ctx, leader, _, task) = await SetupAsync();
            var service = CreateService(ctx);

            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.SaveAsync(task.Id, leader.Id, Upload("report.pdf", "text/html", 100)));
        }

        [Fact]
        public async Task Save_RejectsAFileLargerThan10Mb()
        {
            var (ctx, leader, _, task) = await SetupAsync();
            var service = CreateService(ctx);

            var big = Upload("scan.pdf", "application/pdf", (int)AttachmentService.MaxSizeBytes + 1);

            await Assert.ThrowsAsync<BusinessRuleException>(() => service.SaveAsync(task.Id, leader.Id, big));
        }

        [Fact]
        public async Task Save_StoresTheFileUnderAGeneratedName_AndKeepsTheOriginalName()
        {
            var (ctx, leader, _, task) = await SetupAsync();
            var service = CreateService(ctx);

            var saved = await service.SaveAsync(task.Id, leader.Id, Upload("my report.pdf", "application/pdf", 512));

            Assert.Equal("my report.pdf", saved.OriginalFileName);
            Assert.NotEqual("my report.pdf", saved.StoredFileName);
            Assert.EndsWith(".pdf", saved.StoredFileName);
            Assert.Equal("application/pdf", saved.ContentType);
            Assert.Equal(512, saved.SizeBytes);
            Assert.Single(await service.GetForTaskAsync(task.Id));
            Assert.NotNull(service.GetPhysicalPath(saved));
        }

        [Fact]
        public async Task Delete_IsAllowedForTheUploader_OrTheLeader_ButNotForAnotherMember()
        {
            var (ctx, leader, member, task) = await SetupAsync();
            var other = await AddUserAsync(ctx, "Other Member", "other@gmail.com");
            var service = CreateService(ctx);

            var saved = await service.SaveAsync(task.Id, member.Id, Upload("notes.pdf", "application/pdf", 128));

            Assert.True(await service.CanDeleteAsync(saved, member.Id));
            Assert.True(await service.CanDeleteAsync(saved, leader.Id));
            Assert.False(await service.CanDeleteAsync(saved, other.Id));
        }

        [Fact]
        public async Task View_IsAllowedForTheAssignedMember_AndForTheProjectOwnerOnly()
        {
            var (ctx, leader, member, task) = await SetupAsync();
            var other = await AddUserAsync(ctx, "Other Member", "other@gmail.com");
            var service = CreateService(ctx);

            Assert.True(await service.CanViewTaskAsync(task.Id, member.Id));
            Assert.True(await service.CanViewTaskAsync(task.Id, leader.Id));
            Assert.False(await service.CanViewTaskAsync(task.Id, other.Id));
        }
    }
}
