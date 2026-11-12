using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Offers;
using System.Text.Json;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.Matching.Services;

public class MatchingCoordinator : IMatchingCoordinator
{
    private readonly IJobRepository _jobRepository;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IApplicationRepository? _applicationRepository;
    private readonly MatchingScoreCalculator _calculator;

    public MatchingCoordinator(
        IJobRepository jobRepository,
        IJobSeekerRepository jobSeekerRepository,
        IApplicationRepository? applicationRepository = null)
    {
        _jobRepository = jobRepository;
        _jobSeekerRepository = jobSeekerRepository;
        _applicationRepository = applicationRepository;
        _calculator = new MatchingScoreCalculator();
    }

    public async Task<IReadOnlyList<MatchingJobDto>> GetRecommendationsAsync(
        GetMatchingJobsQuery query,
        CancellationToken cancellationToken = default)
    {
        // 1. Tải danh sách công việc Active đã qua bộ lọc
        var activeJobs = await _jobRepository.GetActiveJobsAsync(cancellationToken);
        if (activeJobs.Count == 0) return Array.Empty<MatchingJobDto>();

        // 2. Tải tùy chọn Preferences, lịch cá nhân và các ca đã chốt (CONFIRMED) của ứng viên
        JobSeekerPreference? prefs = null;
        var preferredCatIds = new HashSet<int>();
        var weeklySchedules = (IReadOnlyList<JobSeekerSchedule>)Array.Empty<JobSeekerSchedule>();
        var specificBusyDates = (IReadOnlyList<JobSeekerSpecificBusyDate>)Array.Empty<JobSeekerSpecificBusyDate>();
        var confirmedApps = new List<CampusJob.Domain.Entities.Application>();
        var confirmedShifts = (IReadOnlyList<JobTimeSlot>)Array.Empty<JobTimeSlot>();

        var seekerLocation = new GeoLocation(query.Latitude, query.Longitude);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now.AddHours(7)); // Giờ Việt Nam (UTC+7)

        if (!string.IsNullOrWhiteSpace(query.JobSeekerId))
        {
            prefs = await _jobSeekerRepository.GetPreferencesAsync(query.JobSeekerId, cancellationToken);
            var preferredCategories = await _jobSeekerRepository.GetPreferredCategoriesWithDetailAsync(query.JobSeekerId, cancellationToken);
            preferredCatIds = preferredCategories.Select(pc => pc.CategoryId).ToHashSet();

            weeklySchedules = await _jobSeekerRepository.GetWeeklySchedulesWithSlotsAsync(query.JobSeekerId, cancellationToken);
            specificBusyDates = await _jobSeekerRepository.GetUpComingSpecificBusyDateAsync(query.JobSeekerId, today, cancellationToken);

            if (_applicationRepository != null)
            {
                var seekerApps = await _applicationRepository.GetBySeekerIdAsync(query.JobSeekerId, cancellationToken);
                confirmedApps = seekerApps.Where(a=>a.Status == ApplicationStatus.Confirmed).ToList();
                confirmedShifts = seekerApps
                    .Where(a => a.Status == ApplicationStatus.Confirmed && a.JobTimeSlot != null && a.JobTimeSlot.WorkDate >= today)
                    .Select(a => a.JobTimeSlot!)
                    .ToList();
            }

            if (seekerLocation.Latitude == 0 && seekerLocation.Longitude == 0)
            {
                var profile = await _jobSeekerRepository.GetProfileWorkspaceAsync(query.JobSeekerId, cancellationToken);
                if (profile?.Location != null)
                {
                    seekerLocation = new GeoLocation(profile.Location.Y, profile.Location.X);
                }
            }
        }

        // Chuẩn bị thông số trọng số
        var maxDistanceKm = (double)(prefs?.MaxDistanceKm ?? 10.0m);
        var weightDist = (double)(prefs?.WeightDistance ?? 1.0m);
        var weightSal = (double)(prefs?.WeightSalary ?? 1.0m);
        var weightCat = (double)(prefs?.WeightCategory ?? 1.0m);
        var weightSched = (double)(prefs?.WeightSchedule ?? 1.0m);
        var expectedSalary = prefs?.ExpectedSalaryMin ?? query.PreferredSalary;

        var results = new List<MatchingJobDto>();

