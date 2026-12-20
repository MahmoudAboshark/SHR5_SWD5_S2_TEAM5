using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Infrastructure;
using TaskFlow.Services;
using TaskFlow.ViewModels;

namespace TaskFlow.Controllers
{
    // Teamworks: a user creates a Teamwork and leads it, members join by email invite,
    // and attendance sessions happen inside it. There is no app-wide admin: leadership
    // is per Teamwork.
    [Authorize]
    public class TeamworkController : Controller
    {
        private readonly ITeamworkService _teamworks;
        private readonly IInviteService _invites;
        private readonly ITeamMemberService _members;
        private readonly IAttendanceService _attendance;

        public TeamworkController(ITeamworkService teamworks, IInviteService invites,
            ITeamMemberService members, IAttendanceService attendance)
        {
            _teamworks = teamworks;
            _invites = invites;
            _members = members;
            _attendance = attendance;
        }

        // GET: /Teamwork
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var memberships = await _teamworks.GetMembershipsForUserAsync(userId.Value);
            return View(new TeamworkIndexViewModel
            {
                Memberships = memberships.Select(m => new TeamworkListItemViewModel
                {
                    Teamwork = m.Teamwork,
                    Role = m.Role
                }).ToList()
            });
        }

        // GET: /Teamwork/Create
        [HttpGet]
        public IActionResult Create() => View(new TeamworkCreateViewModel());

        // POST: /Teamwork/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(TeamworkCreateViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var teamwork = await _teamworks.CreateAsync(userId.Value, model.Name);
            TempData["SuccessMessage"] = AppText.Format("Flash.TeamworkCreated", teamwork.Name);
            return RedirectToAction(nameof(Details), new { id = teamwork.Id });
        }

        // GET: /Teamwork/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var teamwork = await _teamworks.GetAsync(id);
            if (teamwork == null) return NotFound();
            if (!await _teamworks.IsMemberAsync(id, userId.Value)) return Forbid();

            var members = await _teamworks.GetMembersAsync(id);
            var sessions = await _attendance.GetSessionsForTeamworkAsync(id);

            return View(new TeamworkDetailsViewModel
            {
                Teamwork = teamwork,
                IsLeader = await _teamworks.IsLeaderAsync(id, userId.Value),
                Members = members,
                Sessions = sessions.Select(s => new AttendanceSessionListItemViewModel
                {
                    Session = s,
                    AttendeeCount = s.Records.Count,
                    TeamSize = members.Count
                }).ToList()
            });
        }

        // POST: /Teamwork/Invite  (Leaders of the Teamwork only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Invite(int id, string email)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var teamwork = await _teamworks.GetAsync(id);
            if (teamwork == null) return NotFound();
            if (!await _teamworks.IsLeaderAsync(id, userId.Value))
            {
                TempData["ErrorMessage"] = AppText.Get("Errors.NotTeamworkLeader");
                return RedirectToAction(nameof(Details), new { id });
            }

            var leader = await _members.GetUserByIdAsync(userId.Value);
            if (leader == null) return Forbid();

            try
            {
                await _invites.CreateAsync(leader, teamwork, email,
                    token => UrlHelpers.Absolute(this, "Accept", "Invites", new { token }));
            }
            catch (BusinessRuleException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = AppText.Get("Errors.InviteEmailFailed");
                return RedirectToAction(nameof(Details), new { id });
            }

            TempData["SuccessMessage"] = AppText.Format("Flash.InviteSent", email.Trim());
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
