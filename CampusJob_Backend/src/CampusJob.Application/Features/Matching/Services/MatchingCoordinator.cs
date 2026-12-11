using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Jobs;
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
        // 1. Tải tùy chọn Preferences, vị trí, lịch cá nhân và các ca đã chốt (CONFIRMED) của ứng viên trước
        JobSeekerPreference? prefs = null;
        var preferredCatIds = new HashSet<int>();
        var weeklySchedules = (IReadOnlyList<JobSeekerSchedule>)Array.Empty<JobSeekerSchedule>();
        var specificBusyDates = (IReadOnlyList<JobSeekerSpecificBusyDate>)Array.Empty<JobSeekerSpecificBusyDate>();
        var confirmedApps = new List<CampusJob.Domain.Entities.Application>();
        var confirmedShifts = (IReadOnlyList<JobTimeSlot>)Array.Empty<JobTimeSlot>();
        var activeAppliedProjectJobIds = new HashSet<long>();

        GeoLocation? seekerLocation = (query.Latitude.HasValue && query.Longitude.HasValue && (query.Latitude.Value != 0 || query.Longitude.Value != 0))
            ? new GeoLocation(query.Latitude.Value, query.Longitude.Value)
            : null;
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
                confirmedApps = seekerApps.Where(a => a.Status == ApplicationStatus.Confirmed).ToList();
                confirmedShifts = seekerApps
                    .Where(a => a.Status == ApplicationStatus.Confirmed && a.JobTimeSlot != null && a.JobTimeSlot.WorkDate >= today)
                    .Select(a => a.JobTimeSlot!)
                    .ToList();
                activeAppliedProjectJobIds = seekerApps
                    .Where(a => (a.Job?.JobType == JobType.ProjectDeadline || (a.JobTimeSlotId == null && a.JobRecurringShiftId == null))
                                && a.Status is ApplicationStatus.Pending
                                    or ApplicationStatus.Offered
                                    or ApplicationStatus.Confirmed
                                    or ApplicationStatus.Completed)
                    .Select(a => a.JobId)
                    .ToHashSet();
            }

            if (seekerLocation == null)
            {
                var profile = await _jobSeekerRepository.GetProfileWorkspaceAsync(query.JobSeekerId, cancellationToken);
                if (profile?.Location != null && (profile.Location.X != 0 || profile.Location.Y != 0))
                {
                    seekerLocation = new GeoLocation(profile.Location.Y, profile.Location.X);
                }
            }
        }

        // Không gán tọa độ giả mặc định (ví dụ Hồ Gươm) khi ứng viên chưa cập nhật vị trí;
        // giữ trạng thái thiếu tọa độ để bỏ qua lọc cứng bán kính và re-normalize W_distance = 0.
        var isSeekerLocationMissing = seekerLocation == null;
        var effectiveSeekerLocation = seekerLocation ?? new GeoLocation(0, 0);

        // Chuẩn bị thông số trọng số
        var maxDistanceKm = (double)(prefs?.MaxDistanceKm ?? 10.0m);
        if (maxDistanceKm <= 0) maxDistanceKm = 10.0;
        var weightDist = (double)(prefs?.WeightDistance ?? 1.0m);
        var weightSal = (double)(prefs?.WeightSalary ?? 1.0m);
        var weightCat = (double)(prefs?.WeightCategory ?? 1.0m);
        var weightSched = (double)(prefs?.WeightSchedule ?? 1.0m);
        var expectedSalary = prefs?.ExpectedSalaryMin ?? query.PreferredSalary;
        var hasPreferredCategories = preferredCatIds.Count > 0 || !string.IsNullOrWhiteSpace(query.PreferredCategory);
        // Phân biệt tài khoản mới chưa từng lưu lịch mong muốn nhận việc (0 bản ghi trong JobSeekerSchedules)
        // với tài khoản đã chủ động thiết lập lịch nhận việc (hoặc có ngày nghỉ đột xuất / ca đã chốt).
        var isSeekerScheduleMissing = weeklySchedules.Count == 0 && specificBusyDates.Count == 0;
        var hasConfiguredSchedule = !isSeekerScheduleMissing || confirmedShifts.Count > 0;

        // 2. Tải danh sách công việc ứng viên (nếu chưa có tọa độ seeker thì truyền 0,0 để SQL không cắt theo bán kính giả)
        var candidateLimit = Math.Clamp(query.Limit * 20, 200, 500);
        var activeJobs = await _jobRepository.GetCandidateJobsForMatchingAsync(
            effectiveSeekerLocation.Latitude,
            effectiveSeekerLocation.Longitude,
            maxDistanceKm,
            candidateLimit,
            cancellationToken);
        if (activeJobs.Count == 0) return Array.Empty<MatchingJobDto>();

        var results = new List<MatchingJobDto>();

        foreach (var job in activeJobs)
        {
            // Bỏ qua công việc ProjectDeadline mà ứng viên đã có đơn ứng tuyển/được nhận đang hoạt động
            if (job.JobType == JobType.ProjectDeadline && activeAppliedProjectJobIds.Contains(job.Id))
                continue;

            // Tính lương quy đổi theo giờ TRƯỚC khi lọc bớt các ca đã đầy/trùng để không làm sai lệch số giờ/ngày của lương Daily/Shift
            var equivalentHourlyRate = SalaryNormalizer.CalculateEquivalentHourlyRate(job);
            var salaryDisplay = SalaryNormalizer.FormatSalary(job.Salary, job.SalaryType);

            // Lọc ca còn chỗ & không trùng ca đã chốt trên bản sao cục bộ (không mutate job.JobTimeSlots / job.RecurringShifts)
            var eligibleTimeSlots = job.JobTimeSlots.Where(slot => JobAvailability.Remaining(new(){Job=job,JobId=job.Id,JobTimeSlot=slot,JobTimeSlotId=slot.Id},now)>0 &&
                !confirmedApps.Any(a => ApplicationWorkSchedule.Overlaps(new(){Job=job,JobId=job.Id,JobTimeSlot=slot,JobTimeSlotId=slot.Id},a))).ToList();
            var eligibleRecurringShifts = job.RecurringShifts.Where(group => JobAvailability.Remaining(new(){Job=job,JobId=job.Id,JobRecurringShift=group,JobRecurringShiftId=group.Id},now)>0 &&
                !confirmedApps.Any(a => ApplicationWorkSchedule.Overlaps(new(){Job=job,JobId=job.Id,JobRecurringShift=group,JobRecurringShiftId=group.Id},a))).ToList();

            var eligibleCapacityCount = job.JobType switch
            {
                JobType.SpecificShift => eligibleTimeSlots.Count,
                JobType.RecurringParttime => eligibleRecurringShifts.Count,
                _ => JobAvailability.Count(job, now)
            };
            if (eligibleCapacityCount <= 0) continue;

            var isRemote = job.IsRemote;
            var jobLocation = job.Location != null ? new GeoLocation(job.Location.Y, job.Location.X) : new GeoLocation(0, 0);
            var hasLocationInfo = !isSeekerLocationMissing &&
                                  (jobLocation.Latitude != 0 || jobLocation.Longitude != 0);

            // Bỏ qua tính khoảng cách địa lý nếu công việc là Remote / Làm việc từ xa hoặc thiếu tọa độ
            var distanceKm = (isRemote || !hasLocationInfo) ? 0.0 : effectiveSeekerLocation.CalculateDistanceKm(jobLocation);

            // Hard filter 1: Nếu không phải việc từ xa và có đủ tọa độ mà xa hơn bán kính tối đa cho phép thì loại bỏ ngay
            if (!isRemote && hasLocationInfo && distanceKm > maxDistanceKm) continue;

            // Kiểm tra trùng ngành nghề (chỉ áp dụng khi ứng viên có chọn ít nhất 1 ngành ưu tiên)
            var isCatMatch = hasPreferredCategories && (
                preferredCatIds.Contains(job.CategoryId) ||
                (query.PreferredCategory != null && string.Equals(job.Category?.Name, query.PreferredCategory, StringComparison.OrdinalIgnoreCase)));

            // Tính tỷ lệ rảnh lịch (Availability Ratio) phân nhánh theo 3 loại hình công việc (JobType):
            double availabilityRatio;
            int availableShiftsCount;
            TimeSpan? nextStartTime = null;
            TimeSpan? nextEndTime = null;

            switch (job.JobType)
            {
                case JobType.SpecificShift:
                {
                    // Trường hợp 1: Theo ca cụ thể -> so khớp lịch rảnh theo từng ca còn chỗ
                    availabilityRatio = CalculateAvailabilityRatio(
                        eligibleTimeSlots,
                        weeklySchedules,
                        specificBusyDates,
                        confirmedShifts);

                    // Hard filter 2: Nếu xung đột 100% các ca làm việc thì không gợi ý
                    if (availabilityRatio <= 0.0 && eligibleTimeSlots.Count > 0) continue;

                    var nextShift = eligibleTimeSlots
                        .Where(s => s.WorkDate >= today)
                        .OrderBy(s => s.WorkDate)
                        .ThenBy(s => s.StartTime)
                        .FirstOrDefault()
                        ?? eligibleTimeSlots
                            .OrderBy(s => s.WorkDate)
                            .ThenBy(s => s.StartTime)
                            .FirstOrDefault();

                    availableShiftsCount = eligibleTimeSlots.Count;
                    nextStartTime = nextShift?.StartTime;
                    nextEndTime = nextShift?.EndTime;
                    break;
                }

                case JobType.RecurringParttime:
                {
                    // Trường hợp 2: Part-time định kỳ tuần -> kiểm tra từng nhóm ca còn chỗ
                    availabilityRatio = CalculateRecurringAvailabilityRatio(
                        eligibleRecurringShifts,
                        weeklySchedules,
                        specificBusyDates,
                        confirmedShifts,
                        now);

                    // Hard filter 2: Nếu xung đột toàn bộ các nhóm ca còn chỗ thì không gợi ý
                    if (availabilityRatio <= 0.0 && eligibleRecurringShifts.Count > 0) continue;

                    availableShiftsCount = eligibleRecurringShifts.Count;
                    var firstRecurring = eligibleRecurringShifts
                        .OrderBy(r => r.StartDate)
                        .ThenBy(r => r.StartTime)
                        .FirstOrDefault();
                    nextStartTime = firstRecurring?.StartTime;
                    nextEndTime = firstRecurring?.EndTime;
                    break;
                }

                case JobType.ProjectDeadline:
                default:
                {
                    // Trường hợp 3: Dự án / Freelance -> BỎ QUA kiểm tra lịch cố định, tính điểm lịch tối đa (100%)
                    availabilityRatio = 1.0;

                    availableShiftsCount = eligibleCapacityCount;
                    nextStartTime = null;
                    nextEndTime = null;
                    break;
                }
            }

            var effectiveJobLocation = (isRemote || !hasLocationInfo) ? effectiveSeekerLocation : jobLocation;
            var isFlexibleSchedule = job.JobType == JobType.ProjectDeadline;

            // Dynamic Weight Re-normalization: loại bỏ tiêu chí không áp dụng khỏi thuật toán chấm điểm
            // (Remote hoặc thiếu tọa độ -> W_distance = 0; ProjectDeadline hoặc chưa thiết lập lịch nhận việc -> W_schedule = 0;
            //  chưa chọn ngành yêu thích -> W_category = 0)
            var effectiveWeightDistance = (isRemote || !hasLocationInfo) ? 0.0 : weightDist;
            var effectiveWeightSchedule = (isFlexibleSchedule || !hasConfiguredSchedule) ? 0.0 : weightSched;
            var effectiveWeightCategory = hasPreferredCategories ? weightCat : 0.0;

            var scoreExp = _calculator.Calculate(
                effectiveSeekerLocation,
                effectiveJobLocation,
                actualSalaryPerHour: equivalentHourlyRate,
                expectedSalaryMin: expectedSalary,
                isMatchingCategory: isCatMatch,
                availabilityRatio: availabilityRatio,
                weightDistance: effectiveWeightDistance,
                weightSalary: weightSal,
                weightCategory: effectiveWeightCategory,
                weightSchedule: effectiveWeightSchedule,
                maxDistanceKm: maxDistanceKm,
                salaryType: job.SalaryType,
                originalSalary: job.Salary,
                isRemote: isRemote,
                isFlexibleSchedule: isFlexibleSchedule,
                hasLocationInfo: hasLocationInfo,
                hasPreferredCategories: hasPreferredCategories,
                isSeekerLocationMissing: isSeekerLocationMissing,
                hasConfiguredSchedule: hasConfiguredSchedule,
                isSeekerScheduleMissing: isSeekerScheduleMissing);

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
                SalaryPerHour: equivalentHourlyRate,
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
                Deadline: job.Deadline.HasValue ? DateTime.SpecifyKind(job.Deadline.Value, DateTimeKind.Utc) : null,
                SalaryType: job.SalaryType,
                Salary: job.Salary,
                SalaryDisplay: salaryDisplay
            ) {
                IsCompanyVerified = job.Recruiter?.IsVerified ?? false,
                VerifiedEmployerType = RecruiterVerificationRules.ToEmployerTypeCode(job.Recruiter?.VerifiedEmployerType),
                VerificationBadgeLabel = RecruiterVerificationRules.GetBadgeLabel(job.Recruiter?.IsVerified ?? false, job.Recruiter?.VerifiedEmployerType)
            });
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
    private static double CalculateAvailabilityRatio(ICollection<JobTimeSlot> jobSlots,
        IReadOnlyList<JobSeekerSchedule> weeklySchedules, IReadOnlyList<JobSeekerSpecificBusyDate> specificBusyDates,
        IReadOnlyList<JobTimeSlot> confirmedShifts)
    {
        if (jobSlots.Count == 0) return 1.0;
        var free = jobSlots.Count(slot => {
            var target = new CampusJob.Domain.Entities.Application { JobTimeSlot = slot };
            return !confirmedShifts.Any(cs => ApplicationWorkSchedule.Overlaps(target,new(){JobTimeSlot=cs})) &&
                !specificBusyDates.Any(b => b.TimeSlot != null && ApplicationWorkSchedule.OverlapsBusyDate(target, b.BusyDate, b.TimeSlot.StartTime, b.TimeSlot.EndTime)) &&
                !WeeklyConflict(target,slot.WorkDate,slot.WorkDate,weeklySchedules);
        });
        return (double)free/jobSlots.Count;
    }

    private static bool WeeklyConflict(CampusJob.Domain.Entities.Application target, DateOnly from, DateOnly to, IReadOnlyList<JobSeekerSchedule> weekly)
        => weekly.Any(ws => ws.JobSeekerBusySlots.Any(bs => bs.TimeSlot != null && ApplicationWorkSchedule.Overlaps(target,
            new(){Job=new Job{JobType=JobType.RecurringParttime},JobRecurringShift=new(){StartDate=from.AddDays(-1),EndDate=to.AddDays(1),
                DaysOfWeek=JsonSerializer.Serialize(new[]{(int)ws.DayOfWeek+1}),StartTime=bs.TimeSlot.StartTime,EndTime=bs.TimeSlot.EndTime}})));


    /// <summary>
    /// Đối chiếu các nhóm ca định kỳ của Job (JobType.RecurringParttime) với:
    /// - DaysOfWeek JSON (1=T2..7=CN) và khoảng thời gian StartTime - EndTime
    /// - Lịch bận cố định trong tuần (Weekly Schedule)
    /// - Lịch nghỉ đột xuất (Specific Busy Date)
    /// - Các ca làm việc đã chốt (CONFIRMED)
    /// </summary>
    private static double CalculateRecurringAvailabilityRatio(ICollection<JobRecurringShift> recurringShifts,
        IReadOnlyList<JobSeekerSchedule> weeklySchedules, IReadOnlyList<JobSeekerSpecificBusyDate> specificBusyDates,
        IReadOnlyList<JobTimeSlot> confirmedShifts, DateTime nowUtc)
    {
        if (recurringShifts.Count == 0) return 1.0;
        var best = 0.0;
        foreach(var group in recurringShifts)
        {
            if(group.GetCapacityStats(nowUtc).AvailableVacancies <= 0)continue;
            var days = ParseDaysOfWeekJson(group.DaysOfWeek);
            if(days.Count == 0)continue;
            var free = days.Count(day => {
                var target = new CampusJob.Domain.Entities.Application { Job=new Job{JobType=JobType.RecurringParttime}, JobRecurringShift=new(){
                    StartDate=group.StartDate,EndDate=group.EndDate,StartTime=group.StartTime,EndTime=group.EndTime,DaysOfWeek=JsonSerializer.Serialize(new[]{day})} };
                return !WeeklyConflict(target,group.StartDate,group.EndDate,weeklySchedules) &&
                    !confirmedShifts.Any(cs=>ApplicationWorkSchedule.Overlaps(target,new(){JobTimeSlot=cs})) &&
                    !specificBusyDates.Any(b=>b.TimeSlot!=null && ApplicationWorkSchedule.OverlapsBusyDate(target, b.BusyDate, b.TimeSlot.StartTime, b.TimeSlot.EndTime));
            });
            best=Math.Max(best,(double)free/days.Count);
        }
        return best;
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
