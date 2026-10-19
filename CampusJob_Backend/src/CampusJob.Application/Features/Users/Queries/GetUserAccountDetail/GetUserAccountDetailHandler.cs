using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Users.Queries.GetUserAccountDetail
{
    public class GetUserAccountDetailHandler
    {
        private readonly IUserAccountRepository _repository;
        private readonly ICurrentUser _currentUser;
        private readonly GetUserAccountDetailValidator _validator;

        public GetUserAccountDetailHandler(
            IUserAccountRepository repository,
            ICurrentUser currentUser,
            GetUserAccountDetailValidator validator)
        {
            _repository = repository;
            _currentUser = currentUser;
            _validator = validator;
        }

        public async Task<Result<UserAccountDetailDto>> HandleAsync(
            GetUserAccountDetailQuery query,
            CancellationToken cancellationToken = default)
        {
            // 1. Kiểm tra người gọi đã đăng nhập
            var currentUserId = _currentUser.UserId;

            if (!_currentUser.IsAuthenticated ||
                string.IsNullOrWhiteSpace(currentUserId))
            {
                throw new ForbiddenException();
            }

            // 2. Lấy quyền và trạng thái hiện tại của người gọi
            var access = await _repository.GetAccessAsync(
                currentUserId,
                cancellationToken
            );

            if (access == null ||
                access.Status != AccountStatus.Active)
            {
                throw new ForbiddenException();
            }

            // 3. Xác định phạm vi tài khoản được phép xem
            var allowedRoles = access.Role.Trim().ToUpperInvariant() switch
            {
                "ADMIN" => new[] { "JOBSEEKER", "RECRUITER", "MANAGER" },

                "MANAGER" => new[] { "JOBSEEKER", "RECRUITER" },

                _ => throw new ForbiddenException()
            };

            // 4. Kiểm tra ID tài khoản cần xem
            _validator.Validate(query);

            // 5. Lấy thông tin tài khoản trong phạm vi được phép
            var account = await _repository.GetDetailAsync(
                query.UserId,
                allowedRoles,
                cancellationToken
            );

            if (account == null)
            {
                return Result<UserAccountDetailDto>.Failure(
                    "Không tìm thấy tài khoản."
                );
            }

            // 6. Trả thông tin chi tiết
            return Result<UserAccountDetailDto>.Success(account);
        }
    }
}
