using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Application.Tests;

public class PortfolioMediaHandlerTests
{
    [Fact]
    public async Task Upload_ShouldStoreAppendAndSaveForCurrentUser()
    {
        var jobSeeker = JobSeekerWith(Media(1, PortfolioMediaType.Link, 0));
        var repository = new FakePortfolioRepository(jobSeeker);
        var storage = new FakeFileStorage { UploadedUrl = "  https://cdn.example/new.jpg  " };
        var unitOfWork = new FakeUnitOfWork();
        var handler = UploadHandler(repository, storage, unitOfWork);
        using var stream = new MemoryStream([1, 2, 3]);
        using var cancellation = new CancellationTokenSource();

        var result = await handler.HandleAsync(
            new UploadPortfolioMediaCommand(
                stream, "unsafe/path/My.Photo.JPG", " image/jpeg ", stream.Length,
                PortfolioMediaType.Image, "  Showcase  "),
            cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal("jobseeker-1", repository.RequestedJobSeekerId);
        Assert.Same(stream, storage.UploadedStream);
        Assert.Matches("^portfolio/jobseeker-1/[a-f0-9]{32}\\.jpg$", storage.UploadedFileName!);
        Assert.Equal("image/jpeg", storage.UploadedContentType);
        Assert.Equal(cancellation.Token, storage.UploadToken);
        Assert.Equal("https://cdn.example/new.jpg", result.Value.MediaUrl);
        Assert.Equal("Showcase", result.Value.Caption);
        Assert.Equal(1, result.Value.DisplayOrder);
        Assert.Equal(1, unitOfWork.SaveCalls);
        Assert.Empty(storage.DeletedUrls);
    }

    [Fact]
    public async Task Upload_ShouldRejectInvalidCommandBeforeRepositoryOrStorage()
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();

        await Assert.ThrowsAsync<ValidationException>(() => UploadHandler(repository, storage, unitOfWork)
            .HandleAsync(new UploadPortfolioMediaCommand(
                Stream.Null, "", "text/plain", 0, PortfolioMediaType.Link, null)));

        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, storage.UploadCalls);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    [Fact]
    public async Task Upload_ShouldRejectUnauthenticatedUserBeforeValidationOrDependencies()
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var storage = new FakeFileStorage();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            UploadHandler(repository, storage, new FakeUnitOfWork(), authenticated: false)
                .HandleAsync(new UploadPortfolioMediaCommand(
                    Stream.Null, "", "", 0, PortfolioMediaType.Link, null)));

        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, storage.UploadCalls);
    }

    [Fact]
    public async Task Upload_ShouldDeleteUploadedFileWhenPersistenceFails()
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var storage = new FakeFileStorage { UploadedUrl = "  https://cdn.example/orphan.mp4  " };
        var unitOfWork = new FakeUnitOfWork { SaveException = new InvalidOperationException("DB failed") };
        using var stream = new MemoryStream([1]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            UploadHandler(repository, storage, unitOfWork).HandleAsync(
                new UploadPortfolioMediaCommand(
                    stream, "clip.mp4", "video/mp4", 1, PortfolioMediaType.Video, null)));

        Assert.Equal("DB failed", exception.Message);
        Assert.Equal(["https://cdn.example/orphan.mp4"], storage.DeletedUrls);
        Assert.Equal(CancellationToken.None, storage.DeleteToken);
    }

    [Fact]
    public async Task AddLink_ShouldTrimValuesAppendAndSave()
    {
        var jobSeeker = JobSeekerWith();
        var repository = new FakePortfolioRepository(jobSeeker);
        var unitOfWork = new FakeUnitOfWork();

        var result = await LinkHandler(repository, unitOfWork).HandleAsync(
            new AddPortfolioLinkCommand("  https://example.com/work  ", "  My work  "));

        Assert.Equal(PortfolioMediaType.Link, result.Value.MediaType);
        Assert.Equal("https://example.com/work", result.Value.MediaUrl);
        Assert.Equal("My work", result.Value.Caption);
        Assert.Equal(1, unitOfWork.SaveCalls);
    }

    [Theory]
    [InlineData("ftp://example.com/file")]
    [InlineData("relative/path")]
    [InlineData("   ")]
    public async Task AddLink_ShouldRejectNonHttpUrlBeforeRepository(string url)
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());

        await Assert.ThrowsAsync<ValidationException>(() =>
            LinkHandler(repository, new FakeUnitOfWork())
                .HandleAsync(new AddPortfolioLinkCommand(url, null)));

        Assert.Equal(0, repository.GetCalls);
    }

    [Fact]
    public void AddLinkValidator_ShouldRejectUrlAndCaptionOverMaximumLength()
    {
        var validator = new AddPortfolioLinkValidator();
        var longUrl = $"https://example.com/{new string('a', JobSeekerPortfolioMedia.MediaUrlMaxLength)}";

        var exception = Assert.Throws<ValidationException>(() => validator.Validate(
            new AddPortfolioLinkCommand(
                longUrl,
                new string('c', JobSeekerPortfolioMedia.CaptionMaxLength + 1))));

        Assert.Contains(nameof(AddPortfolioLinkCommand.Url), exception.Errors.Keys);
        Assert.Contains(nameof(AddPortfolioLinkCommand.Caption), exception.Errors.Keys);
    }

    [Fact]
    public async Task Reorder_ShouldRequireExactOwnedSetAndPersistContiguousOrder()
    {
        var jobSeeker = JobSeekerWith(
            Media(1, PortfolioMediaType.Image, 0),
            Media(2, PortfolioMediaType.Video, 1),
            Media(3, PortfolioMediaType.Link, 2));
        var unitOfWork = new FakeUnitOfWork();

        var result = await ReorderHandler(new FakePortfolioRepository(jobSeeker), unitOfWork)
            .HandleAsync(new ReorderPortfolioMediaCommand([3, 1, 2]));

        Assert.Equal(new long[] { 3, 1, 2 }, result.Value.Select(media => media.Id));
        Assert.Equal(new[] { 0, 1, 2 }, result.Value.Select(media => media.DisplayOrder));
        Assert.Equal(1, unitOfWork.SaveCalls);
    }

    [Fact]
    public async Task Reorder_ShouldRejectDuplicateIdsBeforeRepository()
    {
        var repository = new FakePortfolioRepository(JobSeekerWith(Media(1)));

        await Assert.ThrowsAsync<ValidationException>(() =>
            ReorderHandler(repository, new FakeUnitOfWork())
                .HandleAsync(new ReorderPortfolioMediaCommand([1, 1])));

        Assert.Equal(0, repository.GetCalls);
    }

    [Theory]
    [MemberData(nameof(NonOwnedReorderSets))]
    public async Task Reorder_ShouldRejectMissingOrForeignIds(IReadOnlyList<long> ids)
    {
        var repository = new FakePortfolioRepository(JobSeekerWith(Media(1), Media(2)));
        var unitOfWork = new FakeUnitOfWork();

        await Assert.ThrowsAsync<ValidationException>(() =>
            ReorderHandler(repository, unitOfWork)
                .HandleAsync(new ReorderPortfolioMediaCommand(ids)));

        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    public static IEnumerable<object[]> NonOwnedReorderSets()
    {
        yield return [new long[] { 1 }];
        yield return [new long[] { 1, 99 }];
    }

    [Fact]
    public async Task DeleteOwnedImage_ShouldDeleteStorageRemoveEntityNormalizeAndSave()
    {
        var image = Media(7, PortfolioMediaType.Image, 0);
        var link = Media(8, PortfolioMediaType.Link, 4);
        var jobSeeker = JobSeekerWith(image, link);
        var repository = new FakePortfolioRepository(jobSeeker);
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();
        using var cancellation = new CancellationTokenSource();

        var result = await DeleteHandler(repository, storage, unitOfWork)
            .HandleAsync(new DeletePortfolioMediaCommand(7), cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal([image.MediaUrl], storage.DeletedUrls);
        Assert.Equal(CancellationToken.None, storage.DeleteToken);
        Assert.Same(image, repository.Removed);
        Assert.Single(jobSeeker.JobSeekerPortfolioMedia);
        Assert.Equal(0, link.DisplayOrder);
        Assert.Equal(1, unitOfWork.SaveCalls);
    }

    [Fact]
    public async Task DeleteOwnedLink_ShouldSkipStorageDeletion()
    {
        var link = Media(8, PortfolioMediaType.Link);
        var repository = new FakePortfolioRepository(JobSeekerWith(link));
        var storage = new FakeFileStorage();

        await DeleteHandler(repository, storage, new FakeUnitOfWork())
            .HandleAsync(new DeletePortfolioMediaCommand(8));

        Assert.Empty(storage.DeletedUrls);
        Assert.Same(link, repository.Removed);
    }

    [Fact]
    public async Task DeleteOwnedFile_ShouldNotDeleteStorageWhenPersistenceFails()
    {
        var image = Media(7, PortfolioMediaType.Image);
        var repository = new FakePortfolioRepository(JobSeekerWith(image));
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork { SaveException = new InvalidOperationException("DB failed") };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DeleteHandler(repository, storage, unitOfWork)
                .HandleAsync(new DeletePortfolioMediaCommand(7)));

        Assert.Equal("DB failed", exception.Message);
        Assert.Empty(storage.DeletedUrls);
    }

    [Fact]
    public async Task DeleteOwnedFile_ShouldRemainSuccessfulWhenStorageCleanupFails()
    {
        var image = Media(7, PortfolioMediaType.Image);
        var repository = new FakePortfolioRepository(JobSeekerWith(image));
        var storage = new FakeFileStorage
        {
            DeleteException = new InvalidOperationException("Storage unavailable")
        };
        var unitOfWork = new FakeUnitOfWork();

        var result = await DeleteHandler(repository, storage, unitOfWork)
            .HandleAsync(new DeletePortfolioMediaCommand(7));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, unitOfWork.SaveCalls);
        Assert.Equal([image.MediaUrl], storage.DeletedUrls);
    }

    [Fact]
    public async Task Delete_ShouldReturnNotFoundForMissingOrForeignMedia()
    {
        var repository = new FakePortfolioRepository(JobSeekerWith(Media(1)));
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            DeleteHandler(repository, storage, unitOfWork)
                .HandleAsync(new DeletePortfolioMediaCommand(99)));

        Assert.Empty(storage.DeletedUrls);
        Assert.Null(repository.Removed);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    private static UploadPortfolioMediaHandler UploadHandler(
        IJobSeekerPortfolioMediaRepository repository,
        IFileStorage storage,
        IUnitOfWork unitOfWork,
        bool authenticated = true) =>
        new(new FakeCurrentUser(authenticated ? "jobseeker-1" : null, authenticated), repository,
            storage, unitOfWork, new UploadPortfolioMediaValidator(),
            NullLogger<UploadPortfolioMediaHandler>.Instance);

    private static AddPortfolioLinkHandler LinkHandler(
        IJobSeekerPortfolioMediaRepository repository,
        IUnitOfWork unitOfWork) =>
        new(new FakeCurrentUser("jobseeker-1", true), repository,
            unitOfWork, new AddPortfolioLinkValidator());

    private static ReorderPortfolioMediaHandler ReorderHandler(
        IJobSeekerPortfolioMediaRepository repository,
        IUnitOfWork unitOfWork) =>
        new(new FakeCurrentUser("jobseeker-1", true), repository,
            unitOfWork, new ReorderPortfolioMediaValidator());

    private static DeletePortfolioMediaHandler DeleteHandler(
        IJobSeekerPortfolioMediaRepository repository,
        IFileStorage storage,
        IUnitOfWork unitOfWork) =>
        new(new FakeCurrentUser("jobseeker-1", true), repository,
            storage, unitOfWork, new DeletePortfolioMediaValidator(),
            NullLogger<DeletePortfolioMediaHandler>.Instance);

    private static JobSeeker JobSeekerWith(params JobSeekerPortfolioMedia[] media) =>
        new() { Id = "jobseeker-1", JobSeekerPortfolioMedia = media.ToList() };

    private static JobSeekerPortfolioMedia Media(
        long id,
        PortfolioMediaType type = PortfolioMediaType.Image,
        int order = 0) =>
        new()
        {
            Id = id,
            JobSeekerId = "jobseeker-1",
            MediaType = type,
            MediaUrl = $"https://cdn.example/{id}",
            DisplayOrder = order
        };

    private sealed record FakeCurrentUser(string? UserId, bool IsAuthenticated) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => null;
    }

    private sealed class FakePortfolioRepository : IJobSeekerPortfolioMediaRepository
    {
        private readonly JobSeeker? _jobSeeker;

        public FakePortfolioRepository(JobSeeker? jobSeeker) => _jobSeeker = jobSeeker;

        public int GetCalls { get; private set; }
        public string? RequestedJobSeekerId { get; private set; }
        public CancellationToken GetToken { get; private set; }
        public JobSeekerPortfolioMedia? Removed { get; private set; }

        public Task<JobSeeker?> GetForUpdateAsync(
            string jobSeekerId,
            CancellationToken cancellationToken = default)
        {
            GetCalls++;
            RequestedJobSeekerId = jobSeekerId;
            GetToken = cancellationToken;
            return Task.FromResult(_jobSeeker);
        }

        public void Remove(JobSeekerPortfolioMedia portfolioMedia) => Removed = portfolioMedia;
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public string UploadedUrl { get; init; } = "https://cdn.example/uploaded";
        public int UploadCalls { get; private set; }
        public Stream? UploadedStream { get; private set; }
        public string? UploadedFileName { get; private set; }
        public string? UploadedContentType { get; private set; }
        public CancellationToken UploadToken { get; private set; }
        public List<string> DeletedUrls { get; } = [];
        public CancellationToken DeleteToken { get; private set; }
        public Exception? DeleteException { get; init; }

        public Task<string> UploadFileAsync(
            Stream fileStream,
            string fileName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            UploadCalls++;
            UploadedStream = fileStream;
            UploadedFileName = fileName;
            UploadedContentType = contentType;
            UploadToken = cancellationToken;
            return Task.FromResult(UploadedUrl);
        }

        public Task DeleteFileAsync(
            string fileUrl,
            CancellationToken cancellationToken = default)
        {
            DeletedUrls.Add(fileUrl);
            DeleteToken = cancellationToken;
            return DeleteException is null
                ? Task.CompletedTask
                : Task.FromException(DeleteException);
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCalls { get; private set; }
        public Exception? SaveException { get; init; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            return SaveException is null
                ? Task.FromResult(1)
                : Task.FromException<int>(SaveException);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
