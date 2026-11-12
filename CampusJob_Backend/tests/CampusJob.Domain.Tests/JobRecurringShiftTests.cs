using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Domain.Tests;

public class JobRecurringShiftTests
{
    private static readonly DateTime NowUtc = new(2026, 11, 12, 9, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(ApplicationStatus.Confirmed, null, 1, 0)]
    [InlineData(ApplicationStatus.Completed, null, 1, 0)]
    [InlineData(ApplicationStatus.Offered, null, 0, 1)]
    [InlineData(ApplicationStatus.Offered, 1, 0, 1)]
    [InlineData(ApplicationStatus.Offered, 0, 0, 0)]
    [InlineData(ApplicationStatus.Offered, -1, 0, 0)]
    [InlineData(ApplicationStatus.Pending, 1, 0, 0)]
    [InlineData(ApplicationStatus.NoShow, null, 0, 0)]
    public void GetCapacityStats_CountsOnlyConfirmedCompletedAndActiveOffers(
        ApplicationStatus status, int? minutesUntilExpiry, int expectedConfirmed, int expectedOffered)
    {
        var application = new ApplicationEntity
        {
            OfferExpiresAtUtc = minutesUntilExpiry.HasValue ? NowUtc.AddMinutes(minutesUntilExpiry.Value) : null
        };
        application.MoveToTestStatus(status);
        var shift = new JobRecurringShift { Vacancies = 2, Applications = [application] };

        var result = shift.GetCapacityStats(NowUtc);

        Assert.Equal((expectedConfirmed, expectedOffered, 2 - expectedConfirmed - expectedOffered), result);
    }

    [Fact]
    public void GetCapacityStats_ReturnsFullCapacity_WhenApplicationsAreMissing()
    {
        var shift = new JobRecurringShift { Vacancies = 3, Applications = null! };

        Assert.Equal((0, 0, 3), shift.GetCapacityStats(NowUtc));
    }

    [Fact]
    public void GetCapacityStats_ClampsAvailableVacancies_WhenReservationsExceedCapacity()
    {
        var confirmed = new ApplicationEntity();
        confirmed.MoveToTestStatus(ApplicationStatus.Confirmed);
        var offered = new ApplicationEntity { OfferExpiresAtUtc = NowUtc.AddMinutes(1) };
        offered.MoveToTestStatus(ApplicationStatus.Offered);
        var shift = new JobRecurringShift { Vacancies = 1, Applications = [confirmed, offered] };

        Assert.Equal((1, 1, 0), shift.GetCapacityStats(NowUtc));
    }
}
