using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Infrastructure;
using TaskFlow.Models;
using TaskFlow.Services;
using TaskFlow.ViewModels;

namespace TaskFlow.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly IDashboardService _dashboard;
        private readonly IProjectService _projects;
        private readonly ITeamMemberService _members;

        public HomeController(IDashboardService dashboard, IProjectService projects, ITeamMemberService members)
        {
            _dashboard = dashboard;
            _projects = projects;
            _members = members;
        }

        // The dashboard
        public async Task<IActionResult> Index()
        {
            // Same scope for every number: my projects, and the tasks of my projects plus tasks assigned to me
            var userId = User.GetUserId();
            var dashboard = await _dashboard.GetDashboardAsync(userId: userId);

            var projects = (await _projects.GetAllAsync()) // newest first, tasks included
                .Where(p => userId.HasValue && p.CreatedByUserId == userId.Value)
                .ToList();

            var cards = projects.Select(ProjectCardViewModel.FromEntity).ToList();

            var model = new HomeViewModel
            {
                Dashboard = dashboard,
                TotalProjects = cards.Count,
                ActiveProjects = cards.Count(c => c.Status == "Active"),
                CompletedProjects = cards.Count(c => c.Status == "Completed"),
                TotalMembers = dashboard.TeamMemberCount,
                RecentProjects = cards.Take(3).ToList(),
                PriorityCounts = dashboard.PriorityCounts
            };

            return View(model);
        }

        // The page behind a 403 (Forbid() redirects here) - a real 403, not a bounce to the dashboard
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View("StatusPage", 403);
        }

        // Re-executed by UseStatusCodePages for empty 404 / 403 responses
        [AllowAnonymous]
        public IActionResult StatusPage(int code = 404)
        {
            Response.StatusCode = code;
            if (code != 403 && code != 404) return new EmptyResult();
            return View("StatusPage", code);
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
