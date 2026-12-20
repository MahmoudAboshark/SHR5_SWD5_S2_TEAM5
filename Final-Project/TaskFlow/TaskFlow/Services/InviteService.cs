using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Infrastructure;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    public interface IInviteService
    {
        Task CreateAsync(User leader, Teamwork teamwork, string email, Func<string, string> buildLink);
        Task<Invite?> FindValidAsync(string token);
        Task<User> AcceptAsync(string token, string fullName, string password);

        // True when the invited email already has a TaskFlow account
        Task<bool> HasAccountAsync(string email);

        // An existing user opens the invite link while signed in: they join the team.
        // Throws BusinessRuleException when the invite is invalid or belongs to another account.
        Task<Teamwork> JoinExistingAsync(string token, int userId);
    }

    public class InviteService : IInviteService
    {
        private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);
        private readonly AppDbContext _context;
        private readonly Microsoft.AspNetCore.Identity.IPasswordHasher<User> _hasher;
        private readonly IAppEmailSender _email;

        public InviteService(AppDbContext context,
            Microsoft.AspNetCore.Identity.IPasswordHasher<User> hasher, IAppEmailSender email)
        {
            _context = context;
            _hasher = hasher;
            _email = email;
        }

        private static string Hash(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

        public async Task CreateAsync(User leader, Teamwork teamwork, string email, Func<string, string> buildLink)
        {
            email = (email ?? string.Empty).Trim().ToLowerInvariant();
            if (!AllowedEmailDomainsAttribute.IsAllowed(email))
                throw new BusinessRuleException(AppText.Get("Errors.EmailDomainRequired"));

            // Someone who already has an account can be invited too: they get a link to join the team
            var existing = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (existing != null && await _context.TeamworkMembers
                    .AnyAsync(m => m.TeamworkId == teamwork.Id && m.UserId == existing.Id))
                throw new BusinessRuleException(AppText.Get("Errors.AlreadyTeamMember"));

            var old = await _context.Invites
                .Where(i => i.LeaderId == leader.Id && i.Email == email && i.UsedAt == null).ToListAsync();
            foreach (var o in old) o.UsedAt = DateTime.UtcNow;

            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');
            _context.Invites.Add(new Invite
            {
                Email = email,
                LeaderId = leader.Id,
                TeamworkId = teamwork.Id,
                TokenHash = Hash(token),
                ExpiresAt = DateTime.UtcNow.Add(Lifetime)
            });
            await _context.SaveChangesAsync();

            var link = buildLink(token);
            var text = existing != null
                ? leader.FullName + " invited you to join the team " + teamwork.Name + " on TaskFlow. " +
                  "You already have an account. Open this link, sign in and press Join (valid 7 days): " + link
                : leader.FullName + " invited you to join " + teamwork.Name + " on TaskFlow. " +
                  "Open this link to set your password (valid 7 days): " + link;
            await _email.SendAsync(email, "You are invited to TaskFlow", text);
        }

        public Task<bool> HasAccountAsync(string email) =>
            _context.Users.AnyAsync(u => u.Email == (email ?? string.Empty).Trim().ToLower());

        public async Task<Teamwork> JoinExistingAsync(string token, int userId)
        {
            var invite = await FindValidAsync(token)
                ?? throw new BusinessRuleException(AppText.Get("Errors.InviteInvalid"));
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null || !string.Equals(user.Email, invite.Email, StringComparison.OrdinalIgnoreCase))
                throw new BusinessRuleException(AppText.Get("Errors.InviteWrongAccount"));
            if (!invite.TeamworkId.HasValue)
                throw new BusinessRuleException(AppText.Get("Errors.InviteInvalid"));

            var teamwork = await _context.Teamworks.FirstOrDefaultAsync(t => t.Id == invite.TeamworkId.Value)
                ?? throw new BusinessRuleException(AppText.Get("Errors.InviteInvalid"));

            var already = await _context.TeamworkMembers
                .AnyAsync(m => m.TeamworkId == teamwork.Id && m.UserId == userId);
            if (!already)
                _context.TeamworkMembers.Add(new TeamworkMember
                {
                    TeamworkId = teamwork.Id,
                    UserId = userId,
                    Role = UserRoles.Member
                });
            invite.UsedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return teamwork;
        }

        public Task<Invite?> FindValidAsync(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return Task.FromResult<Invite?>(null);
            var hash = Hash(token.Trim());
            var now = DateTime.UtcNow;
            return _context.Invites.Include(i => i.Teamwork).FirstOrDefaultAsync(i =>
                i.TokenHash == hash && i.UsedAt == null && i.ExpiresAt > now);
        }

        public async Task<User> AcceptAsync(string token, string fullName, string password)
        {
            var invite = await FindValidAsync(token)
                ?? throw new BusinessRuleException(AppText.Get("Errors.InviteInvalid"));
            if (await _context.Users.AnyAsync(u => u.Email == invite.Email))
                throw new BusinessRuleException(AppText.Get("Errors.EmailAlreadyRegistered"));

            var user = new User
            {
                FullName = fullName.Trim(),
                Email = invite.Email,
                Role = UserRoles.Member,
                IsActive = true
            };
            user.PasswordHash = _hasher.HashPassword(user, password);
            _context.Users.Add(user);
            invite.UsedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // The invitee joins the Teamwork the invite came from as a Member
            if (invite.TeamworkId.HasValue)
            {
                var alreadyMember = await _context.TeamworkMembers
                    .AnyAsync(m => m.TeamworkId == invite.TeamworkId.Value && m.UserId == user.Id);
                if (!alreadyMember)
                {
                    _context.TeamworkMembers.Add(new TeamworkMember
                    {
                        TeamworkId = invite.TeamworkId.Value,
                        UserId = user.Id,
                        Role = UserRoles.Member
                    });
                    await _context.SaveChangesAsync();
                }
            }
            return user;
        }
    }
}
            