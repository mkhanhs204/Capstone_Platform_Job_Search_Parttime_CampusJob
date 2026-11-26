using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.JobDiscovery;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Journeys.Queries.EvaluateJourney;

public sealed class EvaluateJourneyHandler
{
    public const int DefaultMaxUniqueMatrixElements = 40;
    public const int MaxTargetsPerRequest = 120;

    private readonly IJobDiscoveryReadRepository _discoveryRepository;
    private readonly IRouteEstimateProvider _routeProvider;
    private readonly IClock _clock;
    private readonly int _maxUniqueMatrixElements;

    public EvaluateJourneyHandler(
        IJobDiscoveryReadRepository discoveryRepository,
        IRouteEstimateProvider routeProvider,
        IClock clock)
        : this(discoveryRepository, routeProvider, clock, DefaultMaxUniqueMatrixElements)
    {
    }

    private EvaluateJourneyHandler(
        IJobDiscoveryReadRepository discoveryRepository,
        IRouteEstimateProvider routeProvider,
        IClock clock,
        int maxUniqueMatrixElements)
    {
        _discoveryRepository = discoveryRepository;
        _routeProvider = routeProvider;
        _clock = clock;
        _maxUniqueMatrixElements = maxUniqueMatrixElements > 0 ? maxUniqueMatrixElements : DefaultMaxUniqueMatrixElements;
    }

    public static EvaluateJourneyHandler WithMaxUniqueElements(
        IJobDiscoveryReadRepository discoveryRepository,
        IRouteEstimateProvider routeProvider,
        IClock clock,
        int maxUniqueMatrixElements) =>
        new(discoveryRepository, routeProvider, clock, maxUniqueMatrixElements);

    public async Task<Result<EvaluateJourneyResponse>> HandleAsync(
        EvaluateJourneyRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request, out var travelMode, out var normalizedModeStr);
        var afterShift = JourneyAfterShiftEvaluator.Validate(request);

        var nowUtc = _clock.UtcNow;
        var originPoint = new RoutePoint(request.Origin.Latitude, request.Origin.Longitude, IsPrivate: afterShift is not null);
        var originLabel = !string.IsNullOrWhiteSpace(request.Origin.Label)
            ? request.Origin.Label.Trim()
            : "Điểm xuất phát đã chọn";

        var departAtUtc = VietnamTimeHelper.GetShiftStartUtc(request.WorkDate, request.DepartTime);
        var departAtOffset = new DateTimeOffset(departAtUtc, TimeSpan.Zero).ToOffset(TimeSpan.FromHours(7));

        // 1. Nạp dữ liệu mới nhất của các job yêu cầu từ DB (chỉ đọc, kiểm tra public & sức chứa tại thời điểm hiện tại)
        var requestedJobIds = request.Targets.Select(t => t.JobId).Distinct().ToArray();
        var loadedJobs = await _discoveryRepository
            .GetJobsByIdsForJourneyAsync(requestedJobIds, cancellationToken)
            .ConfigureAwait(false);
        var jobsById = loadedJobs.ToDictionary(j => j.Id);

        // 2. Khử trùng tọa độ điểm đến (theo locationKey 4 chữ số thập phân ~11m) trước khi áp trần MaxUniqueMatrixElements = 40.
        // P2: Chỉ đưa các tin thực sự có ca làm khớp ngày/buổi đang xét vào lô tính tuyến để tin không có ca trong ngày không chiếm hạn mức 40 điểm.
        var dayDepartureMap = BuildDayDepartureMap(request);
        var uniqueKeysInOrder = new List<string>();
        var uniqueCoordsByKey = new Dictionary<string, RoutePoint>(StringComparer.Ordinal);
        var jobLocationKeys = new Dictionary<long, (string Key, double Lat, double Lng)>();

