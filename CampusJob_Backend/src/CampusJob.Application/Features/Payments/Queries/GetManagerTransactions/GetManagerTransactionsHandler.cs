using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Queries.GetManagerTransactions;

public class GetManagerTransactionsHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IUserAccountRepository _userAccountRepository;
    private readonly ICurrentUser _currentUser;
    private readonly GetManagerTransactionsValidator _validator;

    public GetManagerTransactionsHandler(
        IPackagePurchaseRepository purchaseRepository,
        IUserAccountRepository userAccountRepository,
        ICurrentUser currentUser,
        GetManagerTransactionsValidator validator)
    {
        _purchaseRepository = purchaseRepository;
        _userAccountRepository = userAccountRepository;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result<ManagerTransactionsResultDto>> HandleAsync(
        GetManagerTransactionsQuery query,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        var access = await _userAccountRepository.GetAccessAsync(currentUserId, cancellationToken);
        if (access == null || access.Status != AccountStatus.Active)
        {
            throw new AppException(ErrorCode.AccountBlockedOrInactive);
        }

        var role = access.Role.Trim().ToUpperInvariant();
        if (role != "MANAGER" && role != "ADMIN")
        {
            throw new AppException(ErrorCode.ManagerAccessRequired);
        }

        _validator.Validate(query);

        var summary = await _purchaseRepository.GetTransactionSummaryAsync(
            query.Search,
            query.RecruiterId,
            query.Status,
            query.FromDateUtc,
            query.ToDateUtc,
            cancellationToken);

        var transactions = await _purchaseRepository.GetManagerTransactionsAsync(
            query.Search,
            query.RecruiterId,
            query.Status,
            query.FromDateUtc,
            query.ToDateUtc,
            query.PageNumber,
            query.PageSize,
            cancellationToken);

        return Result<ManagerTransactionsResultDto>.Success(
            new ManagerTransactionsResultDto(summary, transactions));
    }
}
