using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.AIModerationPolicies.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationPolicies
{
    public class GetAIModerationPoliciesHandler
    {
        private readonly IAIModerationPolicyRepository _policyRepository;
        private readonly IUserAccountRepository _userAccountRepository;
        private readonly ICurrentUser _currentUser;
        private readonly GetAIModerationPoliciesValidator _validator;

        public GetAIModerationPoliciesHandler(
            IAIModerationPolicyRepository policyRepository,
            IUserAccountRepository userAccountRepository,
            ICurrentUser currentUser,
            GetAIModerationPoliciesValidator validator)
        {
            _policyRepository = policyRepository;
            _userAccountRepository = userAccountRepository;
            _currentUser = currentUser;
            _validator = validator;
        }

        public async Task<Result<PaginatedResult<AIModerationPolicyDto>>> HandleAsync(
            GetAIModerationPoliciesQuery query,
            CancellationToken cancellationToken = default)
        {
            // 1. Kiểm tra người gọi đã đăng nhập và có ID.
            var userId = _currentUser.UserId;

            if (!_currentUser.IsAuthenticated ||
                string.IsNullOrWhiteSpace(userId))
            {
                throw new ForbiddenException();
            }

            // 2. Kiểm tra quyền và trạng thái hiện tại trong database.
            var access = await _userAccountRepository.GetAccessAsync(
                userId,
                cancellationToken);

            if (access == null ||
                access.Status != AccountStatus.Active ||
                !string.Equals(
                    access.Role,
                    "ADMIN",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ForbiddenException();
            }

            // 3. Kiểm tra điều kiện tìm kiếm và phân trang.
            _validator.Validate(query);

            // 4. Chuyển scope từ chuỗi sang enum.
            ModerationRuleRuleScope? scope = null;

            if (!string.IsNullOrWhiteSpace(query.Scope))
            {
                scope = query.Scope.Trim().ToUpperInvariant() switch
                {
                    "JOB" => ModerationRuleRuleScope.Job,
                    "POST" => ModerationRuleRuleScope.Post,
                    "COMMENT" => ModerationRuleRuleScope.Comment,
                    "REVIEW" => ModerationRuleRuleScope.Review,
                    "ALL" => ModerationRuleRuleScope.All,

                    _ => throw new InvalidOperationException(
                        "Scope không hợp lệ sau bước kiểm tra.")
                };
            }

            // 5. Lấy danh sách policy.
            var result = await _policyRepository.GetPageAsync(
                query.Search?.Trim(),
                scope,
                query.IsActive,
                query.PageNumber,
                query.PageSize,
                cancellationToken);

            // 6. Trả kết quả thành công.
            return Result<PaginatedResult<AIModerationPolicyDto>>
                .Success(result);
        }
    }
}
