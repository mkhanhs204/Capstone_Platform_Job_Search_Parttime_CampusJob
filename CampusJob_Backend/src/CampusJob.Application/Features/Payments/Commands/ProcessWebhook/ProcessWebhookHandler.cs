using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Commands.ProcessWebhook;

public class ProcessWebhookHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IUnitOfWork _unitOfWork;

    public ProcessWebhookHandler(
        IPackagePurchaseRepository purchaseRepository,
        IRecruiterRepository recruiterRepository,
        IPaymentGateway paymentGateway,
        IUnitOfWork unitOfWork)
    {
        _purchaseRepository = purchaseRepository;
        _recruiterRepository = recruiterRepository;
        _paymentGateway = paymentGateway;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> HandleAsync(
        ProcessWebhookCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(command.Signature) && !string.IsNullOrEmpty(command.Payload))
        {
            var isValidSignature = await _paymentGateway.VerifyWebhookDataAsync(command.Payload, command.Signature);
            if (!isValidSignature)
            {
                throw new AppException(ErrorCode.InvalidPaymentWebhookSignature);
            }
        }

        var purchase = await _purchaseRepository.GetByOrderCodeAsync(command.OrderCode, cancellationToken);
        if (purchase is null)
        {
            throw new AppException(ErrorCode.PaymentOrderNotFound);
        }

        // Case 4: Idempotency check (BR-06)
        if (!string.IsNullOrWhiteSpace(command.ProviderEventId))
        {
            var existingEvent = await _recruiterRepository.GetPaymentEventByProviderIdAsync(command.ProviderEventId, cancellationToken);
            if (existingEvent != null && existingEvent.Processed)
            {
                return Result<bool>.Success(true);
            }
        }

        if (purchase.Status == PaymentStatus.Paid)
        {
            return Result<bool>.Success(true);
        }

        // Case 9: Payment received after order was already cancelled
        if (purchase.Status == PaymentStatus.Cancelled)
        {
            if (!string.IsNullOrWhiteSpace(command.ProviderEventId))
            {
                await _recruiterRepository.AddPaymentEventAsync(new PaymentEvent
                {
                    PurchaseId = purchase.Id,
                    ProviderEventId = command.ProviderEventId,
                    Payload = !string.IsNullOrWhiteSpace(command.Payload) ? command.Payload : "{}",
                    Processed = false,
                    CreatedAtUtc = DateTime.UtcNow
                }, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return Result<bool>.Failure($"Payment received for already cancelled order {command.OrderCode}. Manual reconciliation required.");
        }

        if (!command.IsSuccess)
        {
            purchase.Status = PaymentStatus.Failed;
            await _purchaseRepository.UpdateAsync(purchase, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<bool>.Success(false);
        }

        // Case 6: Verify transferred amount matches package price
        if (command.AmountPaid.HasValue && command.AmountPaid.Value < purchase.PricePaid)
        {
            if (!string.IsNullOrWhiteSpace(command.ProviderEventId))
            {
                await _recruiterRepository.AddPaymentEventAsync(new PaymentEvent
                {
                    PurchaseId = purchase.Id,
                    ProviderEventId = command.ProviderEventId,
                    Payload = !string.IsNullOrWhiteSpace(command.Payload) ? command.Payload : "{}",
                    Processed = false,
                    CreatedAtUtc = DateTime.UtcNow
                }, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return Result<bool>.Failure($"Payment amount mismatch for order {command.OrderCode}: expected {purchase.PricePaid}, received {command.AmountPaid.Value}.");
        }

        // Case 1 & Case 8: ACID Transaction for crediting quota and writing ledger
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            purchase.Status = PaymentStatus.Paid;
            await _purchaseRepository.UpdateAsync(purchase, cancellationToken);

            var recruiterQuota = await _recruiterRepository.GetQuotaByRecruiterIdAsync(purchase.RecruiterId, cancellationToken);
            var normalLimit = purchase.Package?.NormalPostLimit ?? 0;
            var urgentLimit = purchase.Package?.UrgentPostLimit ?? 0;

            if (recruiterQuota is null)
            {
                recruiterQuota = new RecruiterQuota
                {
                    RecruiterId = purchase.RecruiterId,
                    NormalPostsRemaining = normalLimit,
                    UrgentPostsRemaining = urgentLimit
                };
                await _recruiterRepository.AddQuotaAsync(recruiterQuota, cancellationToken);
            }
            else
            {
                recruiterQuota.NormalPostsRemaining += normalLimit;
                recruiterQuota.UrgentPostsRemaining += urgentLimit;
                await _recruiterRepository.UpdateQuotaAsync(recruiterQuota, cancellationToken);
            }

            // Quota ledger entries (BR-03 & BR-05)
            if (normalLimit > 0)
            {
                await _recruiterRepository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
                {
                    RecruiterId = purchase.RecruiterId,
                    PurchaseId = purchase.Id,
                    QuotaType = RecruiterQuotaLedgerQuotaType.Normal,
                    QuantityChange = normalLimit,
                    Reason = RecruiterQuotaLedgerReason.PackagePurchase,
                    CreatedAtUtc = DateTime.UtcNow
                }, cancellationToken);
            }

            if (urgentLimit > 0)
            {
                await _recruiterRepository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
                {
                    RecruiterId = purchase.RecruiterId,
                    PurchaseId = purchase.Id,
                    QuotaType = RecruiterQuotaLedgerQuotaType.Urgent,
                    QuantityChange = urgentLimit,
                    Reason = RecruiterQuotaLedgerReason.PackagePurchase,
                    CreatedAtUtc = DateTime.UtcNow
                }, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(command.ProviderEventId))
            {
                await _recruiterRepository.AddPaymentEventAsync(new PaymentEvent
                {
                    PurchaseId = purchase.Id,
                    ProviderEventId = command.ProviderEventId,
                    Payload = !string.IsNullOrWhiteSpace(command.Payload) ? command.Payload : "{}",
                    Processed = true,
                    CreatedAtUtc = DateTime.UtcNow
                }, cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<bool>.Success(true);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