        foreach (var target in request.Targets)
        {
            if (!jobsById.TryGetValue(target.JobId, out var job))
                continue;
            if (!JobPublicationRules.IsPublic(job, nowUtc))
                continue;
            if (!JobDiscoveryLocationRules.IsMappableOnsiteJob(job))
                continue;
            if (!JobCapacityMetrics.Evaluate(job, new CampusJob.Application.Features.Jobs.DTOs.JobSearchCriteriaDto(), nowUtc).HasOpenTarget)
                continue;

            var lat = job.Location.Y;
            var lng = job.Location.X;
            var (rLat, rLng, locKey) = JobDiscoveryLocationRules.BuildLocationKey(lat, lng);
            jobLocationKeys[job.Id] = (locKey, rLat, rLng);

            if (!HasEvaluableShiftForRequest(job, target.ShiftRef, request, dayDepartureMap, nowUtc))
                continue;

            if (!uniqueCoordsByKey.ContainsKey(locKey))
            {
                uniqueCoordsByKey[locKey] = new RoutePoint(lat, lng);
                uniqueKeysInOrder.Add(locKey);
            }
        }

        // Mỗi địa điểm hai chặng tốn hai ô ma trận. Giữ một ô cho mốc so sánh A → B.
        var locationLimit = afterShift is null ? _maxUniqueMatrixElements : Math.Max(0, (_maxUniqueMatrixElements - 1) / 2);
        var prioritizedKeys = afterShift is null
            ? uniqueKeysInOrder.ToArray()
            : uniqueKeysInOrder.OrderByDescending(k => afterShift.IsInCorridor(originPoint, uniqueCoordsByKey[k])).ToArray();
        var keysToEvaluate = prioritizedKeys.Take(locationLimit).ToArray();
        var skippedKeys = prioritizedKeys.Skip(locationLimit).ToArray();

        var legByLocationKey = new Dictionary<string, RouteLegEstimate>(StringComparer.Ordinal);
        var afterShiftLegs = new Dictionary<string, RouteLegEstimate>(StringComparer.Ordinal);
        RouteLegEstimate? directLeg = null;
        var cacheHits = 0;
        var providerCalls = 0;

        if (keysToEvaluate.Length > 0)
        {
            var destPoints = keysToEvaluate.Select(k => uniqueCoordsByKey[k]).ToArray();
            var outboundPoints = afterShift is null ? destPoints : [.. destPoints, afterShift.Destination];
            var outboundTask = _routeProvider.EstimateOneToManyAsync(originPoint, outboundPoints, travelMode, departAtOffset, cancellationToken);
            // TrackAsia Matrix chỉ cung cấp baseline. ETA từng buổi dùng giờ kết thúc ca thực tế.
            var afterTask = afterShift is null ? null
                : _routeProvider.EstimateManyToOneAsync(destPoints, afterShift.Destination, travelMode, departAtOffset, cancellationToken);
            if (afterTask is not null)
                await Task.WhenAll(outboundTask, afterTask).ConfigureAwait(false);

            var estimates = await outboundTask.ConfigureAwait(false);

            var anyProviderMiss = false;
            for (var i = 0; i < keysToEvaluate.Length; i++)
            {
                var est = i < estimates.Count
                    ? estimates[i]
                    : RouteLegEstimate.Unavailable("route-provider", nowUtc);
                legByLocationKey[keysToEvaluate[i]] = est;
                if (est.FromCache) cacheHits++;
                else anyProviderMiss = true;
            }
            if (anyProviderMiss) providerCalls = 1;

            if (afterTask is not null)
            {
                directLeg = estimates.ElementAtOrDefault(destPoints.Length);
                var afterEstimates = await afterTask.ConfigureAwait(false);
                for (var i = 0; i < keysToEvaluate.Length; i++)
                    afterShiftLegs[keysToEvaluate[i]] = afterEstimates.ElementAtOrDefault(i)
                        ?? RouteLegEstimate.Unavailable("route-provider", nowUtc);
                if (afterEstimates.Count != destPoints.Length || afterEstimates.Any(x => !x.FromCache))
                    providerCalls++;
                cacheHits += afterEstimates.Count(x => x.FromCache);
            }
        }

        foreach (var skippedKey in skippedKeys)
        {
            legByLocationKey[skippedKey] = RouteLegEstimate.LimitReached(nowUtc, locationLimit);
            if (afterShift is not null)
                afterShiftLegs[skippedKey] = legByLocationKey[skippedKey];
        }

        // 4. Đánh giá từng mục tiêu theo thứ tự yêu cầu
        var results = new List<JourneyJobEvaluationDto>(request.Targets.Count);

