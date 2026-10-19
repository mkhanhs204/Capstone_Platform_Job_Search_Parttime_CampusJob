using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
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
                return Result<bool>.Failure("Invalid webhook signature.");
        }

        var purchase = await _purchaseRepository.GetByOrderCodeAsync(command.OrderCode, cancellationToken);
        if (purchase is null)
            return Result<bool>.Failure($"Package purchase with OrderCode '{command.OrderCode}' was not found.");

        // Idempotency check (BR-06)
        if (purchase.Status == PaymentStatus.Paid)
        {
            return Result<bool>.Success(true);
        }

        if (!command.IsSuccess)
        {
            purchase.Status = PaymentStatus.Failed;
            await _purchaseRepository.UpdateAsync(purchase, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<bool>.Success(false);
        }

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

            // Payment event record for idempotency and audit (BR-06)
            var eventId = !string.IsNullOrWhiteSpace(command.ProviderEventId)
                ? command.ProviderEventId
                : $"evt_{purchase.OrderCode}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";

            var paymentEvent = new PaymentEvent
            {
                PurchaseId = purchase.Id,
                ProviderEventId = eventId,
                Payload = command.Payload ?? $"{{\"orderCode\":{purchase.OrderCode},\"status\":\"PAID\"}}",
                Processed = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            await _recruiterRepository.AddPaymentEventAsync(paymentEvent, cancellationToken);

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
