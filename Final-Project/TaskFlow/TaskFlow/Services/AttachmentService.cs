using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Infrastructure;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    // Stores task attachments on disk under wwwroot/uploads and keeps the metadata in the database.
    // Every rule (size, type, who may upload or delete) is checked here, never only in the view.
    public class AttachmentService : IAttachmentService
    {
        public const long MaxSizeBytes = 10L * 1024 * 1024; // 10 MB
        public const string UploadFolderName = "uploads";

        // Extension -> the MIME types we accept for it
        private static readonly Dictionary<string, string[]> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = new[] { "image/png" },
            [".jpg"] = new[] { "image/jpeg", "image/jpg", "image/pjpeg" },
            [".jpeg"] = new[] { "image/jpeg", "image/jpg", "image/pjpeg" },
            [".gif"] = new[] { "image/gif" },
            [".webp"] = new[] { "image/webp" },
            [".pdf"] = new[] { "application/pdf" },
            [".doc"] = new[] { "application/msword" },
            [".docx"] = new[] { "application/vnd.openxmlformats-officedocument.wordprocessingml.document" },
            [".xls"] = new[] { "application/vnd.ms-excel" },
            [".xlsx"] = new[] { "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
            [".ppt"] = new[] { "application/vnd.ms-powerpoint" },
            [".pptx"] = new[] { "application/vnd.openxmlformats-officedocument.presentationml.presentation" }
        };

        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<AttachmentService> _logger;

        public AttachmentService(AppDbContext context, IWebHostEnvironment env, ILogger<AttachmentService> logger)
        {
            _context = context;
            _env = env;
            _logger = logger;
        }

        public async Task<List<TaskAttachment>> GetForTaskAsync(int taskId) =>
            await _context.TaskAttachments
                .Include(a => a.UploadedByUser)
                .AsNoTracking()
                .Where(a => a.TaskItemId == taskId)
                .OrderBy(a => a.UploadedAt)
                .ToListAsync();

        public Task<TaskAttachment?> GetByIdAsync(int id) =>
            _context.TaskAttachments
                .Include(a => a.UploadedByUser)
                .FirstOrDefaultAsync(a => a.Id == id);

        public async Task<TaskAttachment> SaveAsync(int taskId, int userId, IFormFile file)
        {
            if (file == null || file.Length <= 0)
                throw new BusinessRuleException(AppText.Get("Errors.ChooseFile"));

            if (file.Length > MaxSizeBytes)
                throw new BusinessRuleException(AppText.Get("Errors.FileTooLarge"));

            var originalName = Path.GetFileName((file.FileName ?? string.Empty).Replace('\\', '/')).Trim();
            if (string.IsNullOrWhiteSpace(originalName))
                throw new BusinessRuleException(AppText.Get("Errors.FileNameMissing"));

            var extension = Path.GetExtension(originalName);
            if (string.IsNullOrEmpty(extension) || !AllowedTypes.TryGetValue(extension, out var allowedMime))
                throw new BusinessRuleException(AppText.Get("Errors.FileTypeNotAllowed"));

            var contentType = (file.ContentType ?? string.Empty).Trim();
            if (contentType.Length > 0 && !allowedMime.Contains(contentType, StringComparer.OrdinalIgnoreCase))
                throw new BusinessRuleException(AppText.Get("Errors.FileTypeMismatch"));

            var folder = EnsureUploadFolder();
            var storedName = Guid.NewGuid().ToString("N") + extension.ToLowerInvariant();
            var fullPath = Path.Combine(folder, storedName);

            await using (var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await file.CopyToAsync(stream);
            }

            var attachment = new TaskAttachment
            {
                TaskItemId = taskId,
                OriginalFileName = originalName.Length > 260 ? originalName.Substring(0, 260) : originalName,
                StoredFileName = storedName,
                ContentType = contentType.Length > 0 ? contentType : allowedMime[0],
                SizeBytes = file.Length,
                UploadedByUserId = userId,
                UploadedAt = AppClock.Now
            };

            _context.TaskAttachments.Add(attachment);
            await _context.SaveChangesAsync();
            return attachment;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var attachment = await _context.TaskAttachments.FirstOrDefaultAsync(a => a.Id == id);
            if (attachment == null) return false;

            _context.TaskAttachments.Remove(attachment);
            await _context.SaveChangesAsync();
            DeleteFileQuietly(attachment.StoredFileName);
            return true;
        }

        // Full path on disk, or null when the stored name is not a plain file name (defence against a bad row)
        public string? GetPhysicalPath(TaskAttachment attachment)
        {
            var name = attachment.StoredFileName;
            if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(name) != name) return null;

            var folder = Path.Combine(WebRootPath, UploadFolderName);
            var full = Path.Combine(folder, name);
            return System.IO.File.Exists(full) ? full : null;
        }

        public async Task DeleteFilesForTaskAsync(int taskId)
        {
            var names = await _context.TaskAttachments
                .Where(a => a.TaskItemId == taskId)
                .Select(a => a.StoredFileName)
                .ToListAsync();

            foreach (var name in names) DeleteFileQuietly(name);
        }

        public async Task DeleteFilesForProjectAsync(int projectId)
        {
            var names = await _context.TaskAttachments
                .Where(a => a.TaskItem.ProjectId == projectId)
                .Select(a => a.StoredFileName)
                .ToListAsync();

            foreach (var name in names) DeleteFileQuietly(name);
        }

        // The owner of the task's project, or the person the task is assigned to
        public async Task<bool> CanViewTaskAsync(int taskId, int userId)
        {
            var task = await _context.Tasks
                .Include(t => t.Project)
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == taskId);

            if (task == null) return false;
            return task.AssignedToUserId == userId || task.Project.CreatedByUserId == userId;
        }

        // The uploader, or the owner of the task's project
        public async Task<bool> CanDeleteAsync(TaskAttachment attachment, int userId)
        {
            if (attachment.UploadedByUserId == userId) return true;

            return await _context.Tasks
                .AsNoTracking()
                .AnyAsync(t => t.Id == attachment.TaskItemId && t.Project.CreatedByUserId == userId);
        }

        private string WebRootPath =>
            string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? Path.Combine(_env.ContentRootPath, "wwwroot")
                : _env.WebRootPath;

        private string EnsureUploadFolder()
        {
            var folder = Path.Combine(WebRootPath, UploadFolderName);
            Directory.CreateDirectory(folder);
            return folder;
        }

        private void DeleteFileQuietly(string? storedName)
        {
            if (string.IsNullOrWhiteSpace(storedName) || Path.GetFileName(storedName) != storedName) return;

            try
            {
                var full = Path.Combine(WebRootPath, UploadFolderName, storedName);
                if (System.IO.File.Exists(full)) System.IO.File.Delete(full);
            }
            catch (Exception ex)
            {
                // The row is already gone; a leftover file is not worth failing the request
                _logger.LogWarning(ex, "Could not delete upload {File}", storedName);
            }
        }
    }
}
