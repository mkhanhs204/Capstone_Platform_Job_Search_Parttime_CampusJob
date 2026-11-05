using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.Matching.Services;

public class MatchingCoordinator : IMatchingCoordinator
{
    private readonly IJobRepository _jobRepository;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly MatchingScoreCalculator _calculator;

    public MatchingCoordinator(
        IJobRepository jobRepository,
        IJobSeekerRepository jobSeekerRepository)
    {
        _jobRepository = jobRepository;
        _jobSeekerRepository = jobSeekerRepository;
        _calculator = new MatchingScoreCalculator();
    }

    public async Task<IReadOnlyList<MatchingJobDto>> GetRecommendationsAsync(
        GetMatchingJobsQuery query,
        CancellationToken cancellationToken = default)
    {
        // 1. Tải danh sách công việc Active đã qua bộ lọc 07.07
        var activeJobs = await _jobRepository.GetActiveJobsAsync(cancellationToken);
        if (activeJobs.Count == 0) return Array.Empty<MatchingJobDto>();

        // 2. Tải tùy chọn Preferences và lịch bận của ứng viên (nếu có JobSeekerId)
        JobSeekerPreference? prefs = null;
        var preferredCatIds = new HashSet<int>();
        var weeklySchedules = (IReadOnlyList<JobSeekerSchedule>)Array.Empty<JobSeekerSchedule>();
        var specificBusyDates = (IReadOnlyList<JobSeekerSpecificBusyDate>)Array.Empty<JobSeekerSpecificBusyDate>();

        var seekerLocation = new GeoLocation(query.Latitude, query.Longitude);

        if (!string.IsNullOrWhiteSpace(query.JobSeekerId))
        {
            prefs = await _jobSeekerRepository.GetPreferencesAsync(query.JobSeekerId, cancellationToken);
            var preferredCategories = await _jobSeekerRepository.GetPreferredCategoriesWithDetailAsync(query.JobSeekerId, cancellationToken);
            preferredCatIds = preferredCategories.Select(pc => pc.CategoryId).ToHashSet();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            weeklySchedules = await _jobSeekerRepository.GetWeeklySchedulesWithSlotsAsync(query.JobSeekerId, cancellationToken);
            specificBusyDates = await _jobSeekerRepository.GetUpComingSpecificBusyDateAsync(query.JobSeekerId, today, cancellationToken);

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

            // Tính tỷ lệ rảnh lịch (Availability Ratio)
            var availabilityRatio = CalculateAvailabilityRatio(job.JobTimeSlots, weeklySchedules, specificBusyDates);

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
                weightSchedule: 1.0,
                maxDistanceKm: maxDistanceKm);

            results.Add(new MatchingJobDto(
                JobId: job.Id,
                Title: job.Title,
                CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
                Category: job.Category?.Name ?? string.Empty,
                SalaryPerHour: salary,
                DistanceKm: Math.Round(distanceKm, 2),
                MatchScore: Math.Round(scoreExp.TotalScore * 100, 1), // Thang điểm 0 - 100
                Explanation: scoreExp
            ));
        }

        // Sắp xếp theo MatchScore giảm dần và lấy số lượng theo Limit
        return results.OrderByDescending(x => x.MatchScore).Take(query.Limit).ToList();
    }

    /// <summary>
    /// Đối chiếu các ca làm việc của Job với Lịch bận theo tuần và Lịch bận đột xuất của sinh viên
    /// </summary>
    private static double CalculateAvailabilityRatio(
        ICollection<JobTimeSlot> jobSlots,
        IReadOnlyList<JobSeekerSchedule> weeklySchedules,
        IReadOnlyList<JobSeekerSpecificBusyDate> specificBusyDates)
    {
        if (jobSlots == null || jobSlots.Count == 0) return 1.0;

        int freeSlotsCount = 0;
        foreach (var slot in jobSlots)
        {
            bool isBusy = false;

            // 1. Kiểm tra lịch bận đột xuất (Specific Busy Date)
            if (specificBusyDates.Any(b =>
                b.BusyDate == slot.WorkDate &&
                b.TimeSlot != null &&
                slot.StartTime < b.TimeSlot.EndTime &&
                slot.EndTime > b.TimeSlot.StartTime))
            {
                isBusy = true;
            }

            // 2. Kiểm tra lịch bận định kỳ trong tuần (Weekly Schedule)
            if (!isBusy)
            {
                var dayOfWeek = (ScheduleDay)(int)slot.WorkDate.DayOfWeek;
                var weeklyDaySchedule = weeklySchedules.FirstOrDefault(ws => ws.DayOfWeek == dayOfWeek);
                if (weeklyDaySchedule != null)
                {
                    if (weeklyDaySchedule.JobSeekerBusySlots.Any(bs =>
                        bs.TimeSlot != null &&
                        slot.StartTime < bs.TimeSlot.EndTime &&
                        slot.EndTime > bs.TimeSlot.StartTime))
                    {
                        isBusy = true;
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
