using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Journeys.SecondShift;

public sealed record ShiftOccurrence(DateOnly WorkDate, DateTime StartLocal, DateTime EndLocal);

/// <summary>Luật ghép hai ca trong một ngày (BR-JNY-17..22). Mọi giờ là giờ Việt Nam.</summary>
public static class SecondShiftRules
{
    public const int MaxShiftsPerDay = 2;
    public const int MaxSuggestions = 5;
    public const double SearchRadiusKm = 10;

    private static readonly TimeSpan HomeByNextDayUntil = TimeSpan.FromHours(6);

    public static bool IsAllowedRest(int minutes) => minutes is 0 or 15 or 30 or 60;

    public static ShiftOccurrence ToOccurrence(DateOnly workDate, TimeSpan start, TimeSpan end)
    {
        var (startLocal, endLocal) = ShiftTimeRules.GetLocalShiftInterval(workDate, start, end);
        return new ShiftOccurrence(workDate, startLocal, endLocal);
    }

    /// <summary>Cùng ngày bắt đầu và ca 2 vào sau khi ca 1 tan.</summary>
    public static bool IsAfterFirst(ShiftOccurrence first, ShiftOccurrence second) =>
        first.WorkDate == second.WorkDate && second.StartLocal >= first.EndLocal;

    /// <summary>Dư = giờ vào ca 2 − giờ tan ca 1 − đi − nghỉ. Âm là không đủ.</summary>
    public static int DirectSlackMinutes(ShiftOccurrence first, ShiftOccurrence second, int travelMin, int restMin) =>
        (int)Math.Floor((second.StartLocal - first.EndLocal).TotalMinutes) - travelMin - restMin;

    /// <summary>Từ 00:00 đến hết 06:00 là ngày hôm sau.</summary>
    public static DateTime ResolveHomeBy(DateOnly workDate, TimeSpan homeBy) =>
        (homeBy <= HomeByNextDayUntil ? workDate.AddDays(1) : workDate)
            .ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified)
            .Add(homeBy);
}
