using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCv;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCvAccess;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class CurrentCvHandlerTests
{
    [Theory]
    [InlineData(ProfileVisibility.Hidden)]
    [InlineData(ProfileVisibility.Public)]
    public async Task Metadata_ShouldReturnExistingDtoAndForwardIdentityAndCancellation(ProfileVisibility visibility)
    {
        var store = new FakeRepository();
        store.Profile!.ProfileVisibility = visibility;
        var cv = store.Profile.JobSeekerCv!;
        using var cancellation = new CancellationTokenSource();

        var result = await new GetCurrentCvHandler(new FakeUser("owner", true), store).HandleAsync(new(), cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(new CurrentCvDto(cv.Id, cv.OriginalFileName, cv.UploadedAtUtc), result.Value);
        Assert.Equal("owner", store.RequestedId);
        Assert.Equal(cancellation.Token, store.Token);
        Assert.Equal(visibility, store.Profile.ProfileVisibility);
        Assert.Null(store.Profile.PublishedAtUtc);
        Assert.Same(cv, store.Profile.JobSeekerCv);
        Assert.Equal(1, store.ReadCalls);
    }

    [Theory]
    [InlineData(false, ProfileVisibility.Hidden)]
    [InlineData(true, ProfileVisibility.Hidden)]
    [InlineData(false, ProfileVisibility.Public)]
    [InlineData(true, ProfileVisibility.Public)]
    public async Task Access_ShouldUseStoredReferenceAndAuthenticatedOwnerOnly(bool download, ProfileVisibility visibility)
    {
        var store = new FakeRepository();
        store.Profile!.ProfileVisibility = visibility;
        var storage = new FakeStorage();
        var cv = store.Profile.JobSeekerCv!;
        using var cancellation = new CancellationTokenSource();

        var result = await new GetCurrentCvAccessHandler(new FakeUser("owner", true), store, storage)
            .HandleAsync(new(download), cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(new CvAccessDto(storage.Access.Url, storage.Access.ExpiresAtUtc), result.Value);
        Assert.Equal(cv.FileUrl, storage.Reference);
        Assert.Equal("owner", storage.Owner);
        Assert.Equal(download, storage.Download);
        Assert.Equal(cancellation.Token, storage.Token);
        Assert.Equal(cancellation.Token, store.Token);
        Assert.Equal(1, storage.Calls);
        Assert.Same(cv, store.Profile.JobSeekerCv);
        Assert.Equal(visibility, store.Profile.ProfileVisibility);
        Assert.Null(store.Profile.PublishedAtUtc);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("owner", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData(" ", true)]
    public async Task BothQueries_ShouldRejectIdentityBeforePersistenceOrStorage(string? id, bool authenticated)
    {
        var store = new FakeRepository();
        var storage = new FakeStorage();
        var user = new FakeUser(id, authenticated);
        var metadataError = await Assert.ThrowsAsync<AppException>(() =>
            new GetCurrentCvHandler(user, store).HandleAsync(new()));
        var accessError = await Assert.ThrowsAsync<AppException>(() =>
            new GetCurrentCvAccessHandler(user, store, storage).HandleAsync(new()));

        Assert.Same(ErrorCode.AuthenticationRequired, metadataError.ErrorCode);
        Assert.Same(ErrorCode.AuthenticationRequired, accessError.ErrorCode);
        Assert.Equal(0, store.ReadCalls);
        Assert.Equal(0, storage.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothQueries_ShouldDistinguishMissingProfileAndCvBeforeStorage(bool missingProfile)
    {
        var store = new FakeRepository();
        if (missingProfile) store.Profile = null;
        else store.Profile!.JobSeekerCv = null;
        var storage = new FakeStorage();
        var user = new FakeUser("owner", true);
        var metadataError = await Assert.ThrowsAsync<AppException>(() =>
            new GetCurrentCvHandler(user, store).HandleAsync(new()));
        var accessError = await Assert.ThrowsAsync<AppException>(() =>
            new GetCurrentCvAccessHandler(user, store, storage).HandleAsync(new()));

        var expected = missingProfile ? ErrorCode.JobSeekerNotFound : ErrorCode.CvNotFound;
        Assert.Same(expected, metadataError.ErrorCode);
        Assert.Same(expected, accessError.ErrorCode);
        Assert.Equal(0, storage.Calls);
    }

    [Theory]
    [InlineData(2032)]
    [InlineData(8101)]
    [InlineData(8102)]
    public async Task Access_ShouldPropagateStorageApplicationErrors(int code)
    {
        var error = code == 2032 ? ErrorCode.CvStorageReferenceInvalid
            : code == 8101 ? ErrorCode.ProtectedDocumentStorageNotConfigured : ErrorCode.ProtectedDocumentAccessConfigurationInvalid;
        var store = new FakeRepository();
        var storage = new FakeStorage { Error = new AppException(error) };

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetCurrentCvAccessHandler(new FakeUser("owner", true), store, storage).HandleAsync(new()));

        Assert.Same(error, exception.ErrorCode);
        Assert.Equal(1, storage.Calls);
    }

    [Fact]
    public async Task BothQueries_ShouldPropagateCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var store = new FakeRepository();
        var storage = new FakeStorage();
        var user = new FakeUser("owner", true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new GetCurrentCvHandler(user, store).HandleAsync(new(), cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new GetCurrentCvAccessHandler(user, store, storage).HandleAsync(new(), cancellation.Token));
        Assert.Equal(0, storage.Calls);
    }

    private sealed record FakeUser(string? UserId, bool IsAuthenticated) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => null;
    }

    private sealed class FakeRepository : IJobSeekerCvRepository
    {
        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Remove(JobSeekerCv cv) => Profile!.JobSeekerCv = null;
        public JobSeeker? Profile { get; set; } = new()
        {
            Id = "owner", JobSeekerCv = new JobSeekerCv
            {
                Id = 5, JobSeekerId = "owner", FileUrl = "stored-private-reference", OriginalFileName = "cv.pdf",
                UploadedAtUtc = new DateTime(2026, 10, 24, 10, 0, 0, DateTimeKind.Utc)
            }
        };
        public int ReadCalls { get; private set; }
        public string? RequestedId { get; private set; }
        public CancellationToken Token { get; private set; }
        public Task<JobSeeker?> GetForReadAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            ReadCalls++;
            RequestedId = jobSeekerId;
            Token = cancellationToken;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Profile);
        }
    }

    private sealed class FakeStorage : IProtectedDocumentStorage
    {
        public Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteUncommittedAsync(string resourceReference, string ownerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ProtectedDocumentAccess Access { get; } = new("https://protected.example/temporary", new DateTime(2026, 10, 24, 10, 5, 0, DateTimeKind.Utc));
        public string? Reference { get; private set; }
        public string? Owner { get; private set; }
        public bool Download { get; private set; }
        public CancellationToken Token { get; private set; }
        public int Calls { get; private set; }
        public Exception? Error { get; init; }
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string resourceReference, string ownerId, bool download, CancellationToken cancellationToken = default)
        {
            Calls++;
            Reference = resourceReference;
            Owner = ownerId;
            Download = download;
            Token = cancellationToken;
            return Error is null ? Task.FromResult(Access) : Task.FromException<ProtectedDocumentAccess>(Error);
        }
    }
}