        foreach (var job in activeJobs)
        {
            var isRemote = job.IsRemote;
            job.JobTimeSlots = job.JobTimeSlots.Where(s=> !confirmedApps.Any(a=>ApplicationWorkSchedule.Overlaps(new(){Job=job,JobId=job.Id,JobTimeSlot=s,JobTimeSlotId=s.Id},a))).ToList();
            job.RecurringShifts = job.RecurringShifts.Where(s=>OfferDeadlinePolicy.GetMaximumDeadlineUtc(new(){Job=job,JobId=job.Id,JobRecurringShift=s,JobRecurringShiftId=s.Id},now).HasValue && !confirmedApps.Any(a=>ApplicationWorkSchedule.Overlaps(new(){Job=job,JobId=job.Id,JobRecurringShift=s,JobRecurringShiftId=s.Id},a))).ToList();
            if (CampusJob.Application.Features.Jobs.JobAvailability.Count(job,now)<=0) continue;
            var jobLocation = job.Location != null ? new GeoLocation(job.Location.Y, job.Location.X) : new GeoLocation(0, 0);
            var hasLocationInfo = (seekerLocation.Latitude != 0 || seekerLocation.Longitude != 0) &&
                                  (jobLocation.Latitude != 0 || jobLocation.Longitude != 0);

            // Bỏ qua tính khoảng cách địa lý nếu công việc là Remote / Làm việc từ xa
            var distanceKm = (isRemote || !hasLocationInfo) ? 0.0 : seekerLocation.CalculateDistanceKm(jobLocation);

            // Hard filter 1: Nếu không phải việc từ xa và xa hơn bán kính tối đa cho phép thì loại bỏ ngay
            if (!isRemote && hasLocationInfo && distanceKm > maxDistanceKm) continue;

            // Kiểm tra trùng ngành nghề
            var isCatMatch = preferredCatIds.Contains(job.CategoryId) ||
                             (query.PreferredCategory != null && string.Equals(job.Category?.Name, query.PreferredCategory, StringComparison.OrdinalIgnoreCase));

            // Tính tỷ lệ rảnh lịch (Availability Ratio) phân nhánh theo 3 loại hình công việc (JobType):
            double availabilityRatio;
            int availableShiftsCount;
            TimeSpan? nextStartTime = null;
            TimeSpan? nextEndTime = null;

            switch (job.JobType)
            {
                case JobType.SpecificShift:
                {
                    // Trường hợp 1: Theo ca cụ thể -> so khớp lịch rảnh theo từng ca trong job.JobTimeSlots
                    availabilityRatio = CalculateAvailabilityRatio(
                        job.JobTimeSlots,
                        weeklySchedules,
                        specificBusyDates,
                        confirmedShifts);

                    // Hard filter 2: Nếu xung đột 100% các ca làm việc thì không gợi ý
                    if (availabilityRatio <= 0.0 && job.JobTimeSlots.Count > 0) continue;

                    var nextShift = job.JobTimeSlots
                        .Where(s => s.WorkDate >= today)
                        .OrderBy(s => s.WorkDate)
                        .ThenBy(s => s.StartTime)
                        .FirstOrDefault()
                        ?? job.JobTimeSlots
                            .OrderBy(s => s.WorkDate)
                            .ThenBy(s => s.StartTime)
                            .FirstOrDefault();

                    availableShiftsCount = job.JobTimeSlots.Count(s =>
                    {
                        var occupied = s.Applications != null
                            ? s.Applications.Count(a =>
                                a.Status == ApplicationStatus.Confirmed ||
                                (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > now))
                            : 0;
                        return s.Vacancies > occupied;
                    });
                    nextStartTime = nextShift?.StartTime;
                    nextEndTime = nextShift?.EndTime;
                    break;
                }

                case JobType.RecurringParttime:
                {
                    // Trường hợp 2: Part-time định kỳ tuần -> kiểm tra từng nhóm ca trong job.RecurringShifts
                    availabilityRatio = CalculateRecurringAvailabilityRatio(
                        job.RecurringShifts,
                        weeklySchedules,
                        specificBusyDates,
                        confirmedShifts,
                        now);

                    // Hard filter 2: Nếu xung đột toàn bộ các nhóm ca còn chỗ thì không gợi ý
                    if (availabilityRatio <= 0.0 && job.RecurringShifts.Count > 0) continue;

                    var availableRecurring = job.RecurringShifts
                        .Where(r => r.EndDate >= today)
                        .Select(r => new { Shift = r, Stats = r.GetCapacityStats(now) })
                        .Where(x => x.Stats.AvailableVacancies > 0)
                        .ToList();

                    availableShiftsCount = availableRecurring.Count;
                    var firstRecurring = availableRecurring.FirstOrDefault()?.Shift ?? job.RecurringShifts.FirstOrDefault();
                    nextStartTime = firstRecurring?.StartTime;
                    nextEndTime = firstRecurring?.EndTime;
                    break;
                }

                case JobType.ProjectDeadline:
                default:
                {
                    // Trường hợp 3: Dự án / Freelance -> BỎ QUA kiểm tra lịch cố định, tính điểm lịch tối đa (100%)
                    availabilityRatio = 1.0;

                    var occupied = job.Applications != null
                        ? job.Applications.Count(a =>
                            a.Status == ApplicationStatus.Confirmed ||
                            (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > now))
                        : 0;
                    availableShiftsCount = Math.Max(0, job.Vacancies - occupied);
                    nextStartTime = null;
                    nextEndTime = null;
                    break;
                }
            }

            var salary = job.Salary ?? 0m;
            var effectiveJobLocation = isRemote ? seekerLocation : jobLocation;

            var scoreExp = _calculator.Calculate(
                seekerLocation,
                effectiveJobLocation,
                salary,
                expectedSalary,
                isCatMatch,
                availabilityRatio,
                weightDistance: isRemote ? 0.0 : weightDist,
                weightSalary: weightSal,
                weightCategory: weightCat,
                weightSchedule: job.JobType == JobType.ProjectDeadline ? 0.0 : weightSched,
                maxDistanceKm: maxDistanceKm);

            // Bổ sung highlight nếu là công việc Online / Từ xa
            if (isRemote)
            {
                var highlights = new List<string>(scoreExp.Highlights);
                if (!highlights.Any(h => h.Contains("từ xa") || h.Contains("Online")))
                {
                    highlights.Insert(0, "Làm việc trực tuyến (Online)");
                }
                scoreExp = scoreExp with { Highlights = highlights, DistanceScore = 1.0 };
            }

            results.Add(new MatchingJobDto(
                JobId: job.Id,
                Title: job.Title,
                CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
                Category: job.Category?.Name ?? string.Empty,
                SalaryPerHour: salary,
                DistanceKm: Math.Round(distanceKm, 2),
                MatchScore: Math.Round(scoreExp.TotalScore * 100, 1), // Thang điểm 0 - 100
                Explanation: scoreExp,
                Urgent: job.Urgent,
                Address: isRemote ? "Làm việc trực tuyến (Online)" : job.Address,
                CompanyAvatarUrl: job.Recruiter?.LogoUrl ?? job.Recruiter?.User?.AvatarUrl,
                AvailableShiftsCount: availableShiftsCount,
                NextStartTime: nextStartTime,
                NextEndTime: nextEndTime,
                JobType: job.JobType,
                IsRemote: job.IsRemote,
                Deadline: job.Deadline
            ));
        }

