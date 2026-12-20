using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Infrastructure;
using TaskFlow.Models;
using TaskFlow.Services;
using TaskFlow.ViewModels;

namespace TaskFlow.Controllers
{
    [Authorize]
    public class ProjectsController : Controller
    {

        private readonly IProjectService _projects;
        private readonly ITeamMemberService _members;
        private readonly IAttachmentService? _attachments;

        // Kept so the existing tests that call new ProjectsController(projects, members) still compile
        public ProjectsController(IProjectService projects, ITeamMemberService members)
        {
            _projects = projects;
            _members = members;
        }

        [ActivatorUtilitiesConstructor]
        public ProjectsController(IProjectService projects, ITeamMemberService members, IAttachmentService attachments)
        {
            _projects = projects;
            _members = members;
            _attachments = attachments;
        }

        // GET: Projects
        public async Task<IActionResult> Index()
        {
            var projects = await _projects.GetAllAsync();

            // Projects are personal: everyone only sees the ones they created
            var userId = User.GetUserId();
            projects = projects.Where(p => userId.HasValue && p.CreatedByUserId == userId.Value).ToList();

            var cards = projects.Select(ProjectCardViewModel.FromEntity).ToList();
            return View(cards);
        }

        // GET: Projects/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var project = await _projects.GetByIdAsync(id);
            if (project == null) return NotFound();

            // Personal space: only the owner opens a project
            if (project.CreatedByUserId != User.GetUserId()) return Forbid();

            var users = await _members.GetAllUsersAsync();
            var memberUserIds = project.ProjectMembers.Select(m => m.UserId).ToHashSet();

            var model = new ProjectDetailsViewModel
            {
                Entity = project,
                Summary = ProjectCardViewModel.FromEntity(project),
                // Personal space: projects are not shared, so there is nobody to add
                AvailableUsers = new List<SelectListItem>()
            };

            return View(model);
        }

        // GET: Projects/Create
        public async Task<IActionResult> Create()
        {
            var model = new ProjectFormViewModel();
            await PopulateUsersAsync(model);
            return View(model);
        }

        // POST: Projects/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectFormViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateUsersAsync(model);
                return View(model);
            }

            // The creator owns the project (only if that user still exists)
            var creatorId = User.GetUserId();
            if (creatorId.HasValue && await _members.GetUserByIdAsync(creatorId.Value) == null)
                creatorId = null;

            var entity = model.ToEntity();
            entity.CreatedByUserId = creatorId;

            int projectId;
            try
            {
                var created = await _projects.CreateAsync(entity);
                projectId = created.Id;
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateUsersAsync(model);
                return View(model);
            }

            try
            {
                // Creator becomes Admin of the project, the selected users become Members
                if (creatorId.HasValue)
                    await _members.AddMemberAsync(projectId, creatorId.Value, "Admin");


                TempData["SuccessMessage"] = AppText.Get("Flash.ProjectCreated");
            }
            catch (BusinessRuleException ex)
            {
                TempData["ErrorMessage"] = AppText.Format("Flash.ProjectCreatedMembersFailed", ex.Message);
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Projects/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            if (!await CanManageAsync(id)) return Forbid();

            var project = await _projects.GetByIdAsync(id);
            if (project == null) return NotFound();

            var model = ProjectFormViewModel.FromEntity(project);
            await PopulateUsersAsync(model);
            return View(model);
        }

        // POST: Projects/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectFormViewModel model)
        {
            if (!await CanManageAsync(id)) return Forbid();

            if (id != model.Id) return NotFound();

            if (!ModelState.IsValid)
            {
                await PopulateUsersAsync(model);
                return View(model);
            }

            try
            {
                if (!await _projects.UpdateAsync(model.ToEntity()))
                    return NotFound();

            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateUsersAsync(model);
                return View(model);
            }

            TempData["SuccessMessage"] = AppText.Get("Flash.ProjectUpdated");
            return RedirectToAction(nameof(Index));
        }

        // POST: Projects/Delete  (its tasks and memberships are removed by the database cascade)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            if (!await CanManageAsync(id)) return Forbid();

            // Remove the uploaded files of every task in the project before the cascade deletes the rows
            if (_attachments != null) await _attachments.DeleteFilesForProjectAsync(id);

            if (await _projects.DeleteAsync(id))
                TempData["SuccessMessage"] = AppText.Get("Flash.ProjectDeleted");
            else
                TempData["ErrorMessage"] = AppText.Get("Errors.ProjectNotFound");

            return RedirectToAction(nameof(Index));
        }

        // Projects are personal: only the creator may change one
        private async Task<bool> CanManageAsync(int projectId)
        {
            var project = await _projects.GetByIdAsync(projectId);
            // a missing project is left to the caller to report as not found
            return project == null || (User.GetUserId().HasValue && project.CreatedByUserId == User.GetUserId());
        }

        private async Task PopulateUsersAsync(ProjectFormViewModel model)
        {
            // Personal space: no other users are offered
            model.Users = new List<SelectListItem>();
            await Task.CompletedTask;
        }

        // Makes the project's members match the selection (adds missing ones, removes unselected ones)
        private async Task SyncMembersAsync(int projectId, IEnumerable<int> selectedUserIds)
        {
            var desired = selectedUserIds.Distinct().ToHashSet();
            var current = await _members.GetMembersByProjectAsync(projectId);

            foreach (var member in current.Where(m => !desired.Contains(m.UserId)))
                await _members.RemoveMemberAsync(member.Id);

            var existingUserIds = current.Select(m => m.UserId).ToHashSet();
            foreach (var userId in desired.Where(id => !existingUserIds.Contains(id)))
                await _members.AddMemberAsync(projectId, userId, "Member");
        }
    }
}