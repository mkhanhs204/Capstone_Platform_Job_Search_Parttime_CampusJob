using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.Queries.GetMyApplications;

public sealed record GetMyApplicationsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    ApplicationStatus? Status = null,
    long? JobId = null);
