using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Infrastructure.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

/// <summary>
/// Đồng bộ trạng thái hủy và hủy đơn chờ quá hạn. Đơn đã thanh toán tại PayOS
/// chờ webhook đã xác minh để cập nhật giao dịch và cộng lượt đăng.
/// </summary>
public class PaymentExpirationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PaymentExpirationWorker> _logger;
    private readonly ISystemAudit? _audit;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ExpirationTimeout = TimeSpan.FromMinutes(5);

    public PaymentExpirationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<PaymentExpirationWorker> logger, ISystemAudit? audit = null)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _audit = audit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("PaymentExpirationWorker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await AuditJob.RunAsync(_audit, nameof(PaymentExpirationWorker), async () => await SyncAndExpirePendingOrdersAsync(stoppingToken), stoppingToken, recordEmptyRuns: false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error occurred while syncing and expiring pending payment orders.");
            }

            await Task.Delay(CheckInterval, stoppingToken);
        }
    }

    public async Task<int> SyncAndExpirePendingOrdersAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var purchaseRepository = scope.ServiceProvider.GetRequiredService<IPackagePurchaseRepository>();
        var paymentGateway = scope.ServiceProvider.GetService<IPaymentGateway>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var pendingPurchases = await purchaseRepository.GetPendingPurchasesAsync(cancellationToken);
        if (pendingPurchases.Count == 0)
        {
            return 0;
        }

        var cutoffUtc = DateTime.UtcNow.Subtract(ExpirationTimeout);
        var updatedCount = 0;

        foreach (var purchase in pendingPurchases)
        {
            if (paymentGateway is not null)
            {
                var providerStatus = await paymentGateway.GetPaymentLinkStatusAsync(purchase.OrderCode, cancellationToken);
                if (providerStatus is not null)
                {
                    if (string.Equals(providerStatus.Status, "PAID", StringComparison.OrdinalIgnoreCase))
                    {
                        // Paid orders must also be protected from the timeout cancellation below.
                        continue;
                    }

                    if (string.Equals(providerStatus.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(providerStatus.Status, "EXPIRED", StringComparison.OrdinalIgnoreCase))
                    {
                        purchase.Status = PaymentStatus.Cancelled;
                        await purchaseRepository.UpdateAsync(purchase, cancellationToken);
                        await unitOfWork.SaveChangesAsync(cancellationToken);
                        _logger.LogInformation("Synced CANCELLED status for OrderCode={OrderCode} from PayOS.", purchase.OrderCode);
                        updatedCount++;
                        continue;
                    }
                }
            }

            if (purchase.PurchasedAtUtc <= cutoffUtc)
            {
                if (paymentGateway is not null)
                {
                    await paymentGateway.CancelPaymentLinkAsync(
                        purchase.OrderCode,
                        "Expired after 5 minutes without payment",
                        cancellationToken);
                }

                purchase.Status = PaymentStatus.Cancelled;
                await purchaseRepository.UpdateAsync(purchase, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                _logger.LogInformation("Auto-cancelled expired pending OrderCode={OrderCode}.", purchase.OrderCode);
                updatedCount++;
            }
        }

        return updatedCount;
    }
}
