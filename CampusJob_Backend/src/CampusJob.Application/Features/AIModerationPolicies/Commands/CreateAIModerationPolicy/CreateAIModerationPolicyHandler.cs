using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.CreateAIModerationPolicy
{
    public class CreateAIModerationPolicyHandler
    {
        private readonly IAIModerationPolicyRepository _policyRepository;
        private readonly IUserAccountRepository _userAccountRepository;
        private readonly ICurrentUser _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly CreateAIModerationPolicyValidator _validator;

        public CreateAIModerationPolicyHandler(
            IAIModerationPolicyRepository policyRepository,
            IUserAccountRepository userAccountRepository,
            ICurrentUser currentUser,
            IUnitOfWork unitOfWork,
            CreateAIModerationPolicyValidator validator)
        {
            _policyRepository = policyRepository;
            _userAccountRepository = userAccountRepository;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _validator = validator;
        }

        public async Task<Result<long>> HandleAsync(
            CreateAIModerationPolicyCommand command,
            CancellationToken cancellationToken = default)
        {
            // 1. Kiểm tra người gọi đã đăng nhập.
            var userId = _currentUser.UserId;

            if (!_currentUser.IsAuthenticated ||
                string.IsNullOrWhiteSpace(userId))
            {
                throw new ForbiddenException();
            }

            // 2. Chỉ cho phép ADMIN đang Active tạo policy.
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

            // 3. Kiểm tra dữ liệu đầu vào.
            _validator.Validate(command);

            // 4. Chuyển phạm vi nội dung sang enum.
            var scope = command.RuleScope.Trim().ToUpperInvariant() switch
            {
                "JOB" => ModerationRuleRuleScope.Job,
                "POST" => ModerationRuleRuleScope.Post,
                "COMMENT" => ModerationRuleRuleScope.Comment,
                "REVIEW" => ModerationRuleRuleScope.Review,
                "ALL" => ModerationRuleRuleScope.All,

                _ => throw new InvalidOperationException(
                    "Phạm vi không hợp lệ sau bước kiểm tra.")
            };

            // 5. Chuyển hành động kiểm duyệt sang enum.
            var action = command.ModerationAction
                .Trim()
                .ToUpperInvariant() switch
            {
                "FLAG" => ModerationRuleModerationAction.Flag,
                "HIDE" => ModerationRuleModerationAction.Hide,
                "PENDING_REVIEW" => ModerationRuleModerationAction.PendingReview,

                _ => throw new InvalidOperationException(
                    "Hành động không hợp lệ sau bước kiểm tra.")
            };

            // 6. Tạo entity.
            var now = DateTime.UtcNow;

            var policy = new ModerationRule
            {
                RuleName = command.RuleName.Trim(),
                RuleScope = scope,
                ConfidenceThreshold = command.ConfidenceThreshold!.Value,
                ModerationAction = action,
                IsActive = command.IsActive,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            // 7. Thêm và lưu vào database.
            await _policyRepository.AddAsync(
                policy,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // 8. Trả ID của policy vừa tạo.
            return Result<long>.Success(policy.Id);
        }
    }
}
