using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Infrastructure;
using TaskFlow.Models;

namespace TaskFlow.Services
{
    // Authentication on top of the existing Users table (Email + PasswordHash).
    // Passwords are hashed with ASP.NET Core's PasswordHasher (PBKDF2); the login session itself
    // is a cookie issued by the AccountController.
    public class AuthService : IAuthService
    {
        private readonly AppDbContext _context;
        private readonly IPasswordHasher<User> _hasher;

        public AuthService(AppDbContext context, IPasswordHasher<User> hasher)
        {
            _context = context;
            _hasher = hasher;
        }

        public async Task<User?> ValidateCredentialsAsync(string email, string password)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) return null;

            var normalizedEmail = email.Trim().ToLowerInvariant();
            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == normalizedEmail);
            if (user == null) return null;

            PasswordVerificationResult result;
            try
            {
                result = _hasher.VerifyHashedPassword(user, user.PasswordHash, password);
            }
            catch (FormatException)
            {
                // The stored value is not a real hash (for example an old placeholder): nobody can log in with it.
                return null;
            }

            return result == PasswordVerificationResult.Failed ? null : user;
        }

        public async Task<User> RegisterAsync(string fullName, string email, string password)
        {
            var normalizedEmail = email.Trim().ToLowerInvariant();

            if (await _context.Users.AnyAsync(u => u.Email == normalizedEmail))
                throw new BusinessRuleException(AppText.Get("Errors.EmailInUse"));

            var user = new User
            {
                FullName = fullName.Trim(),
                Email = normalizedEmail,
                CreatedAt = AppClock.Now
            };
            user.PasswordHash = _hasher.HashPassword(user, password);

            _context.Users.Add(user);
            await _context.SaveChangesAsync();
            return user;
        }

        public async Task<User?> UpdateProfileAsync(int userId, string fullName)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return null;

            var name = (fullName ?? string.Empty).Trim();
            if (name.Length < 2 || name.Length > 100)
                throw new BusinessRuleException(AppText.Get("Errors.ProfileUpdateFailed"));

            user.FullName = name;
            await _context.SaveChangesAsync();
            return user;
        }

        public async Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword)
        {
            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
                throw new BusinessRuleException(AppText.Get("Errors.PasswordChangeFailed"));

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return false;

            PasswordVerificationResult result;
            try
            {
                result = _hasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword ?? string.Empty);
            }
            catch (FormatException)
            {
                return false;
            }

            if (result == PasswordVerificationResult.Failed) return false;

            user.PasswordHash = _hasher.HashPassword(user, newPassword);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<User?> UpdateAvatarAsync(int userId, string? avatarPath)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return null;

            user.AvatarPath = avatarPath;
            await _context.SaveChangesAsync();
            return user;
        }
    }
}
