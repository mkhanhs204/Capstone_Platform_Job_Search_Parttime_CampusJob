using CampusJob.Application.Features.Offers;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class OfferDeadlinePolicyTests
{
    private static readonly DateTime OfferedAt = new(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(-1, true, false)]
    [InlineData(0, false, true)]
    [InlineData(1, false, true)]
    public void TwelveHourDeadlineIsStrictAndReadDoesNotMutate(long ticks, bool canRespond, bool expired)
    {
        var item = Item();
        var updatedAt = item.UpdatedAtUtc;
        var window = OfferDeadlinePolicy.Evaluate(item, OfferedAt.AddHours(12).AddTicks(ticks));
        Assert.True(window.HasValidOfferTerms);
        Assert.Equal(OfferedAt.AddHours(12), window.EffectiveDeadlineUtc);
        Assert.Equal(canRespond, window.CanRespond);
        Assert.Equal(expired, window.IsExpired);
        Assert.Equal(ApplicationStatus.Offered, item.Status);
        Assert.Equal(updatedAt, item.UpdatedAtUtc);
        Assert.Null(item.RespondedAtUtc);
        Assert.Empty(item.DomainEvents);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void EarlierVietnamShiftStartCapsResponsePeriod(long ticks, bool canRespond)
    {
        var item = Item();
        item.JobTimeSlot.WorkDate = new(2026, 11, 3);
        item.JobTimeSlot.StartTime = TimeSpan.FromHours(15); // 08:00 UTC, before offered_at + 12h.
        item.JobTimeSlot.EndTime = TimeSpan.FromHours(18);
        item.OfferExpiresAtUtc = OfferedAt.AddHours(8);
        var window = OfferDeadlinePolicy.Evaluate(item, OfferedAt.AddHours(8).AddTicks(ticks));
        Assert.True(window.HasValidOfferTerms);
        Assert.Equal(OfferedAt.AddHours(8), window.EffectiveDeadlineUtc);
        Assert.Equal(canRespond, window.CanRespond);
    }

    [Fact]
    public void RespectsShorterStoredDeadlineAndDoesNotActivateFutureOffer()
    {
        var item = Item();
        item.OfferExpiresAtUtc = OfferedAt.AddHours(1);
        Assert.True(OfferDeadlinePolicy.Evaluate(item, OfferedAt.AddHours(1)).IsExpired);
        var future = OfferDeadlinePolicy.Evaluate(item, OfferedAt.AddTicks(-1));
        Assert.True(future.HasValidOfferTerms);
        Assert.False(future.CanRespond);
        Assert.False(future.IsExpired);
    }

    [Theory]
    [InlineData(ApplicationStatus.Pending)]
    [InlineData(ApplicationStatus.Confirmed)]
    [InlineData(ApplicationStatus.Declined)]
    [InlineData(ApplicationStatus.OfferExpired)]
    [InlineData(ApplicationStatus.CancelledConflict)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Completed)]
    [InlineData(ApplicationStatus.NoShow)]
    public void HistoricalOutcomeIsNotRelabelledExpiredAndCannotRespond(ApplicationStatus status)
    {
        var item = Item(status);
        var window = OfferDeadlinePolicy.Evaluate(item, OfferedAt.AddDays(5));
        Assert.True(window.HasValidOfferTerms);
        Assert.False(window.CanRespond);
        Assert.Equal(status == ApplicationStatus.OfferExpired, window.IsExpired);
    }

    [Theory]
    [InlineData("missing-start")]
    [InlineData("missing-expiry")]
    [InlineData("missing-shift")]
    [InlineData("empty-date")]
    [InlineData("negative-time")]
    [InlineData("end-24h")]
    [InlineData("zero-length")]
    [InlineData("overnight")]
    [InlineData("expiry-before-offer")]
    [InlineData("expiry-equals-offer")]
    [InlineData("expiry-over-12h")]
    [InlineData("expiry-over-shift-start")]
    [InlineData("offered-at-shift-start")]
    [InlineData("overflow")]
    public void MalformedTermsStayVisibleButNeverGrantResponseWindow(string scenario)
    {
        var item = Item();
        switch (scenario)
        {
            case "missing-start": item.OfferedAtUtc = null; break;
            case "missing-expiry": item.OfferExpiresAtUtc = null; break;
            case "missing-shift": item.JobTimeSlot = null!; break;
            case "empty-date": item.JobTimeSlot.WorkDate = DateOnly.MinValue; break;
            case "negative-time": item.JobTimeSlot.StartTime = TimeSpan.FromTicks(-1); break;
            case "end-24h": item.JobTimeSlot.EndTime = TimeSpan.FromDays(1); break;
            case "zero-length": item.JobTimeSlot.EndTime = item.JobTimeSlot.StartTime; break;
            case "overnight": item.JobTimeSlot.StartTime = TimeSpan.FromHours(23); break;
            case "expiry-before-offer": item.OfferExpiresAtUtc = OfferedAt.AddTicks(-1); break;
            case "expiry-equals-offer": item.OfferExpiresAtUtc = OfferedAt; break;
            case "expiry-over-12h": item.OfferExpiresAtUtc = OfferedAt.AddHours(12).AddTicks(1); break;
            case "expiry-over-shift-start": item.JobTimeSlot.WorkDate = new(2026, 11, 3); break;
            case "offered-at-shift-start": item.OfferedAtUtc = new(2026, 11, 4, 1, 0, 0, DateTimeKind.Utc); break;
            case "overflow": item.OfferedAtUtc = DateTime.MaxValue.AddHours(-1); item.OfferExpiresAtUtc = DateTime.MaxValue; break;
        }
        var window = OfferDeadlinePolicy.Evaluate(item, OfferedAt.AddMinutes(1));
        Assert.False(window.HasValidOfferTerms);
        Assert.Null(window.EffectiveDeadlineUtc);
        Assert.False(window.CanRespond);
        Assert.False(window.IsExpired);
    }

    [Fact]
    public void ExplicitExpiredStateRemainsExpiredEvenWithMissingLegacyTerms()
    {
        var item = Item(ApplicationStatus.OfferExpired);
        item.OfferedAtUtc = null;
        var window = OfferDeadlinePolicy.Evaluate(item, OfferedAt);
        Assert.True(window.IsExpired);
        Assert.False(window.HasValidOfferTerms);
        Assert.False(window.CanRespond);
    }

    [Fact]
    public void NormalizesDatabaseUnspecifiedUtcWithoutUsingMachineTimezone()
    {
        var item = Item();
        item.OfferedAtUtc = DateTime.SpecifyKind(item.OfferedAtUtc!.Value, DateTimeKind.Unspecified);
        item.OfferExpiresAtUtc = DateTime.SpecifyKind(item.OfferExpiresAtUtc!.Value, DateTimeKind.Unspecified);
        var window = OfferDeadlinePolicy.Evaluate(item, OfferedAt.AddHours(1));
        Assert.Equal(DateTimeKind.Utc, window.EffectiveDeadlineUtc!.Value.Kind);
        Assert.Equal(OfferedAt.AddHours(12), window.EffectiveDeadlineUtc);
        Assert.True(window.CanRespond);
    }

    private static JobApplication Item(ApplicationStatus status = ApplicationStatus.Offered)
    {
        var item = new JobApplication
        {
            OfferedAtUtc = OfferedAt, OfferExpiresAtUtc = OfferedAt.AddHours(12),
            JobTimeSlot = new JobTimeSlot { WorkDate = new(2026, 11, 4), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12) }
        };
        item.MoveToTestStatus(status);
        return item;
    }
}
