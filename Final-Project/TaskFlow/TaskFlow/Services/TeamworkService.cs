using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Infrastructure;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    public class TeamworkService : ITeamworkService
    {
        private readonly AppDbContext _context;
        public TeamworkService(AppDbContext context) => _context = context;

        public async Task<Teamwork> CreateAsync(int userId, string name)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length < 2)
                throw new BusinessRuleException(AppText.Get("Errors.TeamworkNameRequired"));

            var teamwork = new Teamwork
            {
                Name = name.Length > 100 ? name.Substring(0, 100) : name,
                CreatedByUserId = userId,
                CreatedAt = AppClock.Now
            };
            _context.Teamworks.Add(teamwork);
            _context.TeamworkMembers.Add(new TeamworkMember
            {
                Teamwork = teamwork,
                UserId = userId,
                Role = UserRoles.Leader
            });
            await _context.SaveChangesAsync();
            return teamwork;
        }

        public async Task<List<TeamworkMember>> GetMembershipsForUserAsync(int userId) =>
            await _context.TeamworkMembers
                .Include(m => m.Teamwork)
                .AsNoTracking()
                .Where(m => m.UserId == userId)
                .OrderBy(m => m.Teamwork.Name)
                .ToListAsync();

        public Task<Teamwork?> GetAsync(int teamworkId) =>
            _context.Teamworks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == teamworkId);

        public Task<bool> IsMemberAsync(int teamworkId, int userId) =>
            _context.TeamworkMembers.AsNoTracking()
                .AnyAsync(m => m.TeamworkId == teamworkId && m.UserId == userId);

        public Task<bool> IsLeaderAsync(int teamworkId, int userId) =>
            _context.TeamworkMembers.AsNoTracking()
                .AnyAsync(m => m.TeamworkId == teamworkId && m.UserId == userId && m.Role == UserRoles.Leader);

        public async Task<List<int>> GetLedTeamMemberIdsAsync(int leaderId)
        {
            var teamIds = await _context.TeamworkMembers.AsNoTracking()
                .Where(m => m.UserId == leaderId && m.Role == UserRoles.Leader)
                .Select(m => m.TeamworkId).ToListAsync();
            var ids = await _context.TeamworkMembers.AsNoTracking()
                .Where(m => teamIds.Contains(m.TeamworkId))
                .Select(m => m.UserId).Distinct().ToListAsync();
            if (!ids.Contains(leaderId)) ids.Add(leaderId);
            return ids;
        }

        public async Task<List<TeamworkMember>> GetMembersAsync(int teamworkId) =>
            await _context.TeamworkMembers
                .Include(m => m.User)
                .AsNoTracking()
                .Where(m => m.TeamworkId == teamworkId)
                .OrderByDescending(m => m.Role == UserRoles.Leader)
                .ThenBy(m => m.User.FullName)
                .ToListAsync();
    }
}
