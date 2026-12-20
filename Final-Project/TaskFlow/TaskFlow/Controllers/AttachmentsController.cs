using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Infrastructure;
using TaskFlow.Models;
using TaskFlow.Services;

namespace TaskFlow.Controllers
{
    // Upload, download and delete for task attachments.
    // The rules live in AttachmentService so they are enforced even if a form is posted by hand.
    [Authorize]
    public class AttachmentsController : Controller
    {
        private readonly IAttachmentService _attachments;
        private readonly ITaskService _tasks;

        public AttachmentsController(IAttachmentService attachments, ITaskService tasks)
        {
            _attachments = attachments;
            _tasks = tasks;
        }

        // POST: /Attachments/Upload
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Upload(int taskId, IFormFile? file)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            if (!await _attachments.CanViewTaskAsync(taskId, userId.Value))
                return Forbid();

            if (file == null)
            {
                TempData["ErrorMessage"] = AppText.Get("Errors.ChooseFile");
                return RedirectToAction(nameof(TasksController.Details), "Tasks", new { id = taskId });
            }

            try
            {
                await _attachments.SaveAsync(taskId, userId.Value, file);
                TempData["SuccessMessage"] = AppText.Get("Flash.FileUploaded");
            }
            catch (BusinessRuleException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }

            return RedirectToAction(nameof(TasksController.Details), "Tasks", new { id = taskId });
        }

        // GET: /Attachments/Download/5
        [HttpGet]
        public async Task<IActionResult> Download(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var attachment = await _attachments.GetByIdAsync(id);
            if (attachment == null) return NotFound();

            if (!await _attachments.CanViewTaskAsync(attachment.TaskItemId, userId.Value))
                return Forbid();

            var path = _attachments.GetPhysicalPath(attachment);
            if (path == null)
            {
                TempData["ErrorMessage"] = AppText.Get("Errors.FileMissingOnServer");
                return RedirectToAction(nameof(TasksController.Details), "Tasks", new { id = attachment.TaskItemId });
            }

            // The download name is the original name; the file on disk has a generated name
            return PhysicalFile(path, attachment.ContentType, attachment.OriginalFileName);
        }

        // POST: /Attachments/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var attachment = await _attachments.GetByIdAsync(id);
            if (attachment == null) return NotFound();

            if (!await _attachments.CanDeleteAsync(attachment, userId.Value))
                return Forbid();

            if (await _attachments.DeleteAsync(id))
                TempData["SuccessMessage"] = AppText.Get("Flash.FileDeleted");
            else
                TempData["ErrorMessage"] = AppText.Get("Errors.FileNotFound");

            return RedirectToAction(nameof(TasksController.Details), "Tasks", new { id = attachment.TaskItemId });
        }
    }
}
