using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Journeys;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.EvaluateJourney;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using Xunit;

namespace CampusJob.Application.Tests;

public sealed partial class JourneyEvaluationMilestone3Tests
{
    private static readonly GeometryFactory GeoFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
    // 2026-11-25 là Thứ Tư (ISO day = 3 -> T4); mốc hiện tại là Chủ Nhật 2026-11-22 để cả tuần T2..CN đều còn hạn nhận đơn
    private static readonly DateOnly TargetWednesday = new(2026, 11, 25);
    private static readonly DateTime FixedNowUtc = new(2026, 11, 22, 9, 0, 0, DateTimeKind.Utc);
    private static readonly JourneyOriginInputDto VnuOrigin = new(21.0381, 105.7826, "ĐHQGHN - Cổng Xuân Thủy");

    [Fact]
    public async Task Case1_OnTimeWithBuffer_HonestSingleBaselineDuration_NoFakeRange()
    {
        // Rời trường 17:15, thời lượng 15 phút (TrackAsia Baseline duy nhất) -> đến 17:30.
        // Ca 18:00-22:00, dự phòng 10 phút -> hạn đến 17:50 -> ĐỦ DỰ PHÒNG, chờ 30 phút.
        var job = BuildSpecificShiftJob(
            id: 101,
            title: "Phục vụ ca tối Xuân Thủy",
            lat: 21.0368,
            lng: 105.7832,
            slots: [(501, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]);

        var provider = new StubRouteProvider((_, dests, _, _) =>
            dests.Select(_ => RouteLegEstimate.BaselineOk(15, 4200, "trackasia", FixedNowUtc)).ToArray());

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([job]), provider, new StubClock(FixedNowUtc));
        var res = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(101)],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        Assert.True(res.IsSuccess);
        var payload = res.Value!;
        Assert.Equal(JourneyShiftEvaluator.BaselineDisclaimer, payload.EstimateDisclaimer);
        Assert.Equal("moto", payload.TravelMode);

        var item = Assert.Single(payload.Results);
        Assert.Equal(JourneyVerdictCodes.OnTimeWithBuffer, item.SummaryVerdict);
        Assert.NotNull(item.OutboundLeg);
        Assert.Equal(15, item.OutboundLeg!.DurationMin);
        // BR-JMAP-07: KHÔNG tự nhân hệ số bịa khoảng [low, high] giả khi TrackAsia trả 1 con số Baseline
        Assert.Equal(15, item.OutboundLeg.DurationLowMin);
        Assert.Equal(15, item.OutboundLeg.DurationHighMin);
        Assert.Equal(4200, item.OutboundLeg.DistanceMeters);
        Assert.Equal("Baseline", item.OutboundLeg.Basis);

