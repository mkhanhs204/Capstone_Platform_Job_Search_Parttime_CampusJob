using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Preferences.DTOs;

namespace CampusJob.Application.Features.Preferences.Queries.GetMyPreferences;

public class GetMyPreferencesHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;

    public GetMyPreferencesHandler(ICurrentUser currentUser, IJobSeekerRepository jobSeekerRepository)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
    }

    public async Task<Result<JobSeekerPreferencesDto>> HandleAsync(GetMyPreferencesQuery query, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var preference = await _jobSeekerRepository.GetPreferencesAsync(userId, cancellationToken);

        var preferredCategories = await _jobSeekerRepository.GetPreferredCategoriesWithDetailAsync(userId, cancellationToken);

        var allCategories = await _jobSeekerRepository.GetAllCategoriesAsync(cancellationToken);

        var preferredDtos = preferredCategories.Select(pc => new PreferredCategoryItemDto(pc.CategoryId, pc.Category.Name)).ToList();

        var availableDtos = allCategories.Select(c => new CategoryOptionDto(c.Id, c.Name, c.Description)).ToList();

        // Nếu sinh viên chưa từng lưu cấu hình, trả về giá trị mặc định chuẩn theo SDD
        var dto = new JobSeekerPreferencesDto(
            JobSeekerId: userId,
            ExpectedSalaryMin: preference?.ExpectedSalaryMin,
            MaxDistanceKm: preference?.MaxDistanceKm ?? 10.00m,
            WeightDistance: preference?.WeightDistance ?? 1.00m,
            WeightSalary: preference?.WeightSalary ?? 1.00m,
            WeightCategory: preference?.WeightCategory ?? 1.00m,
            PreferredCategories: preferredDtos,
            AvailableCategories: availableDtos,
            WeightSchedule: preference?.WeightSchedule ?? 1.00m,
            HighMatchAlertEnabled: preference?.HighMatchAlertEnabled ?? false,
            HighMatchAlertThreshold: preference?.HighMatchAlertThreshold ?? JobSeekerPreferenceRules.DefaultAlertThreshold
        );

        return Result<JobSeekerPreferencesDto>.Success(dto);
    }
}
