namespace CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;

// The owner is always resolved from ICurrentUser; the client supplies no identity, CV ID or file URL.
public sealed record DeleteCvCommand;
