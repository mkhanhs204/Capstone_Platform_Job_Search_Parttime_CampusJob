using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperience;

public sealed class GetMyWorkExperienceHandler(ICurrentUser currentUser, IJobSeekerWorkExperienceRepository experiences,
    WorkExperienceValidator validator)
{
    public async Task<Result<WorkExperienceDto>> HandleAsync(GetMyWorkExperienceQuery query, CancellationToken cancellationToken = default)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner))
            throw new AppException(ErrorCode.AuthenticationRequired);
        validator.ValidateId(query.WorkExperienceId);
        var experience = await experiences.GetOwnedAsync(owner, query.WorkExperienceId, false, cancellationToken)
            ?? throw new AppException(ErrorCode.WorkExperienceNotFound);
        return Result<WorkExperienceDto>.Success(WorkExperienceDto.From(experience));
    }
}
