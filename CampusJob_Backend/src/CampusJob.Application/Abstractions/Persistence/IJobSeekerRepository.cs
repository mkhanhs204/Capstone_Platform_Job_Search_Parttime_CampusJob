using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerRepository
{
    Task<JobSeeker?> GetProfileWorkspaceAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default);

    Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default);

    Task ReplaceWeeklyScheduleAsync(
        string jobSeekerId,
        IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay,
        CancellationToken cancellationToken = default);

    Task<TimeSlot> GetOrCreateTimeSlotAsync(
        TimeSpan startTime,
        TimeSpan endTime,
        CancellationToken cancellationToken = default);

    Task<bool> SpecificBusyDateExistsAsync(
        string jobSeekerId,
        DateOnly busyDate,
        long timeSlotId,
        CancellationToken cancellationToken = default);

    Task AddSpecificBusyDateAsync(
        JobSeekerSpecificBusyDate entity,
        CancellationToken cancellationToken = default);

    Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(
        long id,
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity);
}
