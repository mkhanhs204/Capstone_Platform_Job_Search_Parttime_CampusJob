using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Application.Features.ShiftPairs;

namespace CampusJob.Application.Features.Offers.Queries.GetOfferReminderCandidates;

public sealed record GetOfferReminderCandidatesQuery(int BatchSize = 100, long AfterApplicationId = 0);

public class GetOfferReminderCandidatesHandler(IApplicationRepository applications, IClock clock)
{
    public async Task<Result<OfferReminderScanPage>> HandleAsync(
        GetOfferReminderCandidatesQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.BatchSize is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(query.BatchSize));
        ArgumentOutOfRangeException.ThrowIfNegative(query.AfterApplicationId);
        cancellationToken.ThrowIfCancellationRequested();

        var now = clock.UtcNow;
        // Giờ xuất phát có thể sớm hơn hạn lời mời nhiều hơn khoảng nhắc thường, nên quét rộng hơn.
        var rows = await applications.GetOfferReminderScanRowsAsync(
            now, now + ShiftPairRules.LeaveWindow, query.BatchSize, query.AfterApplicationId, cancellationToken);

        var due = rows
            .Where(row => Due(row, now) is { } reminder &&
                !row.SentEventKeys.Contains(OfferReminderPolicy.BuildEventKey(row.ApplicationId, reminder)))
            .Select(row => new OfferReminderCandidateDto(row.ApplicationId, row.JobSeekerId))
            .ToArray();

        // Phân trang theo mã đã quét, không theo mã đến hạn, để một trang chưa đến mốc không bị quét lặp mãi.
        var nextAfterId = rows.Count < query.BatchSize ? 0 : rows.Max(row => row.ApplicationId);
        return Result<OfferReminderScanPage>.Success(new OfferReminderScanPage(due, nextAfterId));
    }

    private static OfferReminder? Due(OfferReminderScanRow row, DateTime now)
    {
        var (remind, leave) = OfferReminderPolicy.ResolvePairing(row.Pairs ?? []);
        if (!remind) return null;
        var deadline = OfferReminderPolicy.ResolveDeadline(row.OfferedAtUtc, row.OfferExpiresAtUtc, leave);
        return OfferReminderPolicy.GetDue(row.OfferedAtUtc, deadline, now, row.OfferExpiresAtUtc);
    }
}
