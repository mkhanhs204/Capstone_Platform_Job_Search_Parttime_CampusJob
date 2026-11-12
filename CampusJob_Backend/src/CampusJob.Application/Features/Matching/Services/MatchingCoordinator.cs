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
        // 1. Tải danh sách công việc Active đã qua bộ lọc 07.07
        var activeJobs = await _jobRepository.GetActiveJobsAsync(cancellationToken);
        if (activeJobs.Count == 0) return Array.Empty<MatchingJobDto>();

        // 2. Tải tùy chọn Preferences, lịch cá nhân và các ca đã chốt (CONFIRMED) của ứng viên
        JobSeekerPreference? prefs = null;
        var preferredCatIds = new HashSet<int>();
        var weeklySchedules = (IReadOnlyList<JobSeekerSchedule>)Array.Empty<JobSeekerSchedule>();
        var specificBusyDates = (IReadOnlyList<JobSeekerSpecificBusyDate>)Array.Empty<JobSeekerSpecificBusyDate>();
        var confirmedShifts = (IReadOnlyList<JobTimeSlot>)Array.Empty<JobTimeSlot>();

        var seekerLocation = new GeoLocation(query.Latitude, query.Longitude);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now.AddHours(7));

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
            var jobLocation = job.Location != null ? new GeoLocation(job.Location.Y, job.Location.X) : new GeoLocation(0, 0);
            var hasLocationInfo = (seekerLocation.Latitude != 0 || seekerLocation.Longitude != 0) &&
                                  (jobLocation.Latitude != 0 || jobLocation.Longitude != 0);
            var distanceKm = hasLocationInfo ? seekerLocation.CalculateDistanceKm(jobLocation) : 0.0;

            // Hard filter 1: Nếu xa hơn bán kính tối đa cho phép thì loại bỏ ngay (chỉ lọc khi có dữ liệu vị trí)
            if (hasLocationInfo && distanceKm > maxDistanceKm) continue;

            // Kiểm tra trùng ngành nghề
            var isCatMatch = preferredCatIds.Contains(job.CategoryId) ||
                             (query.PreferredCategory != null && string.Equals(job.Category?.Name, query.PreferredCategory, StringComparison.OrdinalIgnoreCase));

            // Tính tỷ lệ rảnh lịch (Availability Ratio) có loại trừ cả những ca làm đã chốt (CONFIRMED)
            var availabilityRatio = CalculateAvailabilityRatio(
                job.JobTimeSlots,
                weeklySchedules,
                specificBusyDates,
                confirmedShifts);

            // Hard filter 2: Nếu xung đột 100% các ca làm việc thì không gợi ý
            if (availabilityRatio <= 0.0 && job.JobTimeSlots.Count > 0) continue;

            var salary = job.Salary ?? 0m;

            var scoreExp = _calculator.Calculate(
                seekerLocation,
                jobLocation,
                salary,
                expectedSalary,
                isCatMatch,
                availabilityRatio,
                weightDistance: weightDist,
                weightSalary: weightSal,
                weightCategory: weightCat,
                weightSchedule: weightSched,
                maxDistanceKm: maxDistanceKm);

            var nextShift = job.JobTimeSlots
                .Where(s => s.WorkDate >= today)
                .OrderBy(s => s.WorkDate)
                .ThenBy(s => s.StartTime)
                .FirstOrDefault()
                ?? job.JobTimeSlots
                    .OrderBy(s => s.WorkDate)
                    .ThenBy(s => s.StartTime)
                    .FirstOrDefault();

            var availableShiftsCount = job.JobTimeSlots.Count(s =>
            {
                var occupied = s.Applications != null
                    ? s.Applications.Count(a =>
                        a.Status == ApplicationStatus.Confirmed ||
                        (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > now))
                    : 0;
                return s.Vacancies > occupied;
            });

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
                Address: job.Address,
                CompanyAvatarUrl: job.Recruiter?.LogoUrl ?? job.Recruiter?.User?.AvatarUrl,
                AvailableShiftsCount: availableShiftsCount,
                NextStartTime: nextShift?.StartTime,
                NextEndTime: nextShift?.EndTime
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
    /// Đối chiếu các ca làm việc của Job với:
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
                var dayOfWeek = (ScheduleDay)(int)slot.WorkDate.DayOfWeek;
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
                    var nextDayOfWeek = (ScheduleDay)(int)nextDate.DayOfWeek;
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
}
