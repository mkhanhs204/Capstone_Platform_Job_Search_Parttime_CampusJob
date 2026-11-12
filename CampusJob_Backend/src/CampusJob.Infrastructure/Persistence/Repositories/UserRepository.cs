using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly CampusJobDbContext _dbContext;
        public UserRepository(CampusJobDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<User?> GetForAvatarUpdateAsync(string userId, CancellationToken cancellationToken = default)
        {
            if (_dbContext.Database.CurrentTransaction is null)
                throw new InvalidOperationException("Avatar updates require an active transaction.");
            var rows = await _dbContext.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id = {userId} FOR UPDATE")
                .AsTracking().ToListAsync(cancellationToken);
            var user = rows.SingleOrDefault();
            // The preflight lookup may already have tracked a version read before the lock.
            if (user is not null) await _dbContext.Entry(user).ReloadAsync(cancellationToken);
            return user;
        }

        public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
            => await _dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken);

        public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default)
            => await _dbContext.Users.AnyAsync(u => u.Username == username, cancellationToken);

        public async Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default)
            => await _dbContext.Users.AnyAsync(
                u => u.PhoneNumber == phoneNumber && (excludeUserId == null || u.Id != excludeUserId),
                cancellationToken);

        public async Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default)
            => await _dbContext.Roles.FirstOrDefaultAsync(r => r.Name == roleName, cancellationToken);
        public async Task AddUserAsync(User user, CancellationToken cancellationToken = default)
            => await _dbContext.Users.AddAsync(user, cancellationToken);
        public async Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default)
            => await _dbContext.JobSeekers.AddAsync(jobSeeker, cancellationToken);
        public async Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            await _dbContext.Recruiters.AddAsync(recruiter, cancellationToken);
            await _dbContext.RecruiterQuotas.AddAsync(quota, cancellationToken);
        }

        public async Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default)
            => await _dbContext.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        public async Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default)
            => await _dbContext.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        public async Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default)
        {
            var trimmed = username.Trim();
            return await _dbContext.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Username == trimmed, cancellationToken);
        }

        public async Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default)
        {
            var trimmed = identifier.Trim();
            var lower = trimmed.ToLower();
            return await _dbContext.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Email == lower || u.Username == trimmed || u.Username == lower, cancellationToken);
        }

        public async Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default)
            => await _dbContext.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber, cancellationToken);
    }
}