        foreach (var target in request.Targets)
        {
            // P1: Tin nháp, tin ẩn, tin đóng hoặc chưa đủ điều kiện công khai nhận cùng phản hồi tối giản như tin không tìm thấy
            // (không bao giờ trả tiêu đề, tên công ty, địa chỉ hay tọa độ của tin chưa công khai ra API AllowAnonymous).
            if (!jobsById.TryGetValue(target.JobId, out var job) || !JobPublicationRules.IsPublic(job, nowUtc))
            {
                results.Add(BuildNotFoundOrNonPublicResult(target.JobId));
                continue;
            }

            if (job.IsRemote || !JobDiscoveryLocationRules.IsMappableOnsiteJob(job))
            {
                results.Add(BuildUnavailableJobResult(
                    job,
                    job.IsRemote
                        ? "Công việc trực tuyến (Online) không cần tính thời gian di chuyển."
                        : "Tin tuyển dụng chưa có tọa độ nơi làm việc hợp lệ để tính tuyến đường."));
                continue;
            }

            if (!jobLocationKeys.TryGetValue(job.Id, out var jobLoc))
            {
                results.Add(BuildUnavailableJobResult(job, "Tin tuyển dụng hiện không còn chỗ trống nhận đơn."));
                continue;
            }

            var (locKey, rLat, rLng) = jobLoc;
            legByLocationKey.TryGetValue(locKey, out var leg);
            var legDto = leg is not null ? JourneyShiftEvaluator.ToLegDto(leg) : null;

            var evaluated = job.JobType switch
            {
                JobType.SpecificShift => EvaluateSpecificShiftJob(job, target.ShiftRef, request, leg, legDto, locKey, rLat, rLng, nowUtc),
                JobType.RecurringParttime => EvaluateRecurringJob(job, target.ShiftRef, request, dayDepartureMap, leg, legDto, locKey, rLat, rLng, nowUtc),
                JobType.ProjectDeadline => EvaluateProjectJob(job, leg, legDto, locKey, rLat, rLng, nowUtc),
                _ => BuildUnavailableJobResult(job, "Loại hình công việc chưa hỗ trợ đánh giá hành trình.")
            };

            if (afterShift is not null)
            {
                afterShiftLegs.TryGetValue(locKey, out var afterLeg);
                evaluated = afterShift.Enrich(evaluated, job, request.WorkDate, leg, afterLeg, directLeg);
            }
            results.Add(evaluated);
        }

        var budget = new JourneyBudgetSummaryDto(
            MaxUniqueMatrixElements: _maxUniqueMatrixElements,
            UniqueDestinationsRequested: uniqueKeysInOrder.Count,
            UniqueDestinationsEvaluated: keysToEvaluate.Length,
            UniqueDestinationsSkippedByLimit: skippedKeys.Length,
            CacheHits: cacheHits,
            ProviderCalls: providerCalls,
            MatrixElementsPlanned: afterShift is null ? null
                : keysToEvaluate.Length == 0 ? 0 : (2 * keysToEvaluate.Length) + 1);

        var response = new EvaluateJourneyResponse(
            EvaluatedAtUtc: nowUtc,
            TravelMode: normalizedModeStr,
            OriginLabel: originLabel,
            WorkDate: request.WorkDate,
            DepartTime: request.DepartTime.ToString(@"hh\:mm"),
            BufferMinutes: request.BufferMinutes,
            EstimateDisclaimer: JourneyShiftEvaluator.BaselineDisclaimer,
            Results: results,
            Budget: budget,
            AfterShift: afterShift?.ToDto());

