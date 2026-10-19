using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Commands.CancelPayment;

public class CancelPaymentHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CancelPaymentHandler(IPackagePurchaseRepository purchaseRepository, IUnitOfWork unitOfWork)
    {
        _purchaseRepository = purchaseRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> HandleAsync(
        CancelPaymentCommand command,
        CancellationToken cancellationToken = default)
    {
        var purchase = await _purchaseRepository.GetByOrderCodeAsync(command.OrderCode, cancellationToken);
        if (purchase is null)
            return Result<bool>.Failure($"Package purchase with OrderCode '{command.OrderCode}' was not found.");

        if (purchase.Status == PaymentStatus.Paid)
            return Result<bool>.Failure("Cannot cancel an already completed purchase.");

        purchase.Status = PaymentStatus.Cancelled;
        await _purchaseRepository.UpdateAsync(purchase, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }
}
