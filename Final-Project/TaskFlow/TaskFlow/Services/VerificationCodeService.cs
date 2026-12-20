using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    public interface IVerificationCodeService
    {
        Task SendCodeAsync(User user, string purpose);
        Task<bool> VerifyAsync(User user, string purpose, string code);
    }

    public class VerificationCodeService : IVerificationCodeService
    {
        public const int MaxAttempts = 5;
        private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

        private readonly AppDbContext _context;
        private readonly IPasswordHasher<User> _hasher;
        private readonly IAppEmailSender _email;

        public VerificationCodeService(AppDbContext context, IPasswordHasher<User> hasher, IAppEmailSender email)
        {
            _context = context;
            _hasher = hasher;
            _email = email;
        }

        public async Task SendCodeAsync(User user, string purpose)
        {
            var old = await _context.VerificationCodes
                .Where(v => v.UserId == user.Id && v.Purpose == purpose && v.UsedAt == null)
                .ToListAsync();
            foreach (var o in old) o.UsedAt = DateTime.UtcNow;

            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            _context.VerificationCodes.Add(new VerificationCode
            {
                UserId = user.Id,
                Purpose = purpose,
                CodeHash = _hasher.HashPassword(user, code),
                ExpiresAt = DateTime.UtcNow.Add(Lifetime),
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            var subject = purpose == CodePurpose.Activation ? "TaskFlow activation code" : "TaskFlow password reset code";
            await _email.SendAsync(user.Email, subject,
                $"Your code is {code}. It is valid for {(int)Lifetime.TotalMinutes} minutes.");
        }

        public async Task<bool> VerifyAsync(User user, string purpose, string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return false;

            var now = DateTime.UtcNow;
            var candidates = await _context.VerificationCodes
                .Where(v => v.UserId == user.Id && v.Purpose == purpose && v.UsedAt == null && v.ExpiresAt > now && v.Attempts < MaxAttempts)
                .ToListAsync();

            foreach (var c in candidates)
            {
                PasswordVerificationResult r;
                try { r = _hasher.VerifyHashedPassword(user, c.CodeHash, code.Trim()); }
                catch (FormatException) { continue; }

                if (r != PasswordVerificationResult.Failed)
                {
                    c.UsedAt = now;
                    await _context.SaveChangesAsync();
                    return true;
                }
            }

            // Wrong code: count it against every live code of this user and purpose,
            // and burn a code once it has had MaxAttempts wrong guesses
            foreach (var c in candidates)
            {
                c.Attempts++;
                if (c.Attempts >= MaxAttempts) c.UsedAt = now;
            }
            if (candidates.Count > 0) await _context.SaveChangesAsync();
            return false;
        }
    }
}