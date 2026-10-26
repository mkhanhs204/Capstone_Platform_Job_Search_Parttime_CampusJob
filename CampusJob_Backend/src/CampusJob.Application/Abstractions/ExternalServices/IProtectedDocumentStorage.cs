namespace CampusJob.Application.Abstractions.ExternalServices;

public interface IProtectedDocumentStorage
{
    Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken cancellationToken = default);

    // Compensation only: never use this to delete a committed CV or an application snapshot.
    Task DeleteUncommittedAsync(string resourceReference, string ownerId, CancellationToken cancellationToken = default);

    Task<ProtectedDocumentAccess> CreateReadAccessAsync(
        string resourceReference,
        string ownerId,
        bool download,
        CancellationToken cancellationToken = default);
}

public sealed record ProtectedDocumentAccess(string Url, DateTime ExpiresAtUtc);
