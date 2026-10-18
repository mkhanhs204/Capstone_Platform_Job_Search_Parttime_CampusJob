using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Persistence.Repositories
{
    public class UserAccountRepository : IUserAccountRepository
    {
        private readonly CampusJobDbContext _context;

        public UserAccountRepository(CampusJobDbContext context)
        {
            _context = context;
        }
        public async Task<UserAccountAccess?> GetAccessAsync(string userId, CancellationToken cancellationToken = default)
        {

            return await _context.Users
                .AsNoTracking()
                .Where(user =>user.Id == userId)
                .Select(user => new UserAccountAccess(
                    user.Role.Name,
                    user.AccountStatus
                    ))
                .SingleOrDefaultAsync(cancellationToken);
        }

        public async Task<PaginatedResult<UserAccountDto>> GetPageAsync(string? search, string[] allowedRoles, AccountStatus? status, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            var query = _context.Users
                .AsNoTracking()
                .Where(user => allowedRoles.Contains(user.Role.Name));

            if (!string.IsNullOrWhiteSpace(search))
            {
                var keyword = search.Trim();
                query = query.Where(user => user.Username.Contains(keyword)||
                    user.Email.Contains(keyword)||
                    (user.FullName != null && user.FullName.Contains(keyword))
                    );
            }

            if (status.HasValue)
            {
                query = query.Where(user =>
                    user.AccountStatus == status.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var users = await query
              .OrderByDescending(user => user.CreatedAtUtc)
              .ThenBy(user => user.Id)
              .Skip((pageNumber - 1) * pageSize)
              .Take(pageSize)
              .Select(user => new
              {
                  user.Id,
                  user.Username,
                  user.FullName,
                  user.Email,
                  Role = user.Role.Name,
                  user.AccountStatus,
                  user.CreatedAtUtc
              }).ToListAsync(cancellationToken);

            var items = users.Select(user => new UserAccountDto
            {
                Id = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.Role,
                AccountStatus = user.AccountStatus switch
                {
                    AccountStatus.PendingVerification => "PENDING_VERIFICATION",
                    AccountStatus.Active => "ACTIVE",
                    AccountStatus.Suspended => "SUSPENDED",
                    AccountStatus.Blocked => "BLOCKED",
                    AccountStatus.Deactivated => "DEACTIVATED",
                    _ => "UNKNOWN"
                },
                CreatedAtUtc = user.CreatedAtUtc
               
            }).ToList();
            return new PaginatedResult<UserAccountDto>(
                items,
                totalCount,
                pageNumber,
                pageSize);
        }

        public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default)
        {
            return await _context.Users
                .AsNoTracking()
                .AnyAsync(user => user.Username == username, cancellationToken);
        }

        public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
        {
            return await _context.Users
                .AsNoTracking()
                .AnyAsync(user => user.Email == email, cancellationToken);
        }

        public async Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default)
        {
            return await _context.Roles
                .AsNoTracking()
                .SingleOrDefaultAsync(role => role.Name == roleName, cancellationToken);
        }

        public async Task AddAsync(User user, CancellationToken cancellationToken = default)
        {
            await _context.Users.AddAsync(user, cancellationToken);
        }

        public async Task<UserAccountDetailDto?> GetDetailAsync(string userId,string[] allowedRoles,CancellationToken cancellationToken = default)
        {
            // Chỉ tìm tài khoản nằm trong phạm vi được phép xem
            var user = await _context.Users
                .AsNoTracking()
                .Where(user =>
                    user.Id == userId &&
                    allowedRoles.Contains(user.Role.Name)
                )
                .Select(user => new
                {
                    user.Id,
                    user.Username,
                    user.Email,
                    user.FullName,
                    user.PhoneNumber,
                    user.DateOfBirth,
                    user.Gender,
                    user.AvatarUrl,
                    Role = user.Role.Name,
                    user.AccountStatus,
                    user.EmailVerifiedAtUtc,
                    user.CreatedAtUtc,
                    user.UpdatedAtUtc
                })
                .SingleOrDefaultAsync(cancellationToken);

            if (user == null)
            {
                return null;
            }

            // Chuyển dữ liệu vừa lấy sang DTO
            return new UserAccountDetailDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                FullName = user.FullName,
                PhoneNumber = user.PhoneNumber,
                DateOfBirth = user.DateOfBirth,

                Gender = user.Gender?.ToString().ToUpperInvariant(),

                AvatarUrl = user.AvatarUrl,
                Role = user.Role,

                AccountStatus = user.AccountStatus switch
                {
                    AccountStatus.PendingVerification => "PENDING_VERIFICATION",
                    AccountStatus.Active => "ACTIVE",
                    AccountStatus.Suspended => "SUSPENDED",
                    AccountStatus.Blocked => "BLOCKED",
                    AccountStatus.Deactivated => "DEACTIVATED",
                    _ => "UNKNOWN"
                },

                EmailVerifiedAtUtc = user.EmailVerifiedAtUtc,
                CreatedAtUtc = user.CreatedAtUtc,
                UpdatedAtUtc = user.UpdatedAtUtc
            };
        }
        public async Task<User?> GetForUpdateAsync(
    string userId,
    string[] allowedRoles,
    CancellationToken cancellationToken = default)
        {
            return await _context.Users
                .AsTracking()
                .Where(user =>
                    user.Id == userId &&
                    allowedRoles.Contains(user.Role.Name)
                )
                .SingleOrDefaultAsync(cancellationToken);
        }

        public async Task<bool> ExistsByUsernameExceptUserAsync(
            string username,
            string excludedUserId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Users
                .AnyAsync(
                    user =>
                        user.Username == username &&
                        user.Id != excludedUserId,
                    cancellationToken
                );
        }

        public async Task<bool> ExistsByEmailExceptUserAsync(
            string email,
            string excludedUserId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Users
                .AnyAsync(
                    user =>
                        user.Email == email &&
                        user.Id != excludedUserId,
                    cancellationToken
                );
        }

        public async Task AddModerationActionAsync(
            ModerationAction action,
            CancellationToken cancellationToken = default)
        {
            await _context.ModerationActions.AddAsync(
                action,
                cancellationToken
            );
        }
    }
}
