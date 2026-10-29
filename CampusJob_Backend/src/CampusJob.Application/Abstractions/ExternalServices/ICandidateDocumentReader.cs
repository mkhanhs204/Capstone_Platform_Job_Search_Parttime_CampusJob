namespace CampusJob.Application.Abstractions.ExternalServices;

public interface ICandidateDocumentReader
{
    Task<CandidateDocument> ReadCvAsync(
        string resourceReference,
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<CandidateDocument> ReadPortfolioImageAsync(
        long mediaId,
        string mediaUrl,
        CancellationToken cancellationToken = default);
}