using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Infrastructure;
using TaskFlow.Models;
using TaskFlow.Services;
using TaskFlow.ViewModels;

namespace TaskFlow.Controllers
{
    // Attendance by QR code, scoped to a Teamwork.
    //   Leaders of the Teamwork: Create, Session, Close, Export
    //   Members: History (their own records only), CheckIn (the page the QR points at)
    [Authorize]
    public class AttendanceController : Controller
    {
        private readonly IAttendanceService _attendance;
        private readonly ITeamworkService _teamworks;

        public AttendanceController(IAttendanceService attendance, ITeamworkService teamworks)
        {
            _attendance = attendance;
            _teamworks = teamworks;
        }

        // GET: /Attendance/History  (only the signed-in member's own records)
        [HttpGet]
        public async Task<IActionResult> History()
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var records = await _attendance.GetHistoryForUserAsync(userId.Value);
            return View(new AttendanceHistoryViewModel { Records = records });
        }

        // GET: /Attendance/Today  (open sessions of my teams, and my tasks for today)
        [HttpGet]
        public async Task<IActionResult> Today()
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            return View(new AttendanceTodayViewModel
            {
                Sessions = await _attendance.GetOpenSessionsForUserAsync(userId.Value),
                Tasks = await _attendance.GetTasksForDayAsync(userId.Value, AppClock.Now)
            });
        }

        // GET: /Attendance/Create?teamworkId=5
        [HttpGet]
        public async Task<IActionResult> Create(int teamworkId)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var teamwork = await _teamworks.GetAsync(teamworkId);
            if (teamwork == null) return NotFound();
            if (!await _teamworks.IsLeaderAsync(teamworkId, userId.Value)) return Forbid();

            return View(new AttendanceCreateViewModel { TeamworkId = teamworkId, TeamworkName = teamwork.Name });
        }

        // POST: /Attendance/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AttendanceCreateViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            AttendanceSession session;
            try
            {
                session = await _attendance.CreateAsync(model.TeamworkId, userId.Value,
                    model.Title, model.StartsAt, model.DurationMinutes, model.Days);
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(model);
            }

            TempData["SuccessMessage"] = AppText.Get("Flash.AttendanceOpened");
            return RedirectToAction(nameof(Session), new { id = session.Id });
        }

        // GET: /Attendance/Session/5  (Leaders of the session's Teamwork only)
        [HttpGet]
        public async Task<IActionResult> Session(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var session = await _attendance.GetSessionForLeaderAsync(id, userId.Value);
            if (session == null) return NotFound();

            var records = await _attendance.GetRecordsAsync(id);
            var team = session.TeamworkId.HasValue
                ? await _attendance.GetTeamworkMembersAsync(session.TeamworkId.Value)
                : new System.Collections.Generic.List<TeamworkMember>();
            var attendedIds = records.Select(r => r.UserId).ToHashSet();

            var model = new AttendanceSessionViewModel
            {
                Session = session,
                // Absolute URL so a phone camera can open it directly
                CheckInUrl = UrlHelpers.Absolute(this, nameof(CheckIn), "Attendance", new { token = session.Token }),
                TeamSize = team.Count,
                Attended = records.Select(r => new AttendancePersonViewModel
                {
                    FullName = r.User?.FullName ?? string.Empty,
                    Email = r.User?.Email ?? string.Empty,
                    AvatarPath = r.User?.AvatarPath,
                    RecordedAt = r.RecordedAt
                }).ToList(),
                Missing = team.Where(m => !attendedIds.Contains(m.UserId)).Select(m => new AttendancePersonViewModel
                {
                    FullName = m.User.FullName,
                    Email = m.User.Email,
                    AvatarPath = m.User.AvatarPath
                }).ToList()
            };

            return View(model);
        }

        // GET: /Attendance/CheckIn?token=...  (what the QR code points at)
        [HttpGet]
        public async Task<IActionResult> CheckIn(string? token)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var outcome = await _attendance.CheckInAsync(token, userId.Value);

            // Once registered, show the member what they have to do today
            var registered = outcome.Status == CheckInStatus.Recorded || outcome.Status == CheckInStatus.AlreadyRecorded;

            return View(new CheckInViewModel
            {
                Status = outcome.Status,
                SessionTitle = outcome.SessionTitle,
                RecordedAt = outcome.RecordedAt,
                Tasks = registered ? await _attendance.GetTasksForDayAsync(userId.Value, AppClock.Now) : new List<TaskItem>()
            });
        }

        // POST: /Attendance/Close
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Close(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            if (await _attendance.CloseAsync(id, userId.Value))
                TempData["SuccessMessage"] = AppText.Get("Flash.SessionClosed");
            else
                TempData["ErrorMessage"] = AppText.Get("Errors.SessionNotFound");

            return RedirectToAction(nameof(Session), new { id });
        }

        // GET: /Attendance/Export/5  (CSV of who attended and who did not)
        [HttpGet]
        public async Task<IActionResult> Export(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var session = await _attendance.GetSessionForLeaderAsync(id, userId.Value);
            if (session == null) return NotFound();

            var csv = await _attendance.BuildCsvAsync(id);

            // The BOM keeps Arabic names readable in Excel
            var bytes = WithBom(csv);
            var fileName = "attendance-" + session.Id + "-" + session.StartsAt.ToString("yyyyMMdd-HHmm") + ".csv";

            return File(bytes, "text/csv", fileName);
        }

        // GET: /Attendance/ExportSeries/5  (CSV with every day of the daily series, one row per member and day)
        [HttpGet]
        public async Task<IActionResult> ExportSeries(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue) return Forbid();

            var session = await _attendance.GetSessionForLeaderAsync(id, userId.Value);
            if (session == null) return NotFound();

            var csv = await _attendance.BuildSeriesCsvAsync(id);
            var bytes = WithBom(csv);
            return File(bytes, "text/csv", "attendance-all-days-" + session.Id + ".csv");
        }

        // GetBytes never writes the BOM by itself, so the preamble is added in front on purpose
        private static byte[] WithBom(string csv)
        {
            var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            return encoding.GetPreamble().Concat(encoding.GetBytes(csv)).ToArray();
        }
    }
}
