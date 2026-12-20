using TaskFlow.Models;

namespace TaskFlow.ViewModels
{
    // The task page: the task itself plus its attachments and what the signed-in user may do there.
    public class TaskDetailsViewModel
    {
        public TaskItem Task { get; set; } = null!;
        public List<TaskAttachment> Attachments { get; set; } = new();

        public List<TaskComment> Comments { get; set; } = new();

        // The author, or the owner of the project
        public bool CanDeleteComment(TaskComment comment) =>
            IsLeader || (CurrentUserId.HasValue && comment.UserId == CurrentUserId.Value);

        public int? CurrentUserId { get; set; }
        public bool IsLeader { get; set; }
        public bool CanUpload { get; set; }

        // The uploader or a Leader (a Leader only reaches this page for their own projects)
        public bool CanDelete(TaskAttachment attachment) =>
            IsLeader || (CurrentUserId.HasValue && attachment.UploadedByUserId == CurrentUserId.Value);
    }
}
