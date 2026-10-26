using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Commands.CancelPayment;

public class CancelPaymentHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly CancelPaymentValidator _validator;

    public CancelPaymentHandler(
        IPackagePurchaseRepository purchaseRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        CancelPaymentValidator validator)
    {
        _purchaseRepository = purchaseRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result<bool>> HandleAsync(
        CancelPaymentCommand command,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        _validator.Validate(command);

        var purchase = await _purchaseRepository.GetByOrderCodeAsync(command.OrderCode, cancellationToken);
        if (purchase is null)
        {
            throw new AppException(ErrorCode.PaymentOrderNotFound);
        }

        var role = _currentUser.Role?.Trim().ToUpperInvariant();
        if (role != "ADMIN" && role != "MANAGER" && purchase.RecruiterId != currentUserId)
        {
            throw new AppException(ErrorCode.PaymentOwnershipRequired);
        }

        if (purchase.Status == PaymentStatus.Paid)
        {
            throw new AppException(ErrorCode.PaymentAlreadyCompleted);
        }

        purchase.Status = PaymentStatus.Cancelled;
        await _purchaseRepository.UpdateAsync(purchase, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }
}
