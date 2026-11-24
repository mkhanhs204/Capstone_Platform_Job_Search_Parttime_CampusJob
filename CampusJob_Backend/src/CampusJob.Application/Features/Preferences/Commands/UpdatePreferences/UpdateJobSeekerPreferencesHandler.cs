using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Preferences.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;

public class UpdateJobSeekerPreferencesHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateJobSeekerPreferencesHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<JobSeekerPreferencesDto>> HandleAsync(
        UpdateJobSeekerPreferencesCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        JobSeekerPreferenceRules.ValidateUpdatePreferences(command);

        if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var requestedCategoryIds = command.PreferredCategoryIds ?? Array.Empty<int>();

        var selectedCategories = await _jobSeekerRepository.GetCategoriesByIdsAsync(requestedCategoryIds, cancellationToken);

        if (selectedCategories.Count != requestedCategoryIds.Count)
            throw new AppException(ErrorCode.PreferenceInvalidCategoryIds);

        var existingPreference = await _jobSeekerRepository.GetPreferencesAsync(userId, cancellationToken);

        var preferenceEntity = new JobSeekerPreference
        {
            JobSeekerId = userId,
            ExpectedSalaryMin = command.ExpectedSalaryMin.HasValue ? JobSeekerPreferenceRules.RoundTwo(command.ExpectedSalaryMin.Value) : null,
            MaxDistanceKm = JobSeekerPreferenceRules.RoundTwo(command.MaxDistanceKm),
            WeightDistance = JobSeekerPreferenceRules.RoundTwo(command.WeightDistance),
            WeightSalary = JobSeekerPreferenceRules.RoundTwo(command.WeightSalary),
            WeightCategory = JobSeekerPreferenceRules.RoundTwo(command.WeightCategory),
            WeightSchedule = JobSeekerPreferenceRules.RoundTwo(command.WeightSchedule),
            HighMatchAlertEnabled = command.HighMatchAlertEnabled ?? existingPreference?.HighMatchAlertEnabled ?? false,
            HighMatchAlertThreshold = command.HighMatchAlertThreshold ?? existingPreference?.HighMatchAlertThreshold ?? JobSeekerPreferenceRules.DefaultAlertThreshold
        };

        await _jobSeekerRepository.UpsertPreferencesAsync(preferenceEntity, requestedCategoryIds, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var allCategories = await _jobSeekerRepository.GetAllCategoriesAsync(cancellationToken);

        var preferredDtos = selectedCategories.Select(c => new PreferredCategoryItemDto(c.Id, c.Name)).ToList();

        var availableDtos = allCategories.Select(c => new CategoryOptionDto(c.Id, c.Name, c.Description)).ToList();

        var resultDto = new JobSeekerPreferencesDto(
            JobSeekerId: userId,
            ExpectedSalaryMin: preferenceEntity.ExpectedSalaryMin,
            MaxDistanceKm: preferenceEntity.MaxDistanceKm,
            WeightDistance: preferenceEntity.WeightDistance,
            WeightSalary: preferenceEntity.WeightSalary,
            WeightCategory: preferenceEntity.WeightCategory,
            PreferredCategories: preferredDtos,
            AvailableCategories: availableDtos,
            WeightSchedule: preferenceEntity.WeightSchedule,
            HighMatchAlertEnabled: preferenceEntity.HighMatchAlertEnabled,
            HighMatchAlertThreshold: preferenceEntity.HighMatchAlertThreshold
        );

        return Result<JobSeekerPreferencesDto>.Success(resultDto);
    }
}
