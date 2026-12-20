using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TaskFlow.Infrastructure;
using TaskFlow.Models;
using TaskFlow.Services;
using TaskFlow.ViewModels;

namespace TaskFlow.Controllers
{
    [Authorize]
    public class TasksController : Controller
    {
        private readonly ITaskService _tasks;
        private readonly IProjectService _projects;
        private readonly ITeamMemberService _members;
        private readonly IAttachmentService? _attachments;
        private readonly ITeamworkService? _teamworks;
        private readonly ICommentService? _comments;

        // Kept so the existing tests that call new TasksController(tasks, projects, members) still compile
        public TasksController(ITaskService tasks, IProjectService projects, ITeamMemberService members)
        {
            _tasks = tasks;
            _projects = projects;
            _members = members;
        }

        public TasksController(ITaskService tasks, IProjectService projects, ITeamMemberService members,
            IAttachmentService attachments)
            : this(tasks, projects, members, attachments, null) { }

        [ActivatorUtilitiesConstructor]
        public TasksController(ITaskService tasks, IProjectService projects, ITeamMemberService members,
            IAttachmentService? attachments, ITeamworkService? teamworks, ICommentService? comments = null)
        {
            _comments = comments;
            _tasks = tasks;
            _projects = projects;
            _members = members;
            _attachments = attachments;
            _teamworks = teamworks;
        }

        // GET: Tasks/Details/5  (the task page: details plus its attachments)
        public async Task<IActionResult> Details(int id)
        {
            var task = await _tasks.GetByIdAsync(id);
            if (task == null) return NotFound();

            var userId = User.GetUserId();

            // Personal space: the owner of the project (or the person the task is assigned to)
            var isOwner = await CanManageAsync(task.ProjectId);
            if (!isOwner && (!userId.HasValue || task.AssignedToUserId != userId.Value)) return Forbid();
            var isLeader = isOwner;

            var attachments = _attachments == null
                ? new List<TaskAttachment>()
                : await _attachments.GetForTaskAsync(id);

            var model = new TaskDetailsViewModel
            {
                Task = task,
                Attachments = attachments,
                Comments = _comments == null ? new List<TaskComment>() : await _comments.GetForTaskAsync(id),
                CurrentUserId = userId,
                IsLeader = isLeader,
                CanUpload = userId.HasValue
            };

            return View(model);
        }

        // GET: Tasks?status=InProgress&priority=High&projectId=2&assignedToUserId=3&search=login
        public async Task<IActionResult> Index([FromQuery] TaskFilterViewModel filter)
        {
            var me = User.GetUserId();
            var tasks = await _tasks.FilterAsync(filter.Status, filter.Priority, filter.ProjectId, filter.AssignedToUserId);
            // Personal space: only tasks of my own projects, or tasks assigned to me
            tasks = tasks.Where(t => me.HasValue &&
                (t.Project.CreatedByUserId == me.Value || t.AssignedToUserId == me.Value)).ToList();

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var term = filter.Search.Trim();
                tasks = tasks.Where(t =>
                        t.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        t.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        t.Project.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        (t.AssignedToUser != null && t.AssignedToUser.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
            }

            filter.Tasks = tasks;
            filter.Projects = await GetProjectItemsAsync();
            filter.Users = await GetUserItemsAsync();
            return View(filter);
        }

        // GET: Tasks/Board  (Kanban, optionally for a single project: /Tasks/Board?projectId=2)
        public async Task<IActionResult> Board(int? projectId)
        {
            var me = User.GetUserId();
            var tasks = (await _tasks.FilterAsync(projectId: projectId))
                .Where(t => me.HasValue &&
                    (t.Project.CreatedByUserId == me.Value || t.AssignedToUserId == me.Value))
                .ToList();

            var model = new BoardViewModel
            {
                ProjectId = projectId,
                CurrentUserId = User.GetUserId(),
                Projects = await GetProjectItemsAsync(),
                Columns = new List<BoardColumn>()
            };

            foreach (var status in new[] { TaskStatusEnum.ToDo, TaskStatusEnum.InProgress, TaskStatusEnum.Completed })
            {
                model.Columns.Add(new BoardColumn
                {
                    Status = status,
                    Title = UiHelpers.StatusLabel(status),
                    Tasks = tasks.Where(t => t.Status == status).ToList()
                });
            }

            return View(model);
        }

        // POST: Tasks/UpdateStatus  -- called by the Kanban drag and drop (the only AJAX call in the app)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, TaskStatusEnum status)
        {
            if (!ModelState.IsValid || !Enum.IsDefined(status))
                return BadRequest(new { success = false, message = AppText.Get("Errors.UnknownTaskStatus") });

            // Only the owner of the project, or the person the task is assigned to, can move it
            var own = await _tasks.GetByIdAsync(id);
            if (own != null && !await CanManageAsync(own.ProjectId) && own.AssignedToUserId != User.GetUserId())
                return StatusCode(403, new { success = false, message = AppText.Get("Errors.TaskNotAssignedToYou") });

            try
            {
                var found = await _tasks.ChangeStatusAsync(id, status);
                if (!found)
                    return NotFound(new { success = false, message = AppText.Get("Errors.TaskMissing") });

                return Ok(new { success = true, status = status.ToString() });
            }
            catch (BusinessRuleException ex)
            {
                // e.g. trying to skip a column or move a task backwards
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        // GET: Tasks/Create?projectId=2
        public async Task<IActionResult> Create(int? projectId)
        {
            if (projectId.HasValue && !await CanManageAsync(projectId)) return Forbid();

            var model = new TaskFormViewModel { ProjectId = projectId };
            await PopulateListsAsync(model);
            return View(model);
        }

        // POST: Tasks/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(TaskFormViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateListsAsync(model);
                return View(model);
            }

            if (!await CanManageAsync(model.ProjectId)) return Forbid();

            if (model.AssignedToUserId.HasValue && !(await GetAssignableIdsAsync()).Contains(model.AssignedToUserId.Value))
            {
                ModelState.AddModelError(nameof(model.AssignedToUserId), AppText.Get("Errors.CannotAssignThere"));
                await PopulateListsAsync(model);
                return View(model);
            }

            try
            {
                await _tasks.CreateAsync(model.ToEntity());
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateListsAsync(model);
                return View(model);
            }

            TempData["SuccessMessage"] = AppText.Get("Flash.TaskCreated");
            return RedirectToAction(nameof(Index));
        }

        // GET: Tasks/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var task = await _tasks.GetByIdAsync(id);
            if (task == null) return NotFound();
            if (!await CanManageAsync(task.ProjectId)) return Forbid();

            var model = TaskFormViewModel.FromEntity(task);
            await PopulateListsAsync(model);
            return View(model);
        }

