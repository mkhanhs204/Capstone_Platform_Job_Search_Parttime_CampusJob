namespace CampusJob.Application.Features.Packages.Commands.PurchasePackage;

/// <summary>Trang web PayOS chuyển người dùng về khi client không tự gửi ReturnUrl/CancelUrl.</summary>
public sealed class PaymentRedirectOptions
{
    public string WebBaseUrl { get; init; } = "http://localhost:8443";

    public string SuccessUrl => $"{WebBaseUrl.TrimEnd('/')}/r/packages?status=success";

    public string CancelUrl => $"{WebBaseUrl.TrimEnd('/')}/r/packages?status=cancel";
}
