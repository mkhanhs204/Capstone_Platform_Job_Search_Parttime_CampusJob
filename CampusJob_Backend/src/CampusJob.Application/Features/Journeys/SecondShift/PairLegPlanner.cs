namespace CampusJob.Application.Features.Journeys.SecondShift;

public enum PairStop
{
    FirstJob,
    SecondJob,
    School,
    Home
}

/// <summary>Một chặng phải đi kịp: rời lúc nào, đến trước lúc nào, còn chừa bao nhiêu phút nghỉ.</summary>
public sealed record PairLegSpec(
    string Kind, PairStop From, PairStop To, DateTime DepartLocal, DateTime ArriveByLocal, int RestMinutes)
{
    public int Slack(int travelMin) =>
        (int)Math.Floor((ArriveByLocal - DepartLocal).TotalMinutes) - travelMin - RestMinutes;
}

/// <summary>Các chặng giữa hai ca, có tính lịch bận ở giữa (BR-JNY-19, 40).</summary>
public static class PairLegPlanner
{
    public const string PlaceSchool = "SCHOOL";
    public const string PlaceHome = "HOME";
    public const string PlaceStay = "STAY";

    public const string BetweenKind = "BETWEEN_SHIFTS";
    public const string ToMidStopKind = "TO_MID_STOP";
    public const string FromMidStopKind = "FROM_MID_STOP";

    public static bool IsPlace(string? place) => place is PlaceSchool or PlaceHome or PlaceStay;

    /// <summary>
    /// Danh sách cách đi theo thứ tự ưu tiên; một cách đi được khi mọi chặng của nó đều kịp.
    /// Có lịch bận mà chưa biết đang ở đâu thì không có cách nào.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<PairLegSpec>> Between(
        ShiftOccurrence first,
        ShiftOccurrence second,
        (DateTime Start, DateTime End)? busy,
        string? place,
        int restMinutes)
    {
        PairLegSpec Direct(DateTime depart, DateTime arriveBy, int rest) =>
            new(BetweenKind, PairStop.FirstJob, PairStop.SecondJob, depart, arriveBy, rest);

        if (busy is not { } block)
            return [[Direct(first.EndLocal, second.StartLocal, restMinutes)]];

        if (place == PlaceStay)
        {
            // Đi sau giờ bận, hoặc đi trước giờ bận nếu sau đó vẫn còn đủ giờ nghỉ.
            var after = Direct(block.End, second.StartLocal, restMinutes);
            return block.End.AddMinutes(restMinutes) <= second.StartLocal
                ? [[after], [Direct(first.EndLocal, block.Start, 0)]]
                : [[after]];
        }

        if (place is not (PlaceSchool or PlaceHome))
            return [];

        var stop = place == PlaceSchool ? PairStop.School : PairStop.Home;
        return
        [
            [
                new PairLegSpec(ToMidStopKind, PairStop.FirstJob, stop, first.EndLocal, block.Start, 0),
                new PairLegSpec(FromMidStopKind, stop, PairStop.SecondJob, block.End, second.StartLocal, restMinutes)
            ]
        ];
    }
}