        // POST: Tasks/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, TaskFormViewModel model)
        {
            if (id != model.Id) return NotFound();

            var existing = await _tasks.GetByIdAsync(id);
            if (existing == null) return NotFound();
            if (!await CanManageAsync(existing.ProjectId) || !await CanManageAsync(model.ProjectId))
                return Forbid();

            if (!ModelState.IsValid)
            {
                await PopulateListsAsync(model);
                return View(model);
            }

            if (model.AssignedToUserId.HasValue && model.AssignedToUserId != existing.AssignedToUserId
                && !(await GetAssignableIdsAsync()).Contains(model.AssignedToUserId.Value))
            {
                ModelState.AddModelError(nameof(model.AssignedToUserId), AppText.Get("Errors.CannotAssignThere"));
                await PopulateListsAsync(model);
                return View(model);
            }

            try
            {
                if (!await _tasks.UpdateAsync(model.ToEntity()))
                    return NotFound();
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateListsAsync(model);
                return View(model);
            }

            TempData["SuccessMessage"] = AppText.Get("Flash.TaskUpdated");
            return RedirectToAction(nameof(Index));
        }

        // POST: Tasks/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var target = await _tasks.GetByIdAsync(id);
            if (target != null && !await CanManageAsync(target.ProjectId)) return Forbid();

            // Remove the uploaded files before the cascade deletes their rows
            if (_attachments != null) await _attachments.DeleteFilesForTaskAsync(id);

            if (await _tasks.DeleteAsync(id))
                TempData["SuccessMessage"] = AppText.Get("Flash.TaskDeleted");
            else
                TempData["ErrorMessage"] = AppText.Get("Errors.TaskNotFound");

            return RedirectToAction(nameof(Index));
        }

        // Personal space: only the creator of a project may change its tasks
        private async Task<bool> CanManageAsync(int? projectId)
        {
            if (!projectId.HasValue) return false;
            var project = await _projects.GetByIdAsync(projectId.Value);
            return project == null || (User.GetUserId().HasValue && project.CreatedByUserId == User.GetUserId());
        }

        private async Task<List<SelectListItem>> GetProjectItemsAsync()
        {
            var me = User.GetUserId();
            var projects = (await _projects.GetAllAsync()).Where(p => me.HasValue && p.CreatedByUserId == me.Value);
            return projects
                .OrderBy(p => p.Title)
                .Select(p => new SelectListItem(p.Title, p.Id.ToString()))
                .ToList();
        }

        // You can assign a task to yourself or to anyone in a team you lead
        private async Task<HashSet<int>> GetAssignableIdsAsync()
        {
            var me = User.GetUserId();
            var ids = new HashSet<int>();
            if (!me.HasValue) return ids;
            ids.Add(me.Value);
            if (_teamworks != null)
                foreach (var id in await _teamworks.GetLedTeamMemberIdsAsync(me.Value)) ids.Add(id);
            return ids;
        }

        private async Task<List<SelectListItem>> GetUserItemsAsync()
        {
            var allowed = await GetAssignableIdsAsync();
            var users = (await _members.GetAllUsersAsync()).Where(u => allowed.Contains(u.Id));
            return users
                .Select(u => new SelectListItem(u.FullName, u.Id.ToString()))
                .ToList();
        }

        private async Task PopulateListsAsync(TaskFormViewModel model)
        {
            model.Projects = await GetProjectItemsAsync();
            model.Users = await GetUserItemsAsync();
        }
    }
}