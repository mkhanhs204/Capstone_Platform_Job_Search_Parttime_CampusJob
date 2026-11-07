namespace CampusJob.Application.Features.Applications.Queries.GetApplicationCvAccess;

public sealed record GetApplicationCvAccessQuery(long ApplicationId, bool Download = false);
