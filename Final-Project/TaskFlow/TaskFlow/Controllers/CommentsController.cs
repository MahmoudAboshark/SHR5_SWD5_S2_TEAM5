using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Infrastructure;
using TaskFlow.Services;

namespace TaskFlow.Controllers
{
    // Add and delete comments on a task. Rules live in CommentService.
    [Authorize]
    public class CommentsController : Controller
    {
        private readonly ICommentService _comments;
        public CommentsController(ICommentService comments) => _comments = comments;

        // POST: /Comments/Add
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int taskId, string? body)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            try
            {
                await _comments.AddAsync(taskId, userId.Value, body ?? string.Empty);
                TempData["SuccessMessage"] = AppText.Get("Flash.CommentAdded");
            }
            catch (BusinessRuleException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            return RedirectToAction("Details", "Tasks", new { id = taskId });
        }

        // POST: /Comments/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var taskId = await _comments.DeleteAsync(id, userId.Value);
            if (taskId == null) return Forbid();

            TempData["SuccessMessage"] = AppText.Get("Flash.CommentDeleted");
            return RedirectToAction("Details", "Tasks", new { id = taskId.Value });
        }
    }
}
