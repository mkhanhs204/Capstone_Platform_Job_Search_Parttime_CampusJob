using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdatePreferences
{
    public class UpdateJobSeekerPreferencesHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobSeekerRepository _jobSeekerRepository;
        private IUnitOfWork _unitOfWork;

        public UpdateJobSeekerPreferencesHandler(ICurrentUser currentUser, IJobSeekerRepository jobSeekerRepository, IUnitOfWork unitOfWork)
        {
            _currentUser = currentUser;
            _jobSeekerRepository = jobSeekerRepository;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<JobSeekerPreferencesDto>> HandleAsync(UpdateJobSeekerPreferencesCommand command, CancellationToken cancellationToken = default)
        {
            var userId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId)) throw new AppException(ErrorCode.AuthenticationRequired);

            JobSeekerScheduleAndPreferenceRules.ValidateUpdatePreferences(command);

            if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken)) throw new AppException(ErrorCode.JobSeekerNotFound);

            var requestedCategoryIds = command.PreferredCategoryIds ?? Array.Empty<int>();

            var selectedCategorie = await _jobSeekerRepository.GetCategoriesByIdsAsync(requestedCategoryIds, cancellationToken);

            if (selectedCategorie.Count != requestedCategoryIds.Count) throw new AppException(ErrorCode.PreferenceInvalidCategoryIds);

            var preferenceEntity = new JobSeekerPreference
            {
                JobSeekerId = userId,
                ExpectedSalaryMin = command.ExpectedSalaryMin.HasValue ? Math.Round(command.ExpectedSalaryMin.Value, 2) : null,
                MaxDistanceKm = Math.Round(command.MaxDistanceKm, 2),
                WeightDistance = Math.Round(command.WeightDistance, 2),
                WeightSalary = Math.Round(command.WeightSalary, 2),
                WeightCategory = Math.Round(command.WeightCategory, 2)
            };

            await _jobSeekerRepository.UpsertPreferencesAsync(preferenceEntity, requestedCategoryIds, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var allCategories = await _jobSeekerRepository.GetAllCategoriesAsync(cancellationToken);

            var preferredDtos = selectedCategorie.Select(c => new PreferredCategoryItemDto(c.Id, c.Name)).ToList();

            var availableDtos = allCategories.Select(c => new CategoryOptionDto(c.Id, c.Name, c.Description)).ToList();

            var resultDto = new JobSeekerPreferencesDto(
            JobSeekerId: userId,
            ExpectedSalaryMin: preferenceEntity.ExpectedSalaryMin,
            MaxDistanceKm: preferenceEntity.MaxDistanceKm,
            WeightDistance: preferenceEntity.WeightDistance,
            WeightSalary: preferenceEntity.WeightSalary,
            WeightCategory: preferenceEntity.WeightCategory,
            PreferredCategories: preferredDtos,
            AvailableCategories: availableDtos
        );
            return Result<JobSeekerPreferencesDto>.Success(resultDto);

        }
    }
}
