using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Queries.GetPaymentStatus;

public class GetPaymentStatusHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IPaymentGateway? _paymentGateway;
    private readonly ProcessWebhookHandler? _processWebhookHandler;
    private readonly IUnitOfWork? _unitOfWork;

    public GetPaymentStatusHandler(
        IPackagePurchaseRepository purchaseRepository,
        ICurrentUser currentUser,
        IPaymentGateway? paymentGateway = null,
        ProcessWebhookHandler? processWebhookHandler = null,
        IUnitOfWork? unitOfWork = null)
    {
        _purchaseRepository = purchaseRepository;
        _currentUser = currentUser;
        _paymentGateway = paymentGateway;
        _processWebhookHandler = processWebhookHandler;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PaymentStatusDto>> HandleAsync(
        GetPaymentStatusQuery query,
        CancellationToken cancellationToken = default)
    {
        var purchase = await _purchaseRepository.GetByOrderCodeAsync(query.OrderCode, cancellationToken);
        if (purchase is null)
        {
            throw new AppException(ErrorCode.PaymentOrderNotFound);
        }

        var currentUserId = _currentUser.UserId;
        var role = _currentUser.Role?.Trim().ToUpperInvariant();
        if (role == "RECRUITER" && purchase.RecruiterId != currentUserId)
        {
            throw new AppException(ErrorCode.PaymentOwnershipRequired);
        }

        // Real-time fallback sync with PayOS if the order is still Pending in local DB
        if (purchase.Status == PaymentStatus.Pending && _paymentGateway is not null)
        {
            var providerStatus = await _paymentGateway.GetPaymentLinkStatusAsync(purchase.OrderCode, cancellationToken);
            if (providerStatus is not null)
            {
                if (string.Equals(providerStatus.Status, "PAID", StringComparison.OrdinalIgnoreCase) && _processWebhookHandler is not null)
                {
                    await _processWebhookHandler.HandleAsync(new ProcessWebhookCommand(
                        OrderCode: purchase.OrderCode,
                        IsSuccess: true,
                        ProviderEventId: providerStatus.ReferenceId,
                        Payload: providerStatus.RawPayload,
                        AmountPaid: providerStatus.AmountPaid
                    ), cancellationToken);
                    purchase = await _purchaseRepository.GetByOrderCodeAsync(query.OrderCode, cancellationToken) ?? purchase;
                }
                else if (string.Equals(providerStatus.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(providerStatus.Status, "EXPIRED", StringComparison.OrdinalIgnoreCase))
                {
                    purchase.Status = PaymentStatus.Cancelled;
                    await _purchaseRepository.UpdateAsync(purchase, cancellationToken);
                    if (_unitOfWork is not null)
                    {
                        await _unitOfWork.SaveChangesAsync(cancellationToken);
                    }
                }
            }
        }

        var dto = new PaymentStatusDto(
            purchase.Id,
            purchase.OrderCode,
            purchase.Status.ToString().ToUpperInvariant(),
            purchase.PricePaid,
            purchase.PurchasedAtUtc,
            purchase.PackageId,
            purchase.Package?.Name ?? string.Empty
        );

        return Result<PaymentStatusDto>.Success(dto);
    }
}
