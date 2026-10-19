using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Users.Queries.GetUserAccounts
{
    public class GetUserAccountsHandler
    {
        private readonly IUserAccountRepository _repository;
        private readonly ICurrentUser _currentUser;
        private readonly GetUserAccountsValidator _validator;

        public GetUserAccountsHandler(
            IUserAccountRepository repository,
            ICurrentUser currentUser,
            GetUserAccountsValidator validator)
        {
            _repository = repository;
            _currentUser = currentUser;
            _validator = validator;
        }

        public async Task<Result<PaginatedResult<UserAccountDto>>> HandleAsync(
            GetUserAccountsQuery query,
            CancellationToken cancellationToken = default)
        {
            // 1. Kiểm tra người gọi đã đăng nhập và có ID
            var userId = _currentUser.UserId;

            if (!_currentUser.IsAuthenticated ||
                string.IsNullOrWhiteSpace(userId))
            {
                throw new ForbiddenException();
            }

            // 2. Lấy vai trò và trạng thái hiện tại từ database
            var access = await _repository.GetAccessAsync(
                userId,
                cancellationToken
            );

            if (access == null || access.Status != AccountStatus.Active)
            {
                throw new ForbiddenException();
            }

            // 3. Xác định các vai trò người gọi được phép xem
            var allowedRoles = access.Role.Trim().ToUpperInvariant() switch
            {
                "ADMIN" => new[] { "JOBSEEKER", "RECRUITER", "MANAGER" },

                "MANAGER" => new[] { "JOBSEEKER", "RECRUITER" },

                _ => throw new ForbiddenException()
            };

            // 4. Kiểm tra dữ liệu tìm kiếm và phân trang
            _validator.Validate(query);

            // 5. Nếu chọn bộ lọc role, kiểm tra role đó thuộc phạm vi được xem
            if (!string.IsNullOrWhiteSpace(query.Role))
            {
                var selectedRole = query.Role.Trim().ToUpperInvariant();

                if (!allowedRoles.Contains(selectedRole))
                {
                    throw new ForbiddenException();
                }

                allowedRoles = new[] { selectedRole };
            }

            // 6. Chuyển trạng thái từ chuỗi sang enum
            AccountStatus? status = null;

            if (!string.IsNullOrWhiteSpace(query.Status))
            {
                status = query.Status.Trim().ToUpperInvariant() switch
                {
                    "PENDING_VERIFICATION" => AccountStatus.PendingVerification,
                    "ACTIVE" => AccountStatus.Active,
                    "SUSPENDED" => AccountStatus.Suspended,
                    "BLOCKED" => AccountStatus.Blocked,
                    "DEACTIVATED" => AccountStatus.Deactivated,

                    // Validator đã kiểm tra các giá trị này ở trên
                    _ => throw new InvalidOperationException(
                        "Trạng thái không hợp lệ sau bước kiểm tra."
                    )
                };
            }

            // 7. Lấy danh sách theo phạm vi quyền và điều kiện lọc
            var result = await _repository.GetPageAsync(
                query.Search?.Trim(),
                allowedRoles,
                status,
                query.PageNumber,
                query.PageSize,
                cancellationToken
            );

            // 8. Trả kết quả thành công
            return Result<PaginatedResult<UserAccountDto>>.Success(result);
        }
    }
}
