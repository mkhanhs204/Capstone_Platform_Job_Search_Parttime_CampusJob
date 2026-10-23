using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicy;

public class UpdateAIModerationPolicyHandler
{
    private readonly IAIModerationPolicyRepository _policyRepository;
    private readonly IUserAccountRepository _userAccountRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly UpdateAIModerationPolicyValidator _validator;

    public UpdateAIModerationPolicyHandler(
        IAIModerationPolicyRepository policyRepository,
        IUserAccountRepository userAccountRepository,
        ICurrentUser currentUser,
        IUnitOfWork unitOfWork,
        UpdateAIModerationPolicyValidator validator)
    {
        _policyRepository = policyRepository;
        _userAccountRepository = userAccountRepository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result> HandleAsync(
        UpdateAIModerationPolicyCommand command,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra người gọi đã đăng nhập.
        var userId = _currentUser.UserId;

        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        // 2. Chỉ cho phép ADMIN đang Active cập nhật policy.
        var access = await _userAccountRepository.GetAccessAsync(userId, cancellationToken);

        if (access == null ||
            access.Status != AccountStatus.Active ||
            !string.Equals(access.Role, "ADMIN", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(ErrorCode.AdminAccessRequired);
        }

        // 3. Kiểm tra dữ liệu đầu vào.
        _validator.Validate(command);

        // 4. Lấy policy cần cập nhật.
        var policy = await _policyRepository.GetForUpdateAsync(command.Id, cancellationToken);

        if (policy == null)
        {
            throw new AppException(ErrorCode.AIModerationPolicyNotFound);
        }

        // 5. Chuyển phạm vi nội dung sang enum.
        var scope = command.RuleScope.Trim().ToUpperInvariant() switch
        {
            "JOB" => ModerationRuleRuleScope.Job,
            "POST" => ModerationRuleRuleScope.Post,
            "COMMENT" => ModerationRuleRuleScope.Comment,
            "REVIEW" => ModerationRuleRuleScope.Review,
            "ALL" => ModerationRuleRuleScope.All,
            _ => throw new InvalidOperationException("Invalid rule scope after validation.")
        };

        // 6. Chuyển hành động kiểm duyệt sang enum.
        var action = command.ModerationAction.Trim().ToUpperInvariant() switch
        {
            "FLAG" => ModerationRuleModerationAction.Flag,
            "HIDE" => ModerationRuleModerationAction.Hide,
            "PENDING_REVIEW" => ModerationRuleModerationAction.PendingReview,
            _ => throw new InvalidOperationException("Invalid moderation action after validation.")
        };

        // 7. Cập nhật các trường.
        policy.RuleName = command.RuleName.Trim();
        policy.RuleScope = scope;
        policy.ConfidenceThreshold = command.ConfidenceThreshold!.Value;
        policy.ModerationAction = action;

        if (command.IsActive.HasValue)
        {
            policy.IsActive = command.IsActive.Value;
        }

        policy.UpdatedAtUtc = DateTime.UtcNow;

        // 8. Lưu thay đổi.
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
