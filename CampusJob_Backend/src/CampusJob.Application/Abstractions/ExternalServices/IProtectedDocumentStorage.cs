namespace CampusJob.Application.Abstractions.ExternalServices;

public interface IProtectedDocumentStorage
{
    Task<ProtectedDocumentAccess> CreateReadAccessAsync(
        string resourceReference,
        string ownerId,
        bool download,
        CancellationToken cancellationToken = default);
}

public sealed record ProtectedDocumentAccess(string Url, DateTime ExpiresAtUtc);