        var occ = Assert.Single(item.Occurrences);
        Assert.Equal(JourneyVerdictCodes.OnTimeWithBuffer, occ.Verdict);
        Assert.Equal("2026-11-25T17:30", occ.ExpectedArrivalLocal);
        Assert.Equal("2026-11-25T17:50", occ.DesiredArrivalLocal);
        Assert.Equal("2026-11-25T18:00", occ.ShiftStartLocal);
        Assert.Equal(30, occ.WaitMinutes);
        Assert.Equal(20, occ.BufferSlackMinutes);
        Assert.Null(occ.LateMinutes);
        Assert.Contains("trước ca 30 phút", occ.ReasonText);
        Assert.Contains("đủ 10 phút dự phòng", occ.ReasonText);
        Assert.NotNull(occ.WaitNote);
    }

    [Fact]
    public async Task Case2_ShortBuffer_ArrivesBeforeShiftStartButInsideBuffer_MustNotReportLate()
    {
        // Rời 17:15, đi 40 phút -> đến 17:55 (trước giờ vào ca 18:00 nhưng sau hạn dự phòng 17:50).
        // Phải phân loại SHORT_BUFFER (cảnh báo vàng), KHÔNG BAO GIỜ báo LATE hay "Trễ ca".
        var job = BuildSpecificShiftJob(
            id: 102,
            title: "Thu ngân Chùa Bộc",
            lat: 21.0091,
            lng: 105.8286,
            slots: [(502, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]);

        var provider = new StubRouteProvider((_, dests, _, _) =>
            dests.Select(_ => RouteLegEstimate.BaselineOk(40, 7200, "trackasia", FixedNowUtc)).ToArray());

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([job]), provider, new StubClock(FixedNowUtc));
        var res = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(102)],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        var item = Assert.Single(res.Value!.Results);
        Assert.Equal(JourneyVerdictCodes.ShortBuffer, item.SummaryVerdict);
        Assert.NotEqual(JourneyVerdictCodes.Late, item.SummaryVerdict);

        var occ = Assert.Single(item.Occurrences);
        Assert.Equal(JourneyVerdictCodes.ShortBuffer, occ.Verdict);
        Assert.Equal("2026-11-25T17:55", occ.ExpectedArrivalLocal);
        Assert.Equal(5, occ.WaitMinutes);
        Assert.Equal(-5, occ.BufferSlackMinutes);
        Assert.Null(occ.LateMinutes);
        Assert.Contains("trước ca 5 phút", occ.ReasonText);
        Assert.Contains("chưa đủ 10 phút dự phòng", occ.ReasonText);
        Assert.DoesNotContain("trễ", occ.ReasonText, StringComparison.OrdinalIgnoreCase);

        // Kiểm tra biên chính xác: đến ĐÚNG 18:00 (đi 45 phút) vẫn là SHORT_BUFFER (arrival <= shiftStart), không phải LATE!
        var exactBoundaryOcc = JourneyShiftEvaluator.EvaluateSingleOccurrence(
            "slot:502", "Ca tối", TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2,
            new TimeSpan(17, 15, 0), 10, RouteLegEstimate.BaselineOk(45, 7200, "trackasia", FixedNowUtc));
        Assert.Equal(JourneyVerdictCodes.ShortBuffer, exactBoundaryOcc.Verdict);
        Assert.Equal(0, exactBoundaryOcc.WaitMinutes);
        Assert.Null(exactBoundaryOcc.LateMinutes);
    }

    [Fact]
    public async Task Case3_Late_ArrivesAfterShiftStart_ReportsExactLateMinutes()
    {
        // Rời 17:15, đi 46 phút -> đến 18:01 (sau giờ vào ca 18:00 đúng 1 phút) -> LATE.
        var job = BuildSpecificShiftJob(
            id: 103,
            title: "Pha chế ca tối",
            lat: 21.0051,
            lng: 105.8433,
            slots: [(503, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 1)]);

        var provider = new StubRouteProvider((_, dests, _, _) =>
            dests.Select(_ => RouteLegEstimate.BaselineOk(46, 9500, "trackasia", FixedNowUtc)).ToArray());

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([job]), provider, new StubClock(FixedNowUtc));
        var res = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(103)],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        var item = Assert.Single(res.Value!.Results);
        Assert.Equal(JourneyVerdictCodes.Late, item.SummaryVerdict);

        var occ = Assert.Single(item.Occurrences);
        Assert.Equal(JourneyVerdictCodes.Late, occ.Verdict);
        Assert.Equal("2026-11-25T18:01", occ.ExpectedArrivalLocal);
        Assert.Equal(1, occ.LateMinutes);
        Assert.Null(occ.WaitMinutes);
        Assert.Contains("sau giờ bắt đầu ca 1 phút", occ.ReasonText);

        // Kiểm tra thêm: AT_RISK_LATE chỉ kích hoạt khi nguồn dữ liệu tương lai trả khoảng thực lowMin < highMin vắt qua shiftStart
        var forecastLeg = new RouteLegEstimate(
            Status: RouteLegStatus.Ok,
            DurationMin: 45,
            DurationLowMin: 40,
            DurationHighMin: 50,
            DistanceMeters: 9500,
            Basis: RouteEstimateBasis.Forecast,
            Provider: "forecast-future",
            CalculatedAtUtc: FixedNowUtc);
        var atRiskOcc = JourneyShiftEvaluator.EvaluateSingleOccurrence(
            "slot:503", "Ca tối", TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 1,
            new TimeSpan(17, 15, 0), 10, forecastLeg);
        Assert.Equal(JourneyVerdictCodes.AtRiskLate, atRiskOcc.Verdict);
    }

    [Fact]
    public async Task Case4_NoRoute_NeverFallsBackToHaversineDivision()
    {
        var job = BuildSpecificShiftJob(
            id: 104,
            title: "Trợ giảng khu không có đường xe máy",
            lat: 21.0285,
            lng: 105.8542,
            slots: [(504, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]);

        var provider = new StubRouteProvider((_, dests, _, _) =>
            dests.Select(_ => RouteLegEstimate.NoRoute("trackasia", FixedNowUtc)).ToArray());

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([job]), provider, new StubClock(FixedNowUtc));
        var res = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(104)],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "walk",
            BufferMinutes: 10));

        var item = Assert.Single(res.Value!.Results);
        Assert.Equal(JourneyVerdictCodes.NoRoute, item.SummaryVerdict);
        Assert.NotNull(item.OutboundLeg);
        Assert.Equal(JourneyVerdictCodes.NoRoute, item.OutboundLeg!.Status);
        Assert.Null(item.OutboundLeg.DurationMin);
        Assert.Null(item.OutboundLeg.DistanceMeters);

        var occ = Assert.Single(item.Occurrences);
        Assert.Equal(JourneyVerdictCodes.NoRoute, occ.Verdict);
        Assert.Null(occ.ExpectedArrivalLocal);
        Assert.Null(occ.WaitMinutes);
        Assert.Contains("Không tìm được tuyến phù hợp", occ.ReasonText);
    }

    [Fact]
    public async Task Case5_RouteUnavailable_OnTimeoutOrNetworkFailure_DistinctFromNoRouteAndLimitReached()
    {
        var job = BuildSpecificShiftJob(
            id: 105,
            title: "Phục vụ Cầu Giấy",
            lat: 21.0368,
            lng: 105.7832,
            slots: [(505, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]);

        var provider = new StubRouteProvider((_, dests, _, _) =>
            dests.Select(_ => RouteLegEstimate.Unavailable("trackasia", FixedNowUtc, "Hết thời gian chờ khi tính thời gian di chuyển.")).ToArray());

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([job]), provider, new StubClock(FixedNowUtc));
        var res = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(105)],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        var item = Assert.Single(res.Value!.Results);
        Assert.Equal(JourneyVerdictCodes.RouteUnavailable, item.SummaryVerdict);
        Assert.NotEqual(JourneyVerdictCodes.NoRoute, item.SummaryVerdict);
        Assert.NotEqual(JourneyVerdictCodes.NotEvaluatedLimitReached, item.SummaryVerdict);
        Assert.Null(item.OutboundLeg!.DurationMin);

        var occ = Assert.Single(item.Occurrences);
        Assert.Equal(JourneyVerdictCodes.RouteUnavailable, occ.Verdict);
        Assert.Contains("Hết thời gian chờ", occ.ReasonText);
    }

    [Fact]
    public async Task Case6_Exceeding40UniqueMatrixElements_DeduplicatesCoordinatesFirstAndMarksOverflowNotEvaluatedLimitReached()
    {
        // Tạo 48 tin tuyển dụng:
        // - 8 tin đầu chia thành 4 cặp cùng tòa nhà (trùng tọa độ -> chỉ tiêu tốn 4 phần tử ma trận sau khử trùng!)
        // - 40 tin tiếp theo ở 40 tọa độ khác nhau (tổng cộng 44 địa điểm duy nhất).
        // Trần MaxUniqueMatrixElements = 40:
        // => 44 tin đầu (thuộc 40 địa điểm duy nhất đầu tiên) phải được tính bình thường;
        // => 4 tin cuối (địa điểm duy nhất #41..#44) phải nhận NOT_EVALUATED_LIMIT_REACHED (tách biệt ROUTE_UNAVAILABLE).
        var jobs = new List<Job>();
        var jobId = 1000L;

        // 4 cặp tin trùng tọa độ = 8 tin, 4 locationKey duy nhất
        for (var pair = 0; pair < 4; pair++)
        {
            var lat = 21.0100 + pair * 0.0020;
            var lng = 105.7800 + pair * 0.0020;
            for (var copy = 0; copy < 2; copy++)
            {
                jobs.Add(BuildSpecificShiftJob(
                    id: jobId,
                    title: $"Tin trùng địa điểm {pair}-{copy}",
                    lat: lat,
                    lng: lng,
                    slots: [(jobId * 10, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]));
                jobId++;
            }
        }

        // 40 tin khác ở 40 tọa độ hoàn toàn khác nhau -> tổng 44 địa điểm duy nhất
        for (var idx = 0; idx < 40; idx++)
        {
            var lat = 21.0200 + (idx / 10) * 0.0030;
            var lng = 105.7900 + (idx % 10) * 0.0030;
            jobs.Add(BuildSpecificShiftJob(
                id: jobId,
                title: $"Tin độc lập #{idx + 1}",
                lat: lat,
                lng: lng,
                slots: [(jobId * 10, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]));
            jobId++;
        }

        var providerCalls = 0;
        var lastDestCount = 0;
        var provider = new StubRouteProvider((_, dests, _, _) =>
        {
            providerCalls++;
            lastDestCount = dests.Count;
            return dests.Select(_ => RouteLegEstimate.BaselineOk(12, 3100, "trackasia", FixedNowUtc)).ToArray();
        });

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo(jobs), provider, new StubClock(FixedNowUtc));
        var res = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: jobs.Select(j => new JourneyTargetInputDto(j.Id)).ToArray(),
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        var payload = res.Value!;
        Assert.Equal(1, providerCalls);
        Assert.Equal(40, lastDestCount);

        Assert.Equal(40, payload.Budget.MaxUniqueMatrixElements);
        Assert.Equal(44, payload.Budget.UniqueDestinationsRequested);
        Assert.Equal(40, payload.Budget.UniqueDestinationsEvaluated);
        Assert.Equal(4, payload.Budget.UniqueDestinationsSkippedByLimit);

        Assert.Equal(48, payload.Results.Count);
        // 44 tin đầu thuộc 40 địa điểm đầu tiên (bao gồm cả 4 cặp trùng tọa độ) đều được tính đầy đủ
        Assert.All(payload.Results.Take(44), r => Assert.Equal(JourneyVerdictCodes.OnTimeWithBuffer, r.SummaryVerdict));

        // 4 tin vượt trần (#45..#48 -> địa điểm duy nhất #41..#44) nhận đúng NOT_EVALUATED_LIMIT_REACHED
        Assert.All(payload.Results.Skip(44), r =>
        {
            Assert.Equal(JourneyVerdictCodes.NotEvaluatedLimitReached, r.SummaryVerdict);
            Assert.NotEqual(JourneyVerdictCodes.RouteUnavailable, r.SummaryVerdict);
            Assert.Equal(JourneyVerdictCodes.NotEvaluatedLimitReached, r.OutboundLeg!.Status);
            var occ = Assert.Single(r.Occurrences);
            Assert.Equal(JourneyVerdictCodes.NotEvaluatedLimitReached, occ.Verdict);
        });
    }

    [Fact]
    public async Task Case7_RecurringParttime_ReportsCheckedDateRangeMatchedSessionsAndUncheckedWeekdays()
    {
        // Nhóm ca cố định làm T2, T4, T6 (ISO: [1, 3, 5]) khung 18:00-22:00.
        // Người dùng mới cung cấp giờ đi cho Thứ Tư (2026-11-25) lúc 17:15 -> chưa kiểm tra T2 và T6!
        var recurringJob = BuildRecurringJob(
            id: 107,
            title: "Trợ giảng IELTS T2-T4-T6",
            lat: 21.0368,
            lng: 105.7832,
            recurringShiftId: 701,
            shiftName: "Ca tối T2-T4-T6",
            daysOfWeekJson: "[1,3,5]",
            startTime: new TimeSpan(18, 0, 0),
            endTime: new TimeSpan(22, 0, 0),
            startDate: new DateOnly(2026, 11, 23),
            endDate: new DateOnly(2026, 12, 31),
            vacancies: 2);

        var provider = new StubRouteProvider((_, dests, _, _) =>
            dests.Select(_ => RouteLegEstimate.BaselineOk(14, 3800, "trackasia", FixedNowUtc)).ToArray());

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([recurringJob]), provider, new StubClock(FixedNowUtc));

        // 7A: Chỉ nhập giờ đi 1 ngày (Thứ Tư 2026-11-25) -> phải nêu rõ chưa xét T2, T6 và IsFullWeeklyScheduleVerified = false
        var partialRes = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(107)],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        var partialItem = Assert.Single(partialRes.Value!.Results);
        Assert.Equal(JourneyVerdictCodes.OnTimeWithBuffer, partialItem.SummaryVerdict);
        Assert.NotNull(partialItem.RecurringScope);

        var scope = partialItem.RecurringScope!;
        Assert.Equal(TargetWednesday, scope.CheckedDateFrom);
        Assert.Equal(TargetWednesday, scope.CheckedDateTo);
        Assert.Equal([1, 3, 5], scope.CommittedDaysOfWeek);
        Assert.Equal(["T2", "T4", "T6"], scope.CommittedDayLabels);
        Assert.Equal([3], scope.EvaluatedDaysOfWeek);
        Assert.Equal(["T4"], scope.EvaluatedDayLabels);
        Assert.Equal([1, 5], scope.UncheckedDaysOfWeek);
        Assert.Equal(["T2", "T6"], scope.UncheckedDayLabels);
        Assert.Equal(1, scope.EvaluatedSessionsCount);
        Assert.Equal(1, scope.MatchedSessionsCount);
        Assert.Equal(3, scope.TotalWeeklySessionsCount);
        Assert.False(scope.IsFullWeeklyScheduleVerified);
        Assert.Contains("1/3", scope.ScopeNote);
        Assert.Contains("T2, T6", scope.ScopeNote);

        // 7B: Khi cung cấp đủ giờ đi cho cả T2, T4, T6 -> IsFullWeeklyScheduleVerified = true và UncheckedDaysOfWeek rỗng
        var fullRes = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(107)],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10,
            DayDepartures:
            [
                new DayDepartureOverrideDto(1, new TimeSpan(17, 15, 0)),
                new DayDepartureOverrideDto(3, new TimeSpan(17, 15, 0)),
                new DayDepartureOverrideDto(5, new TimeSpan(17, 20, 0))
            ]));

        var fullItem = Assert.Single(fullRes.Value!.Results);
        Assert.Equal(3, fullItem.Occurrences.Count);
        Assert.True(fullItem.RecurringScope!.IsFullWeeklyScheduleVerified);
        Assert.Empty(fullItem.RecurringScope.UncheckedDaysOfWeek);
        Assert.Equal(3, fullItem.RecurringScope.MatchedSessionsCount);
        Assert.Equal(new DateOnly(2026, 11, 23), fullItem.RecurringScope.CheckedDateFrom);
        Assert.Equal(new DateOnly(2026, 11, 27), fullItem.RecurringScope.CheckedDateTo);

        // 7C: Chọn ngày Thứ Ba (2026-11-24) không thuộc nhóm ca T2-T4-T6 -> NO_SHIFT_ON_DATE và liệt kê đủ T2, T4, T6 chưa kiểm tra
        var offDayRes = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(107)],
            Origin: VnuOrigin,
            WorkDate: new DateOnly(2026, 11, 24),
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        var offDayItem = Assert.Single(offDayRes.Value!.Results);
        Assert.Equal(JourneyVerdictCodes.NoShiftOnDate, offDayItem.SummaryVerdict);
        Assert.Equal(0, offDayItem.RecurringScope!.EvaluatedSessionsCount);
        Assert.Equal([1, 3, 5], offDayItem.RecurringScope.UncheckedDaysOfWeek);

        // 7D: Chọn ngày 2026-11-25 (T4) nhưng nhóm ca chỉ mới bắt đầu từ 2026-12-01 -> KHÔNG được tự dịch sang 02/12;
        // phải trả NO_SHIFT_ON_DATE kèm NextAvailableWorkDate = 2026-12-02!
        var futureRecurringJob = BuildRecurringJob(
            id: 108,
            title: "Barista T2-T4-T6 bắt đầu tháng 12",
            lat: 21.0368,
            lng: 105.7832,
            recurringShiftId: 702,
            shiftName: "Ca tối T2-T4-T6",
            daysOfWeekJson: "[1,3,5]",
            startTime: new TimeSpan(18, 0, 0),
            endTime: new TimeSpan(22, 0, 0),
            startDate: new DateOnly(2026, 12, 1),
            endDate: new DateOnly(2026, 12, 31),
            vacancies: 2);
        var futureHandler = new EvaluateJourneyHandler(new StubDiscoveryRepo([futureRecurringJob]), provider, new StubClock(FixedNowUtc));
        var beforeStartRes = await futureHandler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(108)],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));
        var beforeStartItem = Assert.Single(beforeStartRes.Value!.Results);
        Assert.Equal(JourneyVerdictCodes.NoShiftOnDate, beforeStartItem.SummaryVerdict);
        Assert.Empty(beforeStartItem.Occurrences);
        Assert.Equal(new DateOnly(2026, 12, 2), beforeStartItem.NextAvailableWorkDate);
    }

    [Fact]
    public async Task MultiShiftJobAndProjectDeadlineAndValidation_BehaveConsistently()
    {
        // Tin có cả ca sáng 08:00 (trễ khi rời 17:15) lẫn ca tối 18:00 (đủ dự phòng khi rời 17:15)
        var multiShiftJob = BuildSpecificShiftJob(
            id: 201,
            title: "Cafe 2 ca sáng + tối",
            lat: 21.0368,
            lng: 105.7832,
            slots:
            [
                (601, TargetWednesday, new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0), 2),
                (602, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)
            ]);

        var projectJob = new Job
        {
            Id = 202,
            Title = "Thiết kế poster sự kiện",
            Address = "144 Xuân Thủy, Cầu Giấy, Hà Nội",
            Location = GeoFactory.CreatePoint(new Coordinate(105.7845, 21.0375)),
            LocationSource = JobLocationSource.RecruiterConfirmedPin,
            JobType = JobType.ProjectDeadline,
            Vacancies = 2,
            Deadline = FixedNowUtc.AddDays(5),
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            Recruiter = new Recruiter { Id = "rec-1", CompanyName = "Studio HN" }
        };

        var provider = new StubRouteProvider((_, dests, _, _) =>
            dests.Select(_ => RouteLegEstimate.BaselineOk(10, 2500, "trackasia", FixedNowUtc)).ToArray());

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([multiShiftJob, projectJob]), provider, new StubClock(FixedNowUtc));
        var res = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(201), new JourneyTargetInputDto(202)],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        var multiResult = res.Value!.Results[0];
        Assert.Equal(JourneyVerdictCodes.OnTimeWithBuffer, multiResult.SummaryVerdict);
        Assert.Equal(2, multiResult.Occurrences.Count);
        Assert.Equal(JourneyVerdictCodes.Late, multiResult.Occurrences[0].Verdict);
        Assert.Equal(JourneyVerdictCodes.OnTimeWithBuffer, multiResult.Occurrences[1].Verdict);

        var projectResult = res.Value.Results[1];
        Assert.Equal(JourneyVerdictCodes.NotShiftBased, projectResult.SummaryVerdict);
        Assert.Null(projectResult.OutboundLeg);

        // Kiểm tra validate tọa độ (0,0) & phương tiện không hỗ trợ -> ValidationException (400)
        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: [new JourneyTargetInputDto(201)],
            Origin: new JourneyOriginInputDto(0, 0),
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "car")));
    }

    [Fact]
    public async Task P1_DraftHiddenAndNonPublicJobs_ReturnMinimalNotFoundResponse_WithoutLeakingTitleCompanyOrAddress()
    {
        var draftJob = BuildSpecificShiftJob(
            id: 901,
            title: "[NHÁP BÍ MẬT] Tuyển nội bộ chưa công bố",
            lat: 21.0368,
            lng: 105.7832,
            slots: [(9011, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]);
        draftJob.Status = JobStatus.Draft;
        draftJob.Address = "Số 99 Đường Bí Mật, Cầu Giấy";
        draftJob.Recruiter = new Recruiter { Id = "rec-secret", CompanyName = "Công ty Bí Mật" };

        var hiddenJob = BuildSpecificShiftJob(
            id: 902,
            title: "[ẨN] Tin tuyển dụng đang ẩn",
            lat: 21.0091,
            lng: 105.8286,
            slots: [(9021, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]);
        hiddenJob.IsHidden = true;
        hiddenJob.Address = "Số 88 Đường Ẩn, Đống Đa";
        hiddenJob.Recruiter = new Recruiter { Id = "rec-hidden", CompanyName = "Công ty Đang Ẩn" };

        var unapprovedJob = BuildSpecificShiftJob(
            id: 903,
            title: "[CHỜ DUYỆT] Tin chưa duyệt AI",
            lat: 21.0051,
            lng: 105.8433,
            slots: [(9031, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]);
        unapprovedJob.AiModerationStatus = JobAiModerationStatus.Pending;

        var providerCalled = false;
        var provider = new StubRouteProvider((_, dests, _, _) =>
        {
            providerCalled = true;
            return dests.Select(_ => RouteLegEstimate.BaselineOk(10, 2000, "trackasia", FixedNowUtc)).ToArray();
        });

        var handler = new EvaluateJourneyHandler(
            new StubDiscoveryRepo([draftJob, hiddenJob, unapprovedJob]),
            provider,
            new StubClock(FixedNowUtc));

        var res = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets:
            [
                new JourneyTargetInputDto(901),
                new JourneyTargetInputDto(902),
                new JourneyTargetInputDto(903),
                new JourneyTargetInputDto(999) // Tin không tồn tại
            ],
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        Assert.False(providerCalled, "Tin nháp / ẩn / chưa duyệt không được phát sinh lượt gọi định tuyến");
        Assert.Equal(4, res.Value!.Results.Count);

        var notFoundTemplate = res.Value.Results[3];
        foreach (var item in res.Value.Results)
        {
            Assert.Equal(string.Empty, item.Title);
            Assert.Equal(string.Empty, item.CompanyName);
            Assert.Equal(string.Empty, item.Address);
            Assert.Null(item.LocationKey);
            Assert.Null(item.Latitude);
            Assert.Null(item.Longitude);
            Assert.Null(item.OutboundLeg);
            Assert.Empty(item.Occurrences);
            Assert.Equal(notFoundTemplate.SummaryVerdict, item.SummaryVerdict);
            Assert.Equal(notFoundTemplate.SummaryReason, item.SummaryReason);
        }
    }

    [Fact]
    public async Task P2_JobsWithoutShiftOnSelectedWorkDate_DoNotConsume40ElementRoutingQuota()
    {
        // 41 địa điểm khác nhau:
        // - 40 tin đầu chỉ có ca vào ngày hôm sau (TargetWednesday + 1 ngày)
        // - Tin thứ 41 là tin duy nhất có ca vào đúng TargetWednesday
        // Backend chỉ được đưa tin thứ 41 vào lô tính tuyến (1 phần tử) và trả ON_TIME_WITH_BUFFER cho tin #41!
        var tomorrow = TargetWednesday.AddDays(1);
        var jobs = new List<Job>();

        for (var i = 0; i < 40; i++)
        {
            var lat = 21.0100 + (i / 10) * 0.0025;
            var lng = 105.7800 + (i % 10) * 0.0025;
            jobs.Add(BuildSpecificShiftJob(
                id: 3000 + i,
                title: $"Tin ngày mai #{i + 1}",
                lat: lat,
                lng: lng,
                slots: [(30000 + i, tomorrow, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]));
        }

        var matchingJob41 = BuildSpecificShiftJob(
            id: 3041,
            title: "Tin thứ 41 có ca đúng ngày đã chọn",
            lat: 21.0368,
            lng: 105.7832,
            slots: [(30410, TargetWednesday, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]);
        jobs.Add(matchingJob41);

        var lastDestCount = 0;
        var provider = new StubRouteProvider((_, dests, _, _) =>
        {
            lastDestCount = dests.Count;
            return dests.Select(_ => RouteLegEstimate.BaselineOk(15, 3900, "trackasia", FixedNowUtc)).ToArray();
        });

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo(jobs), provider, new StubClock(FixedNowUtc));
        var res = await handler.HandleAsync(new EvaluateJourneyRequest(
            Targets: jobs.Select(j => new JourneyTargetInputDto(j.Id)).ToArray(),
            Origin: VnuOrigin,
            WorkDate: TargetWednesday,
            DepartTime: new TimeSpan(17, 15, 0),
            TravelMode: "moto",
            BufferMinutes: 10));

        var payload = res.Value!;
        Assert.Equal(1, lastDestCount);
        Assert.Equal(1, payload.Budget.UniqueDestinationsRequested);
        Assert.Equal(1, payload.Budget.UniqueDestinationsEvaluated);
        Assert.Equal(0, payload.Budget.UniqueDestinationsSkippedByLimit);

        // 40 tin đầu nhận NO_SHIFT_ON_DATE và không chiếm lượt tính tuyến
        Assert.All(payload.Results.Take(40), r =>
        {
            Assert.Equal(JourneyVerdictCodes.NoShiftOnDate, r.SummaryVerdict);
            Assert.Equal(tomorrow, r.NextAvailableWorkDate);
            Assert.Null(r.OutboundLeg);
        });

        // Tin thứ 41 được tính tuyến đầy đủ và trả ON_TIME_WITH_BUFFER (không bị báo NOT_EVALUATED_LIMIT_REACHED)
        var result41 = payload.Results[40];
        Assert.Equal(3041, result41.JobId);
        Assert.Equal(JourneyVerdictCodes.OnTimeWithBuffer, result41.SummaryVerdict);
        Assert.NotNull(result41.OutboundLeg);
        Assert.Equal(15, result41.OutboundLeg!.DurationMin);
    }

    private static Job BuildSpecificShiftJob(
        long id,
        string title,
        double lat,
        double lng,
        IReadOnlyList<(long SlotId, DateOnly Date, TimeSpan Start, TimeSpan End, int Vacancies)> slots)
    {
        var job = new Job
        {
            Id = id,
            Title = title,
            Address = "Cầu Giấy, Hà Nội",
            Location = GeoFactory.CreatePoint(new Coordinate(lng, lat)),
            LocationSource = JobLocationSource.RecruiterConfirmedPin,
            JobType = JobType.SpecificShift,
            Status = JobStatus.Open,
            IsRemote = false,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            ExpiredAtUtc = FixedNowUtc.AddDays(10),
            Recruiter = new Recruiter { Id = $"rec-{id}", CompanyName = "Campus Partner" }
        };

        job.JobTimeSlots = slots.Select(s => new JobTimeSlot
        {
            Id = s.SlotId,
            JobId = id,
            Job = job,
            WorkDate = s.Date,
            StartTime = s.Start,
            EndTime = s.End,
            Vacancies = s.Vacancies,
            Applications = []
        }).ToList();

        return job;
    }

    private static Job BuildRecurringJob(
        long id,
        string title,
        double lat,
        double lng,
        long recurringShiftId,
        string shiftName,
        string daysOfWeekJson,
        TimeSpan startTime,
        TimeSpan endTime,
        DateOnly startDate,
        DateOnly endDate,
        int vacancies)
    {
        var job = new Job
        {
            Id = id,
            Title = title,
            Address = "Xuân Thủy, Cầu Giấy, Hà Nội",
            Location = GeoFactory.CreatePoint(new Coordinate(lng, lat)),
            LocationSource = JobLocationSource.RecruiterConfirmedPin,
            JobType = JobType.RecurringParttime,
            Status = JobStatus.Open,
            IsRemote = false,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            ExpiredAtUtc = FixedNowUtc.AddDays(30),
            Recruiter = new Recruiter { Id = $"rec-{id}", CompanyName = "English Center HN" }
        };

        job.RecurringShifts =
        [
            new JobRecurringShift
            {
                Id = recurringShiftId,
                JobId = id,
                Job = job,
                ShiftName = shiftName,
                DaysOfWeek = daysOfWeekJson,
                StartTime = startTime,
                EndTime = endTime,
                StartDate = startDate,
                EndDate = endDate,
                Vacancies = vacancies,
                Applications = []
            }
        ];

        return job;
    }

    private sealed class StubClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow => utcNow;
    }

    private sealed class StubDiscoveryRepo(IReadOnlyList<Job> jobs) : IJobDiscoveryReadRepository
    {
        public Task<JobDiscoveryQueryCandidates> GetPublicDiscoveryCandidatesAsync(
            JobDiscoveryRepositoryQuery query, DateTime nowUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(new JobDiscoveryQueryCandidates(jobs, []));

        public Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new HashSet<long>());

        public Task<IReadOnlyList<Job>> GetJobsByIdsForJourneyAsync(IReadOnlyList<long> jobIds, CancellationToken cancellationToken = default)
        {
            var idSet = jobIds.ToHashSet();
            return Task.FromResult<IReadOnlyList<Job>>(jobs.Where(j => idSet.Contains(j.Id)).ToArray());
        }
    }

    private sealed class StubRouteProvider(
        Func<RoutePoint, IReadOnlyList<RoutePoint>, RouteTravelMode, DateTimeOffset, IReadOnlyList<RouteLegEstimate>> oneToMany,
        Func<IReadOnlyList<RoutePoint>, RoutePoint, IReadOnlyList<RouteLegEstimate>>? manyToOne = null)
        : IRouteEstimateProvider
    {
        public Task<IReadOnlyList<RouteLegEstimate>> EstimateOneToManyAsync(
            RoutePoint origin,
            IReadOnlyList<RoutePoint> destinations,
            RouteTravelMode mode,
            DateTimeOffset departAt,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(oneToMany(origin, destinations, mode, departAt));

        public Task<IReadOnlyList<RouteLegEstimate>> EstimateManyToOneAsync(
            IReadOnlyList<RoutePoint> origins,
            RoutePoint destination,
            RouteTravelMode mode,
            DateTimeOffset departAt,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RouteLegEstimate>>(
                manyToOne?.Invoke(origins, destination)
                    ?? origins.Select(_ => RouteLegEstimate.Unavailable("stub", FixedNowUtc)).ToArray());
    }
}
