using CampusJob.Domain.Entities;
namespace CampusJob.Application.Abstractions.Persistence
{
    public interface IUserRepository
    {
        Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default);
        // Requires an active transaction. Serializes avatar replacements on the user's row.
        Task<User?> GetForAvatarUpdateAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default);
        Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default);
        Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default);
        Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default);
        Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default);
        Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default);
        Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default);
        Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default);
        Task AddUserAsync(User user, CancellationToken cancellationToken = default);
        Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default);
        //Khi một User đăng ký với vai trò JOBSEEKER hoặc RECRUITER, hồ sơ tương ứng (jobseeker hoặc recruiter + recruiter_quotas)
        //phải được khởi tạo gắn với users.id để tránh lỗi NullReference khi họ vào trang cá nhân hoặc mua gói đăng tin sau này.
        Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default);

    }
}
