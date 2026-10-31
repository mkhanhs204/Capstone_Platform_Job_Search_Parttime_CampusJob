using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence
{
    public record UserAccountAccess(
        string Role,
        AccountStatus Status
    );

    public interface IUserAccountRepository
    {
        Task<UserAccountAccess?> GetAccessAsync(
            string userId,
            CancellationToken cancellationToken = default
        );

        Task<PaginatedResult<UserAccountDto>> GetPageAsync(
            string? search,
            string[] allowedRoles,
            AccountStatus? status,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default
        );

        // Kiểm tra username đã tồn tại chưa
        Task<bool> ExistsByUsernameAsync(
            string username,
            CancellationToken cancellationToken = default
        );

        // Kiểm tra email đã tồn tại chưa
        Task<bool> ExistsByEmailAsync(
            string email,
            CancellationToken cancellationToken = default
        );

        // Tìm vai trò theo tên trong bảng roles
        Task<Role?> GetRoleByNameAsync(
            string roleName,
            CancellationToken cancellationToken = default
        );

        Task EnsureRoleProfileAsync(string userId, string roleName, CancellationToken cancellationToken = default);

        // Đưa tài khoản mới vào DbContext để chuẩn bị lưu
        Task AddAsync(
            User user,
            CancellationToken cancellationToken = default
        );

        Task<UserAccountDetailDto?> GetDetailAsync(
            string userId,
            string[] allowedRoles,
            CancellationToken cancellationToken = default
        );

        // Lấy entity để cập nhật, chỉ trong phạm vi vai trò được phép
        Task<User?> GetForUpdateAsync(
            string userId,
            string[] allowedRoles,
            CancellationToken cancellationToken = default
        );

        // Kiểm tra username có thuộc tài khoản khác không
        Task<bool> ExistsByUsernameExceptUserAsync(
            string username,
            string excludedUserId,
            CancellationToken cancellationToken = default
        );

        // Kiểm tra email có thuộc tài khoản khác không
        Task<bool> ExistsByEmailExceptUserAsync(
            string email,
            string excludedUserId,
            CancellationToken cancellationToken = default
        );

        Task AddModerationActionAsync(
            ModerationAction action,
            CancellationToken cancellationToken = default
        );
    }
}
