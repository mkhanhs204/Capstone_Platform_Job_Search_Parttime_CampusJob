using CampusJob.Application.Features.Offers;
using Xunit;

namespace CampusJob.Application.Tests;

public class OfferReminderPolicyTests
{
    // Giờ trong bảng là giờ Việt Nam; "+1 05:00" là 05:00 ngày hôm sau.
    private static DateTime Utc(string value)
    {
        var nextDay = value.StartsWith("+1 ", StringComparison.Ordinal);
        var time = TimeSpan.Parse(nextDay ? value[3..] : value);
        var local = new DateTime(2026, 12, 29).AddDays(nextDay ? 1 : 0) + time;
        return DateTime.SpecifyKind(local.AddHours(-7), DateTimeKind.Utc);
    }

    [Theory]
    [InlineData("17:00", "+1 05:00", "21:29", null)]
    [InlineData("17:00", "+1 05:00", "21:30", OfferReminderMark.Evening)]
    [InlineData("17:00", "+1 05:00", "+1 04:44", OfferReminderMark.Evening)]
    [InlineData("17:00", "+1 05:00", "+1 04:45", OfferReminderMark.BeforeDeadline)]
    [InlineData("17:00", "+1 05:00", "+1 05:00", null)]
    [InlineData("09:00", "18:00", "17:45", OfferReminderMark.BeforeDeadline)]
    [InlineData("17:46", "18:00", "17:50", null)]
    [InlineData("17:45", "18:00", "17:45", OfferReminderMark.BeforeDeadline)]
    [InlineData("21:40", "+1 04:00", "22:00", null)]
    [InlineData("12:00", "22:00", "21:30", OfferReminderMark.Evening)]
    [InlineData("12:00", "21:59", "21:30", null)]
    [InlineData("20:00", "+1 06:00", "21:30", OfferReminderMark.Evening)]
    [InlineData("20:00", "+1 06:01", "21:30", null)]
    public void PicksTheMarkThatIsDue(string offered, string deadline, string now, OfferReminderMark? expected)
    {
        var reminder = OfferReminderPolicy.GetDue(Utc(offered), Utc(deadline), Utc(now));
        Assert.Equal(expected, reminder?.Mark);
        if (reminder is not null)
        {
            Assert.Equal(Utc(deadline), reminder.DeadlineUtc);
            Assert.True(reminder.DeadlineUtc - reminder.DueAtUtc <= OfferReminderPolicy.MaximumLead);
        }
    }

    [Fact]
    public void EventKeyCarriesTheDeadlineAndMarkAndFitsTheColumn()
    {
        var deadline = Utc("18:00");
        var key = OfferReminderPolicy.BuildEventKey(long.MaxValue,
            new OfferReminder(OfferReminderMark.BeforeDeadline, deadline.AddMinutes(-15), deadline));
        Assert.Equal($"OFFER_REMINDER:{long.MaxValue}:202612291100:T15", key);
        Assert.True(key.Length < 160);
    }
}
