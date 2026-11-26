using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;

namespace CampusJob.Application.Features.Payments.Commands.ProcessWebhook;

public class ProcessWebhookHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEmailSender? _emailSender;
    private readonly IUserRepository? _userRepository;
    private readonly ISystemAudit? _audit;

    public ProcessWebhookHandler(
        IPackagePurchaseRepository purchaseRepository,
        IRecruiterRepository recruiterRepository,
        IPaymentGateway paymentGateway,
        IUnitOfWork unitOfWork,
        IEmailSender? emailSender = null,
        IUserRepository? userRepository = null,
        ISystemAudit? audit = null)
    {
        _purchaseRepository = purchaseRepository;
        _recruiterRepository = recruiterRepository;
        _paymentGateway = paymentGateway;
        _unitOfWork = unitOfWork;
        _emailSender = emailSender;
        _userRepository = userRepository;
        _audit = audit;
    }

    public async Task<Result<bool>> HandleAsync(
        ProcessWebhookCommand command,
        CancellationToken cancellationToken = default)
    {
        await RecordAsync("PAYMENT_WEBHOOK_RECEIVED", "received", command);
        if (!string.IsNullOrEmpty(command.Signature) && !string.IsNullOrEmpty(command.Payload))
        {
            var isValidSignature = await _paymentGateway.VerifyWebhookDataAsync(command.Payload, command.Signature);
            if (!isValidSignature)
            {
                await RecordAsync("PAYMENT_WEBHOOK_REJECTED", "invalid_signature", command, level: SystemLogLevel.Warning);
                throw new AppException(ErrorCode.InvalidPaymentWebhookSignature);
            }
        }

        var purchase = await _purchaseRepository.GetByOrderCodeAsync(command.OrderCode, cancellationToken);
        if (purchase is null)
        {
            await RecordAsync("PAYMENT_WEBHOOK_REJECTED", "order_not_found", command, level: SystemLogLevel.Warning);
            throw new AppException(ErrorCode.PaymentOrderNotFound);
        }

        // Case 4: Idempotency check (BR-06)
        if (!string.IsNullOrWhiteSpace(command.ProviderEventId))
        {
            var existingEvent = await _recruiterRepository.GetPaymentEventByProviderIdAsync(command.ProviderEventId, cancellationToken);
            if (existingEvent != null && existingEvent.Processed)
            {
                await RecordAsync("PAYMENT_WEBHOOK_DUPLICATE", "already_processed", command, purchase.Id);
                return Result<bool>.Success(true);
            }
        }

        if (purchase.Status == PaymentStatus.Paid)
        {
            await RecordAsync("PAYMENT_WEBHOOK_DUPLICATE", "already_paid", command, purchase.Id);
            return Result<bool>.Success(true);
        }

        // Case 9: Payment received after order was already cancelled
        if (purchase.Status == PaymentStatus.Cancelled)
        {
            await RecordAsync("PAYMENT_WEBHOOK_REJECTED", "order_cancelled", command, purchase.Id, SystemLogLevel.Warning);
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
            await RecordAsync("PAYMENT_WEBHOOK_PROCESSED", "payment_failed", command, purchase.Id);
            return Result<bool>.Success(false);
        }

        // Case 6: Verify transferred amount matches package price
        if (command.AmountPaid.HasValue && command.AmountPaid.Value < purchase.PricePaid)
        {
            await RecordAsync("PAYMENT_WEBHOOK_REJECTED", "amount_mismatch", command, purchase.Id, SystemLogLevel.Warning);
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

            await RecordAsync("PAYMENT_WEBHOOK_PROCESSED", "paid_and_quota_committed", command, purchase.Id,
                extra: new { normalPostsAdded = normalLimit, urgentPostsAdded = urgentLimit });

            // Gửi email hóa đơn thanh toán cho người mua sau khi giao dịch thành công
            await TrySendPaymentBillEmailAsync(
                purchase,
                recruiterQuota,
                normalLimit,
                urgentLimit,
                command.AmountPaid ?? purchase.PricePaid,
                command.ProviderEventId,
                cancellationToken);

            return Result<bool>.Success(true);
        }
        catch (AppException ex) when (ex.ErrorCode == ErrorCode.ConcurrencyConflict)
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            await RecordAsync("PAYMENT_WEBHOOK_DUPLICATE", "already_processed_concurrent", command, purchase.Id);
            return Result<bool>.Success(true);
        }
        catch (Exception exception)
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(command.ProviderEventId))
            {
                var committedEvent = await _recruiterRepository.GetPaymentEventByProviderIdAsync(command.ProviderEventId, cancellationToken);
                if (committedEvent is not null && committedEvent.Processed)
                {
                    await RecordAsync("PAYMENT_WEBHOOK_DUPLICATE", "already_processed_concurrent", command, purchase.Id);
                    return Result<bool>.Success(true);
                }
            }

            await RecordAsync("PAYMENT_WEBHOOK_FAILED", "rolled_back", command, purchase.Id, SystemLogLevel.Error, exception: exception);
            throw;
        }
    }

    private Task RecordAsync(string type, string outcome, ProcessWebhookCommand command, long? transactionId = null,
        SystemLogLevel level = SystemLogLevel.Information, object? extra = null, Exception? exception = null) =>
        _audit?.WriteAsync(AuditLog.Create(type, type switch
            {
                "PAYMENT_WEBHOOK_RECEIVED" => "Nhận thông báo thanh toán PayOS.",
                "PAYMENT_WEBHOOK_DUPLICATE" => "Bỏ qua thông báo PayOS trùng hoặc đã được xử lý.",
                "PAYMENT_WEBHOOK_PROCESSED" => outcome == "payment_failed" ? "Ghi nhận kết quả thanh toán thất bại." : "Xác nhận thanh toán và hoàn tất cộng lượt đăng.",
                "PAYMENT_WEBHOOK_REJECTED" => "Từ chối xử lý thông báo thanh toán PayOS.",
                "PAYMENT_WEBHOOK_FAILED" => "Đã hoàn tác giao dịch thanh toán do lỗi xử lý.",
                _ => "Ghi nhận xử lý thông báo thanh toán PayOS."
            },
            new { service = "PayOS", transactionId, command.OrderCode, command.ProviderEventId, outcome, extra },
            SystemLogCategory.System, level, exception,
            (AuditLog.Current ?? new()) with { ActorId = null, ActorName = null }), CancellationToken.None) ?? Task.CompletedTask;

    private async Task TrySendPaymentBillEmailAsync(
        RecruiterPackagePurchase purchase,
        RecruiterQuota recruiterQuota,
        int normalPostsAdded,
        int urgentPostsAdded,
        decimal amountPaid,
        string? transactionReference,
        CancellationToken cancellationToken)
    {
        if (_emailSender is null)
        {
            return;
        }

        try
        {
            var user = purchase.Recruiter?.User;
            if (user is null && _userRepository is not null && !string.IsNullOrWhiteSpace(purchase.RecruiterId))
            {
                user = await _userRepository.GetByIdWithRoleAsync(purchase.RecruiterId, cancellationToken);
            }

            var recipientEmail = user?.Email;
            if (string.IsNullOrWhiteSpace(recipientEmail))
            {
                return;
            }

            var recipientName = !string.IsNullOrWhiteSpace(user?.FullName)
                ? user.FullName
                : (!string.IsNullOrWhiteSpace(purchase.Recruiter?.CompanyName)
                    ? purchase.Recruiter.CompanyName
                    : user?.Username);

            var bill = new PaymentBillEmailModel(
                ToEmail: recipientEmail.Trim(),
                RecipientName: recipientName,
                CompanyName: purchase.Recruiter?.CompanyName,
                OrderCode: purchase.OrderCode,
                PackageName: purchase.Package?.Name ?? $"Gói dịch vụ #{purchase.PackageId}",
                AmountPaid: amountPaid,
                NormalPostsAdded: normalPostsAdded,
                UrgentPostsAdded: urgentPostsAdded,
                TotalNormalPostsRemaining: recruiterQuota.NormalPostsRemaining,
                TotalUrgentPostsRemaining: recruiterQuota.UrgentPostsRemaining,
                PaidAtUtc: DateTime.UtcNow,
                TransactionReference: transactionReference
            );

            await _emailSender.SendPaymentBillEmailAsync(bill, cancellationToken);
        }
        catch
        {
            // Không làm gián đoạn hoặc rollback giao dịch thanh toán đã thành công nếu gửi email hóa đơn gặp sự cố.
        }
    }
}
