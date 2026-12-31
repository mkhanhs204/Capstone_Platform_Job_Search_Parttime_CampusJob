namespace CampusJob.Application.Features.Offers.DTOs;

public sealed record OfferReminderScanRow(
    long ApplicationId,
    string JobSeekerId,
    DateTime OfferedAtUtc,
    DateTime OfferExpiresAtUtc,
    IReadOnlyList<string> SentEventKeys,
    IReadOnlyList<ReminderPair>? Pairs = null);

public sealed record OfferReminderCandidateDto(long ApplicationId, string JobSeekerId);

/// <param name="NextAfterId">Mã đơn lớn nhất đã quét; bằng 0 khi đã hết.</param>
public sealed record OfferReminderScanPage(IReadOnlyList<OfferReminderCandidateDto> Due, long NextAfterId);
