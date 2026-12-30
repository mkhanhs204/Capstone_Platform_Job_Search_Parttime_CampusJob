namespace CampusJob.Application.Abstractions.ExternalServices;

public interface ICandidateDocumentReader
{
    Task<CandidateDocument> ReadCvAsync(
        string resourceReference,
        string jobSeekerId,
        CancellationToken cancellationToken = default);

}