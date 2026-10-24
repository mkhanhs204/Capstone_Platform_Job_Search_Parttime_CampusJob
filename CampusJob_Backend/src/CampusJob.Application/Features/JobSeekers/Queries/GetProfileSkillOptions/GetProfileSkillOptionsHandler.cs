using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetProfileSkillOptions;

public class GetProfileSkillOptionsHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerSkillRepository _skillRepository;

    public GetProfileSkillOptionsHandler(ICurrentUser currentUser, IJobSeekerSkillRepository skillRepository)
    {
        _currentUser = currentUser;
        _skillRepository = skillRepository;
    }

    public async Task<Result<IReadOnlyList<SkillOptionDto>>> HandleAsync(
        GetProfileSkillOptionsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(_currentUser.UserId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var skills = await _skillRepository.GetAvailableSkillsAsync(cancellationToken);
        IReadOnlyList<SkillOptionDto> options = skills
            .OrderBy(skill => skill.Name)
            .ThenBy(skill => skill.Id)
            .Select(skill => new SkillOptionDto(skill.Id, skill.Name, skill.Description))
            .ToList();

        return Result<IReadOnlyList<SkillOptionDto>>.Success(options);
    }
}
