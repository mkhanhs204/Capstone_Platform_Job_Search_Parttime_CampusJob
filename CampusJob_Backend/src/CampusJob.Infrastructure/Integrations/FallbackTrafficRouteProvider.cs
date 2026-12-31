using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Infrastructure.Integrations;

/// <summary>
/// Ưu tiên dự báo giao thông; khi không lấy được thì dùng đường dự phòng và giữ lại lý do.
/// </summary>
public sealed class FallbackTrafficRouteProvider(ITrafficRouteProvider primary, ITrafficRouteProvider secondary)
    : ITrafficRouteProvider
{
    public async Task<TrafficRouteResult> GetRoutesAsync(
        TrafficRouteRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await primary.GetRoutesAsync(request, cancellationToken).ConfigureAwait(false);

        // Đường dự phòng không tính theo giờ nên không trả lời được "phải rời lúc mấy giờ".
        if (result.Status != TrafficRouteStatus.Unavailable || request.ArriveAt.HasValue)
            return result;

        var fallback = await secondary.GetRoutesAsync(request, cancellationToken).ConfigureAwait(false);
        return fallback with { FallbackReason = result.FallbackReason };
    }
}