        return Result<EvaluateJourneyResponse>.Success(response);
    }

    private static bool HasEvaluableShiftForRequest(
        Job job,
        string? shiftRef,
        EvaluateJourneyRequest request,
        Dictionary<int, (DateOnly Date, TimeSpan DepartTime)> dayDepartureMap,
        DateTime nowUtc)
    {
        if (job.JobType == JobType.SpecificShift)
        {
            var specificSlotId = TryParsePrefixedId(shiftRef, "slot:");
            var openSlots = (job.JobTimeSlots ?? [])
                .Where(slot => JobAvailability.Remaining(
                    new JobApplication { Job = job, JobId = job.Id, JobTimeSlot = slot, JobTimeSlotId = slot.Id },
                    nowUtc) > 0);

            return specificSlotId.HasValue
                ? openSlots.Any(s => s.Id == specificSlotId.Value)
                : openSlots.Any(s => s.WorkDate == request.WorkDate);
        }

        if (job.JobType == JobType.RecurringParttime)
        {
            var specificGroupId = TryParsePrefixedId(shiftRef, "recurring:");
            var openGroups = (job.RecurringShifts ?? [])
                .Where(group => (!specificGroupId.HasValue || group.Id == specificGroupId.Value) &&
                    JobAvailability.Remaining(
                        new JobApplication { Job = job, JobId = job.Id, JobRecurringShift = group, JobRecurringShiftId = group.Id },
                        nowUtc) > 0);

            var refIsoDay = JourneyShiftEvaluator.ToIsoDayOfWeek(request.WorkDate);
            foreach (var group in openGroups)
            {
                var committedDays = JourneyShiftEvaluator.ParseCommittedIsoDays(group.DaysOfWeek);
                var isReferenceDateInGroupWindow = request.WorkDate >= group.StartDate && request.WorkDate <= group.EndDate;
                foreach (var isoDay in committedDays)
                {
                    if (!dayDepartureMap.TryGetValue(isoDay, out var dep))
                        continue;
                    var sessionDate = dep.Date;
                    if (isReferenceDateInGroupWindow && isoDay != refIsoDay && sessionDate < group.StartDate)
                    {
                        var nextWeekDate = sessionDate.AddDays(7);
                        if (nextWeekDate >= group.StartDate && nextWeekDate <= group.EndDate)
                            sessionDate = nextWeekDate;
                    }
                    if (sessionDate >= group.StartDate && sessionDate <= group.EndDate)
                        return true;
                }
            }
        }

        return false;
    }

    private static JourneyJobEvaluationDto EvaluateSpecificShiftJob(
        Job job,
        string? shiftRef,
        EvaluateJourneyRequest request,
        RouteLegEstimate? leg,
        JourneyLegEstimateDto? legDto,
        string locKey,
        double rLat,
        double rLng,
        DateTime nowUtc)
    {
        var specificSlotId = TryParsePrefixedId(shiftRef, "slot:");
        var allOpenSlots = (job.JobTimeSlots ?? [])
            .Select(slot => (
                Slot: slot,
                Remaining: JobAvailability.Remaining(
                    new JobApplication { Job = job, JobId = job.Id, JobTimeSlot = slot, JobTimeSlotId = slot.Id },
                    nowUtc)))
            .Where(x => x.Remaining > 0)
            .OrderBy(x => x.Slot.WorkDate)
            .ThenBy(x => x.Slot.StartTime)
            .ThenBy(x => x.Slot.Id)
            .ToArray();

        if (specificSlotId.HasValue)
        {
            var matched = allOpenSlots.FirstOrDefault(x => x.Slot.Id == specificSlotId.Value);
            if (matched.Slot is null)
                return BuildUnavailableJobResult(job, "Ca làm việc đã hết chỗ hoặc không còn mở nhận đơn.", legDto, locKey, rLat, rLng);

            var effectiveLeg = leg ?? RouteLegEstimate.Unavailable("route-provider", nowUtc);
            var occ = JourneyShiftEvaluator.EvaluateSingleOccurrence(
                shiftRef: $"slot:{matched.Slot.Id}",
                shiftName: JobPostingValidationRules.GenerateDefaultShiftName(matched.Slot.StartTime, matched.Slot.EndTime),
                workDate: matched.Slot.WorkDate,
                startTime: matched.Slot.StartTime,
                endTime: matched.Slot.EndTime,
                remainingSlots: matched.Remaining,
                departTime: request.DepartTime,
                bufferMinutes: request.BufferMinutes,
                leg: effectiveLeg);

            return new JourneyJobEvaluationDto(
                JobId: job.Id,
                Title: job.Title,
                CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
                Address: job.Address,
                JobType: job.JobType,
                LocationKey: locKey,
                Latitude: rLat,
                Longitude: rLng,
                SummaryVerdict: occ.Verdict,
                SummaryReason: occ.ReasonText,
                OutboundLeg: legDto ?? JourneyShiftEvaluator.ToLegDto(effectiveLeg),
                Occurrences: [occ]);
        }

        if (allOpenSlots.Length == 0)
            return BuildUnavailableJobResult(job, "Tin tuyển dụng hiện không còn ca trống nhận đơn.", legDto, locKey, rLat, rLng);

        var slotsOnDate = allOpenSlots.Where(x => x.Slot.WorkDate == request.WorkDate).ToArray();
        if (slotsOnDate.Length == 0)
        {
            var nextAvailable = allOpenSlots
                .FirstOrDefault(x => x.Slot.WorkDate >= request.WorkDate).Slot?.WorkDate
                ?? allOpenSlots[0].Slot.WorkDate;

            return new JourneyJobEvaluationDto(
                JobId: job.Id,
                Title: job.Title,
                CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
                Address: job.Address,
                JobType: job.JobType,
                LocationKey: locKey,
                Latitude: rLat,
                Longitude: rLng,
                SummaryVerdict: JourneyVerdictCodes.NoShiftOnDate,
                SummaryReason: $"Không có ca mở vào ngày {request.WorkDate:dd/MM/yyyy}. Ca còn chỗ gần nhất vào ngày {nextAvailable:dd/MM/yyyy}.",
                OutboundLeg: legDto,
                Occurrences: [],
                NextAvailableWorkDate: nextAvailable);
        }

        var slotLeg = leg ?? RouteLegEstimate.Unavailable("route-provider", nowUtc);
        var slotLegDto = legDto ?? JourneyShiftEvaluator.ToLegDto(slotLeg);
        var evaluatedOccurrences = slotsOnDate
            .Select(x => JourneyShiftEvaluator.EvaluateSingleOccurrence(
                shiftRef: $"slot:{x.Slot.Id}",
                shiftName: JobPostingValidationRules.GenerateDefaultShiftName(x.Slot.StartTime, x.Slot.EndTime),
                workDate: x.Slot.WorkDate,
                startTime: x.Slot.StartTime,
                endTime: x.Slot.EndTime,
                remainingSlots: x.Remaining,
                departTime: request.DepartTime,
                bufferMinutes: request.BufferMinutes,
                leg: slotLeg))
            .ToArray();

        var best = evaluatedOccurrences
            .OrderBy(o => JourneyShiftEvaluator.GetVerdictSortRank(o.Verdict))
            .ThenBy(o => o.LateMinutes ?? 0)
            .ThenBy(o => o.WaitMinutes ?? int.MaxValue)
            .ThenBy(o => o.StartTime)
            .First();

        return new JourneyJobEvaluationDto(
            JobId: job.Id,
            Title: job.Title,
            CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
            Address: job.Address,
            JobType: job.JobType,
            LocationKey: locKey,
            Latitude: rLat,
            Longitude: rLng,
            SummaryVerdict: best.Verdict,
            SummaryReason: best.ReasonText,
            OutboundLeg: slotLegDto,
            Occurrences: evaluatedOccurrences);
    }

    private static JourneyJobEvaluationDto EvaluateRecurringJob(
        Job job,
        string? shiftRef,
        EvaluateJourneyRequest request,
        Dictionary<int, (DateOnly Date, TimeSpan DepartTime)> dayDepartureMap,
        RouteLegEstimate? leg,
        JourneyLegEstimateDto? legDto,
        string locKey,
        double rLat,
        double rLng,
        DateTime nowUtc)
    {
        var specificGroupId = TryParsePrefixedId(shiftRef, "recurring:");
        var openGroups = (job.RecurringShifts ?? [])
            .Select(group => (
                Group: group,
                Remaining: JobAvailability.Remaining(
                    new JobApplication { Job = job, JobId = job.Id, JobRecurringShift = group, JobRecurringShiftId = group.Id },
                    nowUtc)))
            .Where(x => x.Remaining > 0)
            .OrderBy(x => x.Group.StartTime)
            .ThenBy(x => x.Group.Id)
            .ToArray();

        if (specificGroupId.HasValue)
        {
            openGroups = openGroups.Where(x => x.Group.Id == specificGroupId.Value).ToArray();
        }

        if (openGroups.Length == 0)
            return BuildUnavailableJobResult(job, "Nhóm ca định kỳ hiện không còn chỗ trống nhận đơn.", legDto, locKey, rLat, rLng);

        var allOccurrences = new List<JourneyOccurrenceEvaluationDto>();
        RecurringScheduleScopeDto? primaryScope = null;
        string? bestGroupVerdict = null;
        string? bestGroupReason = null;
        DateOnly? nextAvailableDate = null;
        var refIsoDay = JourneyShiftEvaluator.ToIsoDayOfWeek(request.WorkDate);

        foreach (var (group, remaining) in openGroups)
        {
            var committedDays = JourneyShiftEvaluator.ParseCommittedIsoDays(group.DaysOfWeek);
            var groupSessions = new List<(DateOnly Date, int IsoDay, JourneyOccurrenceEvaluationDto Eval)>();
            var isReferenceDateInGroupWindow = request.WorkDate >= group.StartDate && request.WorkDate <= group.EndDate;
            var groupLeg = leg ?? RouteLegEstimate.Unavailable("route-provider", nowUtc);

            foreach (var isoDay in committedDays)
            {
                if (!dayDepartureMap.TryGetValue(isoDay, out var dep))
                    continue;

                var sessionDate = dep.Date;
                // Không bao giờ tự dịch ngày request.WorkDate sang tuần sau khi ngày người dùng chọn nằm trước StartDate của nhóm ca;
                // chỉ cho phép dịch +7 ngày cho các thứ bổ sung trong DayDepartures khi request.WorkDate đã nằm trong khung hiệu lực.
                if (isReferenceDateInGroupWindow && isoDay != refIsoDay && sessionDate < group.StartDate)
                {
                    var nextWeekDate = sessionDate.AddDays(7);
                    if (nextWeekDate >= group.StartDate && nextWeekDate <= group.EndDate)
                        sessionDate = nextWeekDate;
                }

                if (sessionDate < group.StartDate || sessionDate > group.EndDate)
                    continue;

                var occ = JourneyShiftEvaluator.EvaluateSingleOccurrence(
                    shiftRef: $"recurring:{group.Id}",
                    shiftName: string.IsNullOrWhiteSpace(group.ShiftName)
                        ? JobPostingValidationRules.GenerateDefaultShiftName(group.StartTime, group.EndTime)
                        : group.ShiftName,
                    workDate: sessionDate,
                    startTime: group.StartTime,
                    endTime: group.EndTime,
                    remainingSlots: remaining,
                    departTime: dep.DepartTime,
                    bufferMinutes: request.BufferMinutes,
                    leg: groupLeg);

                groupSessions.Add((sessionDate, isoDay, occ));
            }

            var scope = JourneyShiftEvaluator.BuildRecurringScope(
                committedDays,
                groupSessions.Select(s => (s.Date, s.IsoDay, s.Eval.Verdict)).ToArray(),
                request.WorkDate);

            // Gắn scope trở lại từng occurrence của nhóm ca này
            foreach (var session in groupSessions)
            {
                allOccurrences.Add(session.Eval with { RecurringScope = scope });
            }

            string groupVerdict;
            string groupReason;
            if (groupSessions.Count == 0)
            {
                var windowFrom = request.WorkDate > group.StartDate ? request.WorkDate : group.StartDate;
                var nextWindow = VietnamTimeHelper.GetRecurringWorkDates(windowFrom, group.EndDate, group.DaysOfWeek)
                    ?? VietnamTimeHelper.GetRecurringWorkDates(group.StartDate, group.EndDate, group.DaysOfWeek);
                if (nextWindow.HasValue && (!nextAvailableDate.HasValue || nextWindow.Value.First < nextAvailableDate.Value))
                {
                    nextAvailableDate = nextWindow.Value.First;
                }

                groupVerdict = JourneyVerdictCodes.NoShiftOnDate;
                groupReason = request.WorkDate < group.StartDate && nextWindow.HasValue
                    ? $"Nhóm ca bắt đầu từ ngày {nextWindow.Value.First:dd/MM/yyyy} (chưa có buổi vào ngày {request.WorkDate:dd/MM/yyyy}). {scope.ScopeNote}"
                    : scope.ScopeNote;
            }
            else
            {
                // Trong cùng 1 nhóm ca cam kết, chọn kết luận chặt chẽ nhất trong các buổi đã xét (nếu 1 buổi trễ thì báo trễ)
                var worstInGroup = groupSessions
                    .Select(s => s.Eval)
                    .OrderByDescending(o => JourneyShiftEvaluator.GetVerdictSortRank(o.Verdict))
                    .First();
                groupVerdict = worstInGroup.Verdict;
                groupReason = scope.IsFullWeeklyScheduleVerified
                    ? $"{worstInGroup.ReasonText} ({scope.ScopeNote})"
                    : $"{worstInGroup.ReasonText} {scope.ScopeNote}";
            }

            if (bestGroupVerdict is null ||
                JourneyShiftEvaluator.GetVerdictSortRank(groupVerdict) < JourneyShiftEvaluator.GetVerdictSortRank(bestGroupVerdict))
            {
                bestGroupVerdict = groupVerdict;
                bestGroupReason = groupReason;
                primaryScope = scope;
            }
        }

        return new JourneyJobEvaluationDto(
            JobId: job.Id,
            Title: job.Title,
            CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
            Address: job.Address,
            JobType: job.JobType,
            LocationKey: locKey,
            Latitude: rLat,
            Longitude: rLng,
            SummaryVerdict: bestGroupVerdict ?? JourneyVerdictCodes.NoShiftOnDate,
            SummaryReason: bestGroupReason ?? string.Empty,
            OutboundLeg: legDto,
            Occurrences: allOccurrences,
            NextAvailableWorkDate: nextAvailableDate,
            RecurringScope: primaryScope);
    }

    private static JourneyJobEvaluationDto EvaluateProjectJob(
        Job job,
        RouteLegEstimate? leg,
        JourneyLegEstimateDto? legDto,
        string locKey,
        double rLat,
        double rLng,
        DateTime nowUtc)
    {
        var remaining = JobAvailability.Remaining(new JobApplication { Job = job, JobId = job.Id }, nowUtc);
        if (remaining <= 0)
            return BuildUnavailableJobResult(job, "Công việc theo dự án đã hết chỗ nhận đơn.", legDto, locKey, rLat, rLng);

        var reason = leg is { Status: RouteLegStatus.Ok, DurationMin: { } dMin }
            ? $"Công việc theo dự án không có giờ vào ca cố định (ước tính di chuyển ~{dMin} phút tới nơi làm việc)."
            : "Công việc theo dự án không có giờ vào ca cố định nên không áp dụng đánh giá kịp giờ vào ca.";

        return new JourneyJobEvaluationDto(
            JobId: job.Id,
            Title: job.Title,
            CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
            Address: job.Address,
            JobType: job.JobType,
            LocationKey: locKey,
            Latitude: rLat,
            Longitude: rLng,
            SummaryVerdict: JourneyVerdictCodes.NotShiftBased,
            SummaryReason: reason,
            OutboundLeg: legDto,
            Occurrences: []);
    }

    private static JourneyJobEvaluationDto BuildNotFoundOrNonPublicResult(long jobId) =>
        new(
            JobId: jobId,
            Title: string.Empty,
            CompanyName: string.Empty,
            Address: string.Empty,
            JobType: JobType.SpecificShift,
            LocationKey: null,
            Latitude: null,
            Longitude: null,
            SummaryVerdict: JourneyVerdictCodes.Unavailable,
            SummaryReason: "Không tìm thấy tin tuyển dụng.",
            OutboundLeg: null,
            Occurrences: []);

    private static JourneyJobEvaluationDto BuildUnavailableJobResult(
        Job job,
        string reason,
        JourneyLegEstimateDto? legDto = null,
        string? locKey = null,
        double? rLat = null,
        double? rLng = null) =>
        new(
            JobId: job.Id,
            Title: job.Title,
            CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
            Address: job.Address,
            JobType: job.JobType,
            LocationKey: locKey,
            Latitude: rLat,
            Longitude: rLng,
            SummaryVerdict: JourneyVerdictCodes.Unavailable,
            SummaryReason: reason,
            OutboundLeg: legDto,
            Occurrences: []);

    private static Dictionary<int, (DateOnly Date, TimeSpan DepartTime)> BuildDayDepartureMap(EvaluateJourneyRequest request)
    {
        var map = new Dictionary<int, (DateOnly Date, TimeSpan DepartTime)>();
        var refIsoDay = JourneyShiftEvaluator.ToIsoDayOfWeek(request.WorkDate);
        var weekMonday = request.WorkDate.AddDays(-(refIsoDay - 1));

        // Luôn gắn mốc giờ đi của ngày người dùng chọn
        map[refIsoDay] = (request.WorkDate, request.DepartTime);

        if (request.DayDepartures is { Count: > 0 })
        {
            foreach (var item in request.DayDepartures)
            {
                if (item.DayOfWeek is < 1 or > 7) continue;
                if (item.DepartTime < TimeSpan.Zero || item.DepartTime >= TimeSpan.FromHours(24)) continue;
                var dayDate = weekMonday.AddDays(item.DayOfWeek - 1);
                map[item.DayOfWeek] = (dayDate, item.DepartTime);
            }
        }

        return map;
    }

    private static long? TryParsePrefixedId(string? shiftRef, string prefix)
    {
        if (string.IsNullOrWhiteSpace(shiftRef)) return null;
        var trimmed = shiftRef.Trim();
        if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        return long.TryParse(trimmed[prefix.Length..], out var id) && id > 0 ? id : null;
    }

    private static void ValidateRequest(
        EvaluateJourneyRequest? request,
        out RouteTravelMode travelMode,
        out string normalizedModeStr)
    {
        var errors = new Dictionary<string, string[]>();
        travelMode = RouteTravelMode.Moto;
        normalizedModeStr = "moto";

        if (request is null)
        {
            throw new ValidationException("Request", "Yêu cầu đánh giá hành trình không được để trống.");
        }

        if (request.Targets is null || request.Targets.Count == 0)
        {
            errors["Targets"] = ["Cần ít nhất 1 công việc mục tiêu để đánh giá thời gian di chuyển."];
        }
        else if (request.Targets.Count > MaxTargetsPerRequest)
        {
            errors["Targets"] = [$"Tối đa {MaxTargetsPerRequest} mục tiêu trong một lần đánh giá."];
        }
        else if (request.Targets.Any(t => t is null || t.JobId <= 0))
        {
            errors["Targets"] = ["Mọi mục tiêu phải có JobId hợp lệ (> 0)."];
        }

        if (request.Origin is null ||
            !double.IsFinite(request.Origin.Latitude) ||
            !double.IsFinite(request.Origin.Longitude) ||
            request.Origin.Latitude is < -90 or > 90 ||
            request.Origin.Longitude is < -180 or > 180 ||
            (Math.Abs(request.Origin.Latitude) < 0.0001 && Math.Abs(request.Origin.Longitude) < 0.0001))
        {
            errors["Origin"] = ["Tọa độ điểm xuất phát không hợp lệ."];
        }

        if (request.WorkDate == default)
        {
            errors["WorkDate"] = ["Ngày làm việc cần đánh giá là bắt buộc."];
        }

        if (request.DepartTime < TimeSpan.Zero || request.DepartTime >= TimeSpan.FromHours(24))
        {
            errors["DepartTime"] = ["Giờ xuất phát phải nằm trong khoảng 00:00 đến 23:59."];
        }

        if (request.BufferMinutes is < 0 or > 180)
        {
            errors["BufferMinutes"] = ["Phút dự phòng phải từ 0 đến 180 phút."];
        }

        var modeRaw = (request.TravelMode ?? "moto").Trim().ToLowerInvariant();
        switch (modeRaw)
        {
            case "moto":
            case "motorbike":
            case "motorcycle":
                travelMode = RouteTravelMode.Moto;
                normalizedModeStr = "moto";
                break;
            case "walk":
            case "walking":
            case "foot":
                travelMode = RouteTravelMode.Walk;
                normalizedModeStr = "walk";
                break;
            default:
                errors["TravelMode"] = ["Phương tiện chỉ hỗ trợ 'moto' (xe máy) hoặc 'walk' (đi bộ)."];
                break;
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