        // Sắp xếp theo MatchScore giảm dần, nếu bằng điểm thì ưu tiên tin Tuyển gấp (Urgent), và lấy số lượng theo Limit
        return results
            .OrderByDescending(x => x.MatchScore)
            .ThenByDescending(x => x.Urgent)
            .Take(query.Limit)
            .ToList();
    }

    /// <summary>
    /// Đối chiếu các ca làm việc của Job (JobType.SpecificShift) với:
    /// - Các ca làm việc đã chốt (CONFIRMED) của ứng viên
    /// - Lịch nghỉ đột xuất theo ngày (Specific Busy Date)
    /// - Lịch nhận việc cố định trong tuần (Weekly Schedule)
    /// </summary>
    private static double CalculateAvailabilityRatio(
        ICollection<JobTimeSlot> jobSlots,
        IReadOnlyList<JobSeekerSchedule> weeklySchedules,
        IReadOnlyList<JobSeekerSpecificBusyDate> specificBusyDates,
        IReadOnlyList<JobTimeSlot> confirmedShifts)
    {
        if (jobSlots == null || jobSlots.Count == 0) return 1.0;

        int freeSlotsCount = 0;
        foreach (var slot in jobSlots)
        {
            bool isBusy = false;

            // 1. Kiểm tra trùng giờ với ca làm việc ứng viên đã chốt (CONFIRMED) - hỗ trợ ca qua đêm
            if (confirmedShifts.Any(cs =>
                ShiftTimeRules.DoShiftsOverlap(cs.WorkDate, cs.StartTime, cs.EndTime, slot.WorkDate, slot.StartTime, slot.EndTime)))
            {
                isBusy = true;
            }

            // 2. Kiểm tra lịch nghỉ đột xuất (Specific Busy Date)
            if (!isBusy && specificBusyDates.Any(b =>
                b.TimeSlot != null &&
                ShiftTimeRules.DoShiftsOverlap(b.BusyDate, b.TimeSlot.StartTime, b.TimeSlot.EndTime, slot.WorkDate, slot.StartTime, slot.EndTime)))
            {
                isBusy = true;
            }

            // 3. Kiểm tra lịch cố định trong tuần (Weekly Schedule)
            if (!isBusy)
            {
                var dayOfWeek = ToScheduleDay(slot.WorkDate.DayOfWeek);
                var weeklyDaySchedule = weeklySchedules.FirstOrDefault(ws => ws.DayOfWeek == dayOfWeek);
                if (weeklyDaySchedule != null)
                {
                    if (weeklyDaySchedule.JobSeekerBusySlots.Any(bs =>
                        bs.TimeSlot != null &&
                        ShiftTimeRules.DoShiftsOverlap(slot.WorkDate, bs.TimeSlot.StartTime, bs.TimeSlot.EndTime, slot.WorkDate, slot.StartTime, slot.EndTime)))
                    {
                        isBusy = true;
                    }
                }

                // Nếu ca làm việc là ca qua đêm (overnight shift), kiểm tra tiếp phần tràn sang rạng sáng ngày tiếp theo
                if (!isBusy && ShiftTimeRules.IsOvernightShift(slot.StartTime, slot.EndTime))
                {
                    var nextDate = slot.WorkDate.AddDays(1);
                    var nextDayOfWeek = ToScheduleDay(nextDate.DayOfWeek);
                    var nextDaySchedule = weeklySchedules.FirstOrDefault(ws => ws.DayOfWeek == nextDayOfWeek);
                    if (nextDaySchedule != null)
                    {
                        if (nextDaySchedule.JobSeekerBusySlots.Any(bs =>
                            bs.TimeSlot != null &&
                            ShiftTimeRules.DoShiftsOverlap(nextDate, bs.TimeSlot.StartTime, bs.TimeSlot.EndTime, slot.WorkDate, slot.StartTime, slot.EndTime)))
                        {
                            isBusy = true;
                        }
                    }
                }
            }

            if (!isBusy)
            {
                freeSlotsCount++;
            }
        }

        return (double)freeSlotsCount / jobSlots.Count;
    }

    /// <summary>
    /// Đối chiếu các nhóm ca định kỳ của Job (JobType.RecurringParttime) với:
    /// - DaysOfWeek JSON (1=T2..7=CN) và khoảng thời gian StartTime - EndTime
    /// - Lịch bận cố định trong tuần (Weekly Schedule)
    /// - Lịch nghỉ đột xuất (Specific Busy Date)
    /// - Các ca làm việc đã chốt (CONFIRMED)
    /// </summary>
    private static double CalculateRecurringAvailabilityRatio(
        ICollection<JobRecurringShift> recurringShifts,
        IReadOnlyList<JobSeekerSchedule> weeklySchedules,
        IReadOnlyList<JobSeekerSpecificBusyDate> specificBusyDates,
        IReadOnlyList<JobTimeSlot> confirmedShifts,
        DateTime nowUtc)
    {
        if (recurringShifts == null || recurringShifts.Count == 0) return 1.0;

        double bestRatio = 0.0;
        bool anyShiftChecked = false;

        foreach (var rShift in recurringShifts)
        {
            var (_, _, available) = rShift.GetCapacityStats(nowUtc);
            if (available <= 0) continue;

            anyShiftChecked = true;
            var days = ParseDaysOfWeekJson(rShift.DaysOfWeek);
            if (days.Count == 0) continue;

            int freeDaysCount = 0;
            foreach (var dayNum in days)
            {
                var scheduleDay = IntegerToScheduleDay(dayNum);
                bool isDayBusy = false;

                // 1. Kiểm tra lịch bận cố định trong tuần của sinh viên vào thứ này
                var daySched = weeklySchedules.FirstOrDefault(ws => ws.DayOfWeek == scheduleDay);
                if (daySched != null)
                {
                    if (daySched.JobSeekerBusySlots.Any(bs =>
                        bs.TimeSlot != null &&
                        ShiftTimeRules.DoTimesOverlap(bs.TimeSlot.StartTime, bs.TimeSlot.EndTime, rShift.StartTime, rShift.EndTime)))
                    {
                        isDayBusy = true;
                    }
                }

                // Nếu ca là ca qua đêm (overnight shift), kiểm tra tiếp ngày hôm sau
                if (!isDayBusy && ShiftTimeRules.IsOvernightShift(rShift.StartTime, rShift.EndTime))
                {
                    var nextDayNum = (dayNum % 7) + 1;
                    var nextScheduleDay = IntegerToScheduleDay(nextDayNum);
                    var nextDaySched = weeklySchedules.FirstOrDefault(ws => ws.DayOfWeek == nextScheduleDay);
                    if (nextDaySched != null)
                    {
                        if (nextDaySched.JobSeekerBusySlots.Any(bs =>
                            bs.TimeSlot != null &&
                            ShiftTimeRules.DoTimesOverlap(bs.TimeSlot.StartTime, bs.TimeSlot.EndTime, TimeSpan.Zero, rShift.EndTime)))
                        {
                            isDayBusy = true;
                        }
                    }
                }

                // 2. Kiểm tra xung đột với các ca đã chốt (CONFIRMED) trong khoảng thời gian [rShift.StartDate, rShift.EndDate]
                if (!isDayBusy && confirmedShifts.Count > 0)
                {
                    var targetDotNetDow = dayNum == 7 ? DayOfWeek.Sunday : (DayOfWeek)dayNum;
                    if (confirmedShifts.Any(cs =>
                        cs.WorkDate >= rShift.StartDate &&
                        cs.WorkDate <= rShift.EndDate &&
                        cs.WorkDate.DayOfWeek == targetDotNetDow &&
                        ShiftTimeRules.DoTimesOverlap(cs.StartTime, cs.EndTime, rShift.StartTime, rShift.EndTime)))
                    {
                        isDayBusy = true;
                    }
                }

                // 3. Kiểm tra với lịch nghỉ đột xuất (Specific Busy Date)
                if (!isDayBusy && specificBusyDates.Count > 0)
                {
                    var targetDotNetDow = dayNum == 7 ? DayOfWeek.Sunday : (DayOfWeek)dayNum;
                    if (specificBusyDates.Any(b =>
                        b.BusyDate >= rShift.StartDate &&
                        b.BusyDate <= rShift.EndDate &&
                        b.BusyDate.DayOfWeek == targetDotNetDow &&
                        b.TimeSlot != null &&
                        ShiftTimeRules.DoTimesOverlap(b.TimeSlot.StartTime, b.TimeSlot.EndTime, rShift.StartTime, rShift.EndTime)))
                    {
                        isDayBusy = true;
                    }
                }

                if (!isDayBusy)
                {
                    freeDaysCount++;
                }
            }

            var ratio = (double)freeDaysCount / days.Count;
            // Theo tài liệu bàn giao: Nếu ứng viên rảnh tất cả các ngày trong ca định kỳ còn chỗ -> Đạt điểm lịch tối đa (1.0)
            if (ratio >= 1.0)
            {
                return 1.0;
            }
            if (ratio > bestRatio)
            {
                bestRatio = ratio;
            }
        }

        return anyShiftChecked ? bestRatio : 0.0;
    }

    private static List<int> ParseDaysOfWeekJson(string? json)
    {
        var result = new List<int>();
        if (string.IsNullOrWhiteSpace(json)) return result;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in doc.RootElement.EnumerateArray())
                {
                    if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var d) && d >= 1 && d <= 7)
                    {
                        result.Add(d);
                    }
                }
            }
        }
        catch
        {
            // Bỏ qua nếu json không hợp lệ
        }

        return result;
    }

    private static ScheduleDay IntegerToScheduleDay(int dayNumber) => dayNumber switch
    {
        1 => ScheduleDay.Monday,
        2 => ScheduleDay.Tuesday,
        3 => ScheduleDay.Wednesday,
        4 => ScheduleDay.Thursday,
        5 => ScheduleDay.Friday,
        6 => ScheduleDay.Saturday,
        7 => ScheduleDay.Sunday,
        _ => ScheduleDay.Monday
    };

    private static ScheduleDay ToScheduleDay(DayOfWeek dow) => dow switch
    {
        DayOfWeek.Monday => ScheduleDay.Monday,
        DayOfWeek.Tuesday => ScheduleDay.Tuesday,
        DayOfWeek.Wednesday => ScheduleDay.Wednesday,
        DayOfWeek.Thursday => ScheduleDay.Thursday,
        DayOfWeek.Friday => ScheduleDay.Friday,
        DayOfWeek.Saturday => ScheduleDay.Saturday,
        DayOfWeek.Sunday => ScheduleDay.Sunday,
        _ => ScheduleDay.Monday
    };
}
