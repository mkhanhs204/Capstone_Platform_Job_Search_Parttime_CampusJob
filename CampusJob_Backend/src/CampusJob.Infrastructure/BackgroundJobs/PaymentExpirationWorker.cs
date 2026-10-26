using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

/// <summary>
/// Background worker tự động hủy các đơn hàng thanh toán đang ở trạng thái Pending quá 30 phút (Trường hợp 3: Timeout / Expired).
/// </summary>
public class PaymentExpirationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PaymentExpirationWorker> _logger;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ExpirationTimeout = TimeSpan.FromMinutes(30);

    public PaymentExpirationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<PaymentExpirationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("PaymentExpirationWorker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ExpirePendingOrdersAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error occurred while expiring pending payment orders.");
            }

            await Task.Delay(CheckInterval, stoppingToken);
        }
    }

    public async Task<int> ExpirePendingOrdersAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var purchaseRepository = scope.ServiceProvider.GetRequiredService<IPackagePurchaseRepository>();
        var paymentGateway = scope.ServiceProvider.GetService<IPaymentGateway>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var cutoffUtc = DateTime.UtcNow.Subtract(ExpirationTimeout);
        var expiredPurchases = await purchaseRepository.GetExpiredPendingPurchasesAsync(cutoffUtc, cancellationToken);

        if (expiredPurchases.Count == 0)
        {
            return 0;
        }

        foreach (var purchase in expiredPurchases)
        {
            if (paymentGateway is not null)
            {
                await paymentGateway.CancelPaymentLinkAsync(
                    purchase.OrderCode,
                    "Expired after 30 minutes without payment",
                    cancellationToken);
            }

            purchase.Status = PaymentStatus.Cancelled;
            await purchaseRepository.UpdateAsync(purchase, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Auto-cancelled {Count} expired pending payment orders.", expiredPurchases.Count);
        return expiredPurchases.Count;
    }
}
