using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobSeekerRepository : IJobSeekerRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobSeekerRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<JobSeeker?> GetProfileWorkspaceAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers
            .AsNoTracking()
            .AsSplitQuery()
            .Include(jobSeeker => jobSeeker.User)
            .Include(jobSeeker => jobSeeker.JobSeekerSkills)
                .ThenInclude(jobSeekerSkill => jobSeekerSkill.Skill)
            .Include(jobSeeker => jobSeeker.JobSeekerPortfolioMedia)
            .Include(jobSeeker => jobSeeker.JobSeekerCv)
            .Include(jobSeeker => jobSeeker.WorkExperiences).ThenInclude(e => e.Evidence)
            .SingleOrDefaultAsync(jobSeeker => jobSeeker.Id == jobSeekerId, cancellationToken);
    }

    public async Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers
            .SingleOrDefaultAsync(jobSeeker => jobSeeker.Id == jobSeekerId, cancellationToken);
    }

    public async Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers.AsNoTracking().AnyAsync(js => js.Id == jobSeekerId, cancellationToken);
    }

    public async Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.JobSeekerId == jobSeekerId, cancellationToken);
    }

    public async Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerPreferredCategories.AsNoTracking().Include(pc => pc.Category)
                                                                            .Where(pc => pc.JobSeekerId == jobSeekerId)
                                                                            .OrderBy(pc => pc.CategoryId)
                                                                            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories.AsNoTracking().OrderBy(c => c.Id).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default)
    {
        if (categoryIds.Count == 0)
        {
            return Array.Empty<Category>();
        }

        return await _dbContext.Categories.AsNoTracking()
                                          .Where(c => categoryIds.Contains(c.Id))
                                          .OrderBy(c => c.Id)
                                          .ToListAsync(cancellationToken);
    }

    public async Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default)
    {
        var existingPref = await _dbContext.JobSeekerPreferences.FirstOrDefaultAsync(p => p.JobSeekerId == preference.JobSeekerId, cancellationToken);

        if (existingPref == null)
        {
            await _dbContext.JobSeekerPreferences.AddAsync(preference, cancellationToken);
        }
        else
        {
            existingPref.ExpectedSalaryMin = preference.ExpectedSalaryMin;
            existingPref.MaxDistanceKm = preference.MaxDistanceKm;
            existingPref.WeightDistance = preference.WeightDistance;
            existingPref.WeightSalary = preference.WeightSalary;
            existingPref.WeightCategory = preference.WeightCategory;
            existingPref.WeightSchedule = preference.WeightSchedule;
            existingPref.HighMatchAlertEnabled = preference.HighMatchAlertEnabled;
            existingPref.HighMatchAlertThreshold = preference.HighMatchAlertThreshold;
        }

        var desiredCategoryIds = preferredCategoryIds.Distinct().ToHashSet();
        var existingCategories = await _dbContext.JobSeekerPreferredCategories
            .Where(pc => pc.JobSeekerId == preference.JobSeekerId)
            .ToListAsync(cancellationToken);

        var toRemove = existingCategories
            .Where(pc => !desiredCategoryIds.Contains(pc.CategoryId))
            .ToList();
        if (toRemove.Count > 0)
        {
            _dbContext.JobSeekerPreferredCategories.RemoveRange(toRemove);
        }

        var existingCategoryIdSet = existingCategories.Select(pc => pc.CategoryId).ToHashSet();
        foreach (var categoryId in desiredCategoryIds)
        {
            if (!existingCategoryIdSet.Contains(categoryId))
            {
                await _dbContext.JobSeekerPreferredCategories.AddAsync(new JobSeekerPreferredCategory
                {
                    JobSeekerId = preference.JobSeekerId,
                    CategoryId = categoryId
                }, cancellationToken);
            }
        }
    }

    public async Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default)
    {
        var allSlots = await _dbContext.TimeSlots.AsNoTracking().OrderBy(ts => ts.StartTime).ThenBy(ts => ts.EndTime).ToListAsync(cancellationToken);

        // Chỉ lấy các khung giờ tròn 60 phút (bao gồm cả khung giờ đêm 23:00 -> 24:00 / 00:00)
        return allSlots.Where(ts => ts.StartTime.Minutes == 0 && ts.StartTime.Seconds == 0 && (
            (ts.EndTime - ts.StartTime) == TimeSpan.FromHours(1) ||
            (ts.StartTime == TimeSpan.FromHours(23) && (ts.EndTime == TimeSpan.FromHours(24) || ts.EndTime == TimeSpan.Zero))
        )).ToList();
    }

    public async Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerSchedules.AsNoTracking().Include(s => s.JobSeekerBusySlots).ThenInclude(bs => bs.TimeSlot)
                                                                    .Where(s => s.JobSeekerId == jobSeekerId)
                                                                    .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerSpecificBusyDates.AsNoTracking()
                                                          .Include(d => d.TimeSlot)
                                                          .Where(d => d.JobSeekerId == jobSeekerId && d.BusyDate >= fromDate)
                                                          .OrderBy(d => d.BusyDate)
                                                          .ThenBy(d => d.TimeSlot.StartTime)
                                                          .ToListAsync(cancellationToken);
    }

    public async Task ReplaceWeeklyScheduleAsync(
       string jobSeekerId,
       IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay,
       CancellationToken cancellationToken = default)
    {
        var existingSchedules = await _dbContext.JobSeekerSchedules
            .Include(s => s.JobSeekerBusySlots)
            .Where(s => s.JobSeekerId == jobSeekerId)
            .ToListAsync(cancellationToken);
        var scheduleMap = existingSchedules.ToDictionary(s => s.DayOfWeek);

        foreach (var (day, slotIds) in busySlotsByDay)
        {
            var desiredSlotIds = slotIds.Distinct().ToHashSet();
            if (!scheduleMap.TryGetValue(day, out var scheduleEntity))
            {
                if (desiredSlotIds.Count == 0)
                    continue;

                scheduleEntity = new JobSeekerSchedule
                {
                    JobSeekerId = jobSeekerId,
                    DayOfWeek = day,
                    JobSeekerBusySlots = desiredSlotIds
                        .Select(slotId => new JobSeekerBusySlot { TimeSlotId = slotId })
                        .ToList()
                };
                await _dbContext.JobSeekerSchedules.AddAsync(scheduleEntity, cancellationToken);
            }
            else
            {
                // Set-diff để tránh xung đột EF Core ChangeTracker với composite PK (ScheduleId, TimeSlotId)
                var toRemove = scheduleEntity.JobSeekerBusySlots
                    .Where(bs => !desiredSlotIds.Contains(bs.TimeSlotId))
                    .ToList();
                if (toRemove.Count > 0)
                {
                    _dbContext.JobSeekerBusySlots.RemoveRange(toRemove);
                    foreach (var removed in toRemove)
                    {
                        scheduleEntity.JobSeekerBusySlots.Remove(removed);
                    }
                }

                var existingSlotIds = scheduleEntity.JobSeekerBusySlots
                    .Select(bs => bs.TimeSlotId)
                    .ToHashSet();
                foreach (var slotId in desiredSlotIds)
                {
                    if (!existingSlotIds.Contains(slotId))
                    {
                        scheduleEntity.JobSeekerBusySlots.Add(new JobSeekerBusySlot
                        {
                            ScheduleId = scheduleEntity.Id,
                            TimeSlotId = slotId
                        });
                    }
                }
            }
        }

        // Xóa sạch các ô bận của các thứ bị bỏ sót khỏi payload mới
        foreach (var scheduleEntity in existingSchedules)
        {
            if (!busySlotsByDay.ContainsKey(scheduleEntity.DayOfWeek) && scheduleEntity.JobSeekerBusySlots.Count > 0)
            {
                _dbContext.JobSeekerBusySlots.RemoveRange(scheduleEntity.JobSeekerBusySlots);
                scheduleEntity.JobSeekerBusySlots.Clear();
            }
        }
    }

    public async Task<TimeSlot> GetOrCreateTimeSlotAsync(
        TimeSpan startTime,
        TimeSpan endTime,
        CancellationToken cancellationToken = default)
    {
        var existingSlot = await _dbContext.TimeSlots
            .FirstOrDefaultAsync(
                ts => ts.StartTime == startTime && ts.EndTime == endTime,
                cancellationToken);

        if (existingSlot != null)
            return existingSlot;

        var newSlot = new TimeSlot
        {
            StartTime = startTime,
            EndTime = endTime
        };

        await _dbContext.TimeSlots.AddAsync(newSlot, cancellationToken);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return newSlot;
        }
        catch (DbUpdateException)
        {
            // Xu ly race condition trung unique index uq_time_slot (StartTime, EndTime) khi 2 request dong thoi tao cung khung gio
            _dbContext.Entry(newSlot).State = EntityState.Detached;
            var racedSlot = await _dbContext.TimeSlots
                .FirstOrDefaultAsync(
                    ts => ts.StartTime == startTime && ts.EndTime == endTime,
                    cancellationToken);

            if (racedSlot != null)
                return racedSlot;

            throw;
        }
    }

    public async Task<bool> SpecificBusyDateExistsAsync(
        string jobSeekerId,
        DateOnly busyDate,
        long timeSlotId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerSpecificBusyDates
            .AsNoTracking()
            .AnyAsync(
                d => d.JobSeekerId == jobSeekerId &&
                     d.BusyDate == busyDate &&
                     d.TimeSlotId == timeSlotId,
                cancellationToken);
    }

    public async Task AddSpecificBusyDateAsync(
        JobSeekerSpecificBusyDate entity,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.JobSeekerSpecificBusyDates.AddAsync(entity, cancellationToken);
    }

    public async Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(
        long id,
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerSpecificBusyDates
            .FirstOrDefaultAsync(
                d => d.Id == id && d.JobSeekerId == jobSeekerId,
                cancellationToken);
    }

    public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity)
    {
        _dbContext.JobSeekerSpecificBusyDates.Remove(entity);
    }
}
