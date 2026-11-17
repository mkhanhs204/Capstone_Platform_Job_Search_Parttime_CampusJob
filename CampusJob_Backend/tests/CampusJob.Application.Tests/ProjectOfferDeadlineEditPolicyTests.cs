using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;
using CampusJob.Application.Features.Offers;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class ProjectOfferDeadlineEditPolicyTests
{
    private static readonly DateTime Now = new(2026, 11, 15, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Recruitment = Now.AddHours(14);
    private static readonly DateTime Delivery = Now.AddDays(2);
    private static readonly ProjectOfferDeadlineTerms Active = new(Now.AddHours(-1), Now.AddHours(8));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShorteningIntoAnActiveResponseWindowIsAFieldSpecificConflict(bool recruitment)
    {
        var error = Assert.Throws<AppException>(() => Validate(
            recruitment ? Now.AddHours(4) : Recruitment,
            recruitment ? Delivery : Now.AddHours(4), [Active]));
        Assert.Same(recruitment ? ErrorCode.ProjectRecruitmentDeadlineConflictsWithOffer :
            ErrorCode.ProjectDeliveryDeadlineConflictsWithOffer, error.ErrorCode);
        Assert.Equal(ErrorType.Conflict, error.ErrorCode.Type);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(30)]
    public void EqualOrLaterBoundariesDoNotExtendStoredOfferTerms(int hours)
    {
        Validate(Now.AddHours(hours), Now.AddHours(hours), [Active]);
        var item = new CampusJob.Domain.Entities.Application
        {
            Job = new Job { JobType = JobType.ProjectDeadline, ExpiredAtUtc = Now.AddHours(hours), Deadline = Now.AddHours(hours) },
            OfferedAtUtc = Active.OfferedAtUtc, OfferExpiresAtUtc = Active.ExpiresAtUtc
        };
        item.MoveToTestStatus(ApplicationStatus.Offered);
        var response = OfferDeadlinePolicy.Evaluate(item, Now);
        Assert.True(response.CanRespond);
        Assert.Equal(Active.ExpiresAtUtc, response.EffectiveDeadlineUtc);
        Assert.True(OfferDeadlinePolicy.Evaluate(item, Active.ExpiresAtUtc!.Value).IsExpired);
    }

    [Fact]
    public void EveryOfferIsCheckedRegardlessOfOrder()
    {
        var earlier = new ProjectOfferDeadlineTerms(Now.AddHours(-1), Now.AddHours(2));
        var error = Assert.Throws<AppException>(() => Validate(Now.AddHours(4), Delivery, [earlier, Active]));
        Assert.Same(ErrorCode.ProjectRecruitmentDeadlineConflictsWithOffer, error.ErrorCode);
    }

    [Fact]
    public void ElapsedOffersDoNotBlockAnEdit()
        => Validate(Now.AddHours(1), Now.AddHours(2), [new(Now.AddHours(-2), Now)]);

    [Theory]
    [InlineData(0)] // Missing offered timestamp.
    [InlineData(1)] // Missing response timestamp.
    [InlineData(2)] // More than twelve hours promised.
    [InlineData(3)] // Offered in the future.
    public void MalformedPendingTermsAreNotSilentlyRepaired(int kind)
    {
        var invalid = kind switch
        {
            0 => new ProjectOfferDeadlineTerms(null, Now.AddHours(8)),
            1 => new ProjectOfferDeadlineTerms(Now, null),
            2 => new ProjectOfferDeadlineTerms(Now, Now.AddHours(13)),
            _ => new ProjectOfferDeadlineTerms(Now.AddHours(1), Now.AddHours(8))
        };
        var error = Assert.Throws<AppException>(() => Validate(Recruitment.AddHours(1), Delivery, [invalid]));
        Assert.Same(ErrorCode.OfferTermsInvalid, error.ErrorCode);
    }

    [Fact]
    public void APreviouslyInvalidatingEditRequiresSeparateDataRepair()
    {
        var error = Assert.Throws<AppException>(() => ProjectOfferDeadlineEditPolicy.Validate(
            Now.AddHours(4), Delivery, Recruitment, Delivery, [Active], Now));
        Assert.Same(ErrorCode.OfferTermsInvalid, error.ErrorCode);
    }

    [Fact]
    public void UnrelatedEditsDoNotRevalidateOrRepairLegacyRows()
        => ProjectOfferDeadlineEditPolicy.Validate(Recruitment, Delivery, Recruitment, Delivery,
            [new(null, null)], Now);

    [Fact]
    public void NoActiveOffersMeansNoAdditionalConfirmedDeadlineRule()
        => Validate(Now.AddHours(1), Now.AddHours(2), []);

    private static void Validate(DateTime? recruitment, DateTime? delivery, IReadOnlyList<ProjectOfferDeadlineTerms> terms)
        => ProjectOfferDeadlineEditPolicy.Validate(Recruitment, Delivery, recruitment, delivery, terms, Now);
}
