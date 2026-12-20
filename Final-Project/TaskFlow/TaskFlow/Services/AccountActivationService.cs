using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    public interface IAccountActivationService
    {
        // true when the code is right and the account is now active
        Task<bool> ConfirmAsync(string email, string code);

        // 0 = a new code was sent, greater than 0 = seconds to wait, -1 = no pending account for this email
        Task<int> ResendAsync(string email);
    }

    public class AccountActivationService : IAccountActivationService
    {
        public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

        private readonly AppDbContext _context;
        private readonly IVerificationCodeService _codes;

        public AccountActivationService(AppDbContext context, IVerificationCodeService codes)
        {
            _context = context;
            _codes = codes;
        }

        public async Task<bool> ConfirmAsync(string email, string code)
        {
            var user = await FindAsync(email);
            if (user == null) return false;
            if (user.IsActive) return true;

            if (!await _codes.VerifyAsync(user, CodePurpose.Activation, code)) return false;

            user.IsActive = true;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<int> ResendAsync(string email)
        {
            var user = await FindAsync(email);
            if (user == null || user.IsActive) return -1;

            var last = await _context.VerificationCodes
                .Where(v => v.UserId == user.Id && v.Purpose == CodePurpose.Activation)
                .OrderByDescending(v => v.CreatedAt)
                .Select(v => (DateTime?)v.CreatedAt)
                .FirstOrDefaultAsync();

            if (last != null)
            {
                var wait = ResendCooldown - (DateTime.UtcNow - last.Value);
                if (wait > TimeSpan.Zero) return (int)Math.Ceiling(wait.TotalSeconds);
            }

            await _codes.SendCodeAsync(user, CodePurpose.Activation);
            return 0;
        }

        private Task<User?> FindAsync(string email)
        {
            var normalized = (email ?? string.Empty).Trim().ToLowerInvariant();
            return _context.Users.FirstOrDefaultAsync(u => u.Email == normalized);
        }
    }
}