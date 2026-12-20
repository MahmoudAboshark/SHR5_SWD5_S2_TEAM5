using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    public interface IPasswordResetService
    {
        // Sends a 6-digit code if the email belongs to an active account (never reveals whether it does)
        Task RequestAsync(string email);

        // true when the code is right and the password was changed
        Task<bool> ResetAsync(string email, string code, string newPassword);
    }

    public class PasswordResetService : IPasswordResetService
    {
        private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);

        private readonly AppDbContext _context;
        private readonly IVerificationCodeService _codes;
        private readonly IPasswordHasher<User> _hasher;

        public PasswordResetService(AppDbContext context, IVerificationCodeService codes, IPasswordHasher<User> hasher)
        {
            _context = context;
            _codes = codes;
            _hasher = hasher;
        }

        private Task<User?> FindActiveAsync(string email)
        {
            var normalized = (email ?? string.Empty).Trim().ToLowerInvariant();
            return _context.Users.FirstOrDefaultAsync(u => u.Email == normalized && u.IsActive);
        }

        public async Task RequestAsync(string email)
        {
            var user = await FindActiveAsync(email);
            if (user == null) return;

            // Short cooldown so the form cannot be used to spam someone's inbox
            var last = await _context.VerificationCodes
                .Where(v => v.UserId == user.Id && v.Purpose == CodePurpose.PasswordReset)
                .OrderByDescending(v => v.CreatedAt)
                .Select(v => (DateTime?)v.CreatedAt)
                .FirstOrDefaultAsync();
            if (last != null && DateTime.UtcNow - last.Value < Cooldown) return;

            await _codes.SendCodeAsync(user, CodePurpose.PasswordReset);
        }

        public async Task<bool> ResetAsync(string email, string code, string newPassword)
        {
            var user = await FindActiveAsync(email);
            if (user == null) return false;

            if (!await _codes.VerifyAsync(user, CodePurpose.PasswordReset, code)) return false;

            user.PasswordHash = _hasher.HashPassword(user, newPassword);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}