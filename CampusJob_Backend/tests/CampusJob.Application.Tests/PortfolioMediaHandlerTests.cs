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
using Microsoft.Extensions.Logging;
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

    [Theory]
    [InlineData("null")]
    [InlineData("closed")]
    [InlineData("empty")]
    public async Task Upload_ShouldRejectInvalidFileBeforeOtherValidationOrDependencies(string fileState)
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();

        using var stream = new MemoryStream([1]);
        if (fileState == "closed")
            stream.Dispose();

        var exception = await Assert.ThrowsAsync<AppException>(() => UploadHandler(repository, storage, unitOfWork)
            .HandleAsync(new UploadPortfolioMediaCommand(
                fileState == "null" ? null! : stream, "", "text/plain",
                fileState == "empty" ? 0 : 1, PortfolioMediaType.Link, null)));

        AssertValidationError(exception, 2017);
        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, storage.UploadCalls);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    [Fact]
    public async Task Upload_ShouldRejectUnauthenticatedUserBeforeValidationOrDependencies()
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var storage = new FakeFileStorage();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            UploadHandler(repository, storage, new FakeUnitOfWork(), authenticated: false)
                .HandleAsync(new UploadPortfolioMediaCommand(
                    Stream.Null, "", "", 0, PortfolioMediaType.Link, null)));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, storage.UploadCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Upload_ShouldPreservePersistenceErrorAndTryCleanup(bool cleanupFails)
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var storage = new FakeFileStorage
        {
            UploadedUrl = "  https://cdn.example/orphan.mp4  ",
            DeleteException = cleanupFails ? new InvalidOperationException("Cleanup failed") : null
        };
        var unitOfWork = new FakeUnitOfWork { SaveException = new InvalidOperationException("DB failed") };
        var logger = new RecordingLogger<UploadPortfolioMediaHandler>();
        using var stream = new MemoryStream([1]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            UploadHandler(repository, storage, unitOfWork, logger: logger).HandleAsync(
                new UploadPortfolioMediaCommand(
                    stream, "clip.mp4", "video/mp4", 1, PortfolioMediaType.Video, null)));

        Assert.Same(unitOfWork.SaveException, exception);
        Assert.Equal(["https://cdn.example/orphan.mp4"], storage.DeletedUrls);
        Assert.Equal(CancellationToken.None, storage.DeleteToken);
        Assert.Equal(cleanupFails ? 1 : 0, logger.Warnings.Count);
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

    [Fact]
    public async Task AddLink_WithIdempotencyKey_ReplaysSamePayloadAndRejectsDifferentPayloadWith409()
    {
        var jobSeeker = JobSeekerWith();
        var repository = new FakePortfolioRepository(jobSeeker);
        var unitOfWork = new FakeUnitOfWork();
        var handler = LinkHandler(repository, unitOfWork);

        var first = await handler.HandleAsync(
            new AddPortfolioLinkCommand("https://example.com/work", "My work"),
            "op-link-1");
        var replay = await handler.HandleAsync(
            new AddPortfolioLinkCommand("  https://example.com/work  ", "  My work  "),
            "op-link-1");

        Assert.Equal(first.Value, replay.Value);
        Assert.Single(jobSeeker.JobSeekerPortfolioMedia);
        Assert.Single(repository.IdempotencyRecords);

        var conflictUrl = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(
            new AddPortfolioLinkCommand("https://example.com/other", "My work"),
            "op-link-1"));
        Assert.Same(ErrorCode.PortfolioIdempotencyConflict, conflictUrl.ErrorCode);

        var conflictCaption = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(
            new AddPortfolioLinkCommand("https://example.com/work", "Edited caption"),
            "op-link-1"));
        Assert.Same(ErrorCode.PortfolioIdempotencyConflict, conflictCaption.ErrorCode);
    }

    [Fact]
    public async Task Upload_WithIdempotencyKey_ReplaysWithoutReUploadingAndRejectsDifferentFileOrCaption()
    {
        var jobSeeker = JobSeekerWith();
        var repository = new FakePortfolioRepository(jobSeeker);
        var storage = new FakeFileStorage { UploadedUrl = "https://cdn.example/first.jpg" };
        var unitOfWork = new FakeUnitOfWork();
        var handler = UploadHandler(repository, storage, unitOfWork);

        using var stream1 = new MemoryStream([1, 2, 3, 4]);
        var first = await handler.HandleAsync(
            new UploadPortfolioMediaCommand(stream1, "photo.jpg", "image/jpeg", stream1.Length, PortfolioMediaType.Image, "Cap"),
            "op-file-1");

        using var stream2 = new MemoryStream([1, 2, 3, 4]);
        var replay = await handler.HandleAsync(
            new UploadPortfolioMediaCommand(stream2, "renamed.jpg", "image/jpeg", stream2.Length, PortfolioMediaType.Image, "  Cap "),
            "op-file-1");

        Assert.Equal(first.Value, replay.Value);
        Assert.Equal(1, storage.UploadCalls);
        Assert.Single(jobSeeker.JobSeekerPortfolioMedia);

        using var differentStream = new MemoryStream([9, 9, 9, 9]);
        var conflict = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(
            new UploadPortfolioMediaCommand(differentStream, "photo.jpg", "image/jpeg", differentStream.Length, PortfolioMediaType.Image, "Cap"),
            "op-file-1"));
        Assert.Same(ErrorCode.PortfolioIdempotencyConflict, conflict.ErrorCode);
        Assert.Equal(1, storage.UploadCalls);
    }

    [Fact]
    public async Task Upload_WhenCommitFailsAmbiguously_RetainsUploadedFile()
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var storage = new FakeFileStorage { UploadedUrl = "https://cdn.example/uncertain.jpg" };
        var unitOfWork = new FakeUnitOfWork { CommitException = new TimeoutException("Commit outcome unknown") };
        var logger = new RecordingLogger<UploadPortfolioMediaHandler>();
        using var stream = new MemoryStream([1, 2, 3]);

        await Assert.ThrowsAsync<TimeoutException>(() => UploadHandler(repository, storage, unitOfWork, logger: logger)
            .HandleAsync(new UploadPortfolioMediaCommand(stream, "proof.jpg", "image/jpeg", stream.Length, PortfolioMediaType.Image, null), "op-ambiguous"));

        Assert.Empty(storage.DeletedUrls);
        Assert.NotEmpty(logger.Warnings);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad key with spaces")]
    public async Task CreatePortfolio_WithMalformedIdempotencyKey_ThrowsValidationErrorBeforeStorageOrDb(string badKey)
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();

        var linkEx = await Assert.ThrowsAsync<AppException>(() => LinkHandler(repository, unitOfWork)
            .HandleAsync(new AddPortfolioLinkCommand("https://example.com", null), badKey));
        Assert.Same(ErrorCode.PortfolioIdempotencyKeyInvalid, linkEx.ErrorCode);

        using var stream = new MemoryStream([1]);
        var fileEx = await Assert.ThrowsAsync<AppException>(() => UploadHandler(repository, storage, unitOfWork)
            .HandleAsync(new UploadPortfolioMediaCommand(stream, "a.jpg", "image/jpeg", 1, PortfolioMediaType.Image, null), badKey));
        Assert.Same(ErrorCode.PortfolioIdempotencyKeyInvalid, fileEx.ErrorCode);
        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, storage.UploadCalls);
    }

    [Theory]
    [MemberData(nameof(InvalidLinks))]
    public async Task AddLink_ShouldReturnFirstValidationErrorBeforeRepository(
        string? url, string? caption, int expectedCode)
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var unitOfWork = new FakeUnitOfWork();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            LinkHandler(repository, unitOfWork)
                .HandleAsync(new AddPortfolioLinkCommand(url!, caption)));

        AssertValidationError(exception, expectedCode);
        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    public static IEnumerable<object[]> InvalidLinks()
    {
        var longCaption = new string('c', 501);
        yield return [null!, longCaption, 2014];
        yield return ["   ", longCaption, 2014];
        yield return [new string('a', 501), longCaption, 2015];
        yield return ["ftp://example.com/file", longCaption, 2016];
        yield return ["relative/path", null!, 2016];
        yield return ["https://example.com", longCaption, 2013];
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

    [Theory]
    [MemberData(nameof(InvalidReorderIds))]
    public async Task Reorder_ShouldReturnFirstValidationErrorBeforeRepository(
        IReadOnlyList<long>? ids, int expectedCode)
    {
        var repository = new FakePortfolioRepository(JobSeekerWith(Media(1)));

        var unitOfWork = new FakeUnitOfWork();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            ReorderHandler(repository, unitOfWork)
                .HandleAsync(new ReorderPortfolioMediaCommand(ids!)));

        AssertValidationError(exception, expectedCode);
        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    public static IEnumerable<object[]> InvalidReorderIds()
    {
        yield return [null!, 2021];
        yield return [new long[] { -1, -1 }, 2012];
        yield return [new long[] { 0 }, 2012];
        yield return [new long[] { 1, 1 }, 2022];
    }

    [Theory]
    [MemberData(nameof(NonOwnedReorderSets))]
    public async Task Reorder_ShouldRejectMissingOrForeignIds(IReadOnlyList<long> ids)
    {
        var repository = new FakePortfolioRepository(JobSeekerWith(Media(1), Media(2)));
        var unitOfWork = new FakeUnitOfWork();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            ReorderHandler(repository, unitOfWork)
                .HandleAsync(new ReorderPortfolioMediaCommand(ids)));

        AssertValidationError(exception, 2023);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    public static IEnumerable<object[]> NonOwnedReorderSets()
    {
        yield return [new long[] { 1 }];
        yield return [new long[] { 1, 99 }];
        yield return [Array.Empty<long>()];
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
        var logger = new RecordingLogger<DeletePortfolioMediaHandler>();

        var result = await DeleteHandler(repository, storage, unitOfWork, logger: logger)
            .HandleAsync(new DeletePortfolioMediaCommand(7));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, unitOfWork.SaveCalls);
        Assert.Equal([image.MediaUrl], storage.DeletedUrls);
        Assert.Same(storage.DeleteException, Assert.Single(logger.Warnings));
    }

    [Fact]
    public async Task Delete_ShouldReturnNotFoundForMissingOrForeignMedia()
    {
        var repository = new FakePortfolioRepository(JobSeekerWith(Media(1)));
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            DeleteHandler(repository, storage, unitOfWork)
                .HandleAsync(new DeletePortfolioMediaCommand(99)));

        Assert.Same(ErrorCode.PortfolioMediaNotFound, exception.ErrorCode);
        Assert.Equal("jobseeker-1", repository.RequestedJobSeekerId);
        Assert.Empty(storage.DeletedUrls);
        Assert.Null(repository.Removed);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("jobseeker-1", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    public async Task AllOperations_ShouldRequireIdentityBeforeValidationOrDependencies(
        string? userId, bool isAuthenticated)
    {
        var currentUser = new FakeCurrentUser(userId, isAuthenticated);
        var repository = new FakePortfolioRepository(null);
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();
        Func<Task>[] operations =
        [
            () => LinkHandler(repository, unitOfWork, currentUser)
                .HandleAsync(new AddPortfolioLinkCommand("", null)),
            () => UploadHandler(repository, storage, unitOfWork, currentUser: currentUser)
                .HandleAsync(new UploadPortfolioMediaCommand(Stream.Null, "", "", 0, PortfolioMediaType.Link, null)),
            () => ReorderHandler(repository, unitOfWork, currentUser)
                .HandleAsync(new ReorderPortfolioMediaCommand(null!)),
            () => DeleteHandler(repository, storage, unitOfWork, currentUser)
                .HandleAsync(new DeletePortfolioMediaCommand(0))
        ];

        foreach (var operation in operations)
        {
            var exception = await Assert.ThrowsAsync<AppException>(operation);
            Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        }

        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, unitOfWork.SaveCalls);
        Assert.Equal(0, storage.UploadCalls);
        Assert.Empty(storage.DeletedUrls);
    }

    [Theory]
    [InlineData("link")]
    [InlineData("upload")]
    [InlineData("reorder")]
    [InlineData("delete")]
    public async Task Operation_ShouldReturnSharedProfileNotFoundBeforeStorageOrSave(string operation)
    {
        var repository = new FakePortfolioRepository(null);
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();
        using var stream = new MemoryStream([1]);

        var exception = await Assert.ThrowsAsync<AppException>(() => operation switch
        {
            "link" => LinkHandler(repository, unitOfWork).HandleAsync(new AddPortfolioLinkCommand("https://example.com", null)),
            "upload" => UploadHandler(repository, storage, unitOfWork).HandleAsync(
                new UploadPortfolioMediaCommand(stream, "image.jpg", "image/jpeg", 1, PortfolioMediaType.Image, null)),
            "reorder" => ReorderHandler(repository, unitOfWork).HandleAsync(new ReorderPortfolioMediaCommand([1])),
            _ => DeleteHandler(repository, storage, unitOfWork).HandleAsync(new DeletePortfolioMediaCommand(1))
        });

        Assert.Same(ErrorCode.JobSeekerNotFound, exception.ErrorCode);
        Assert.Equal(1, repository.GetCalls);
        Assert.Equal(0, unitOfWork.SaveCalls);
        Assert.Equal(0, storage.UploadCalls);
        Assert.Empty(storage.DeletedUrls);
    }

    [Theory]
    [MemberData(nameof(InvalidUploadMetadata))]
    public async Task Upload_ShouldValidateMetadataInFixedOrderBeforeRepository(
        string? fileName, PortfolioMediaType mediaType, string? contentType, string? caption, int expectedCode)
    {
        var repository = new FakePortfolioRepository(null);
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();
        using var stream = new MemoryStream([1]);

        var exception = await Assert.ThrowsAsync<AppException>(() => UploadHandler(repository, storage, unitOfWork)
            .HandleAsync(new UploadPortfolioMediaCommand(stream, fileName!, contentType!, 1, mediaType, caption)));

        AssertValidationError(exception, expectedCode);
        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, storage.UploadCalls);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    public static IEnumerable<object[]> InvalidUploadMetadata()
    {
        var longCaption = new string('c', 501);
        yield return [null!, PortfolioMediaType.Link, null!, longCaption, 2018];
        yield return ["   ", PortfolioMediaType.Link, "text/plain", longCaption, 2018];
        yield return ["file", PortfolioMediaType.Link, "text/plain", longCaption, 2019];
        yield return ["file", (PortfolioMediaType)999, "image/jpeg", longCaption, 2019];
        yield return ["file", PortfolioMediaType.Image, null!, longCaption, 2020];
        yield return ["file", PortfolioMediaType.Image, "   ", longCaption, 2020];
        yield return ["file", PortfolioMediaType.Image, "video/mp4", longCaption, 2020];
        yield return ["file", PortfolioMediaType.Video, "image/jpeg", longCaption, 2020];
        yield return ["file", PortfolioMediaType.Image, "image/jpeg", longCaption, 2013];
    }

    [Theory]
    [InlineData(PortfolioMediaType.Image, "image/jpeg", UploadPortfolioMediaValidator.MaxImageBytes + 1)]
    [InlineData(PortfolioMediaType.Video, "video/mp4", UploadPortfolioMediaValidator.MaxVideoBytes + 1)]
    public async Task Upload_ShouldRejectOversizedFileBeforeRepositoryOrStorage(
        PortfolioMediaType mediaType, string contentType, long length)
    {
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();
        using var stream = new MemoryStream([1]);

        var exception = await Assert.ThrowsAsync<AppException>(() => UploadHandler(repository, storage, unitOfWork)
            .HandleAsync(new UploadPortfolioMediaCommand(stream, "media.file", contentType, length, mediaType, null)));

        AssertValidationError(exception, 2037);
        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, storage.UploadCalls);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("too-long", false)]
    [InlineData("too-long", true)]
    public async Task Upload_ShouldRejectInvalidStoredUrlAndTryCleanup(string? storedUrl, bool cleanupFails)
    {
        var uploadedUrl = storedUrl == "too-long" ? "https://cdn.example/" + new string('a', 501) : storedUrl;
        var profile = JobSeekerWith();
        var repository = new FakePortfolioRepository(profile);
        var storage = new FakeFileStorage
        {
            UploadedUrl = uploadedUrl!,
            DeleteException = cleanupFails ? new InvalidOperationException("Cleanup failed") : null
        };
        var logger = new RecordingLogger<UploadPortfolioMediaHandler>();
        var unitOfWork = new FakeUnitOfWork();
        using var stream = new MemoryStream([1]);

        var exception = await Assert.ThrowsAsync<AppException>(() => UploadHandler(repository, storage, unitOfWork, logger: logger)
            .HandleAsync(new UploadPortfolioMediaCommand(stream, "image.jpg", "image/jpeg", 1, PortfolioMediaType.Image, null)));

        AssertValidationError(exception, 2015);
        Assert.Equal(1, storage.UploadCalls);
        Assert.Equal([uploadedUrl?.Trim() ?? string.Empty], storage.DeletedUrls);
        Assert.Equal(CancellationToken.None, storage.DeleteToken);
        Assert.Equal(cleanupFails ? 1 : 0, logger.Warnings.Count);
        Assert.Equal(0, unitOfWork.SaveCalls);
        Assert.Empty(profile.JobSeekerPortfolioMedia);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Delete_ShouldRejectInvalidIdBeforeProfileLookup(long mediaId)
    {
        var repository = new FakePortfolioRepository(null);
        var storage = new FakeFileStorage();
        var unitOfWork = new FakeUnitOfWork();

        var exception = await Assert.ThrowsAsync<AppException>(() => DeleteHandler(repository, storage, unitOfWork)
            .HandleAsync(new DeletePortfolioMediaCommand(mediaId)));

        AssertValidationError(exception, 2012);
        Assert.Equal(0, repository.GetCalls);
        Assert.Equal(0, unitOfWork.SaveCalls);
        Assert.Empty(storage.DeletedUrls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddMedia_ShouldAcceptUrlAndCaptionAtMaximumLengthAfterTrimming(bool upload)
    {
        const string prefix = "https://example.com/";
        var url = prefix + new string('a', 500 - prefix.Length);
        var caption = new string('c', 500);
        var repository = new FakePortfolioRepository(JobSeekerWith());
        var unitOfWork = new FakeUnitOfWork();
        using var stream = new MemoryStream([1]);

        var result = upload
            ? await UploadHandler(repository, new FakeFileStorage { UploadedUrl = "  " + url + "  " }, unitOfWork)
                .HandleAsync(new UploadPortfolioMediaCommand(stream, "image.jpg", "image/jpeg", 1, PortfolioMediaType.Image, "  " + caption + "  "))
            : await LinkHandler(repository, unitOfWork).HandleAsync(new AddPortfolioLinkCommand("  " + url + "  ", "  " + caption + "  "));

        Assert.Equal(url, result.Value.MediaUrl);
        Assert.Equal(caption, result.Value.Caption);
        Assert.Equal(1, unitOfWork.SaveCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadRetainsAssetWhenCommitOrRollbackOutcomeIsUncertain(bool rollbackFails)
    {
        var storage = new FakeFileStorage();
        var unit = new FakeUnitOfWork
        {
            SaveException = rollbackFails ? new InvalidOperationException("Save failed") : null,
            CommitException = rollbackFails ? null : new InvalidOperationException("Commit response lost"),
            RollbackException = rollbackFails ? new InvalidOperationException("Rollback response lost") : null
        };
        using var stream = new MemoryStream([1]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => UploadHandler(new FakePortfolioRepository(JobSeekerWith()), storage, unit)
            .HandleAsync(new(stream, "image.jpg", "image/jpeg", 1, PortfolioMediaType.Image, null)));
        Assert.Empty(storage.DeletedUrls);
        Assert.Equal(1, unit.RollbackCalls);
    }

    [Fact]
    public async Task UploadFinishesNetworkTransferBeforeTakingMutationLock()
    {
        var unit = new FakeUnitOfWork();
        var repository = new FakePortfolioRepository(JobSeekerWith()) { OnMutationRead = () => Assert.True(unit.IsActive) };
        var storage = new FakeFileStorage { OnUpload = () => Assert.False(unit.IsActive) };
        using var stream = new MemoryStream([1]);
        await UploadHandler(repository, storage, unit).HandleAsync(new(stream, "image.jpg", "image/jpeg", 1, PortfolioMediaType.Image, null));
        Assert.Equal(1, unit.CommitCalls);
        Assert.False(unit.IsActive);
    }

    [Fact]
    public async Task DeleteDoesNotRemoveStoredAssetBeforeSuccessfulCommit()
    {
        var storage = new FakeFileStorage();
        var unit = new FakeUnitOfWork { CommitException = new InvalidOperationException("Commit response lost") };
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DeleteHandler(new FakePortfolioRepository(JobSeekerWith(Media(1))), storage, unit).HandleAsync(new(1)));
        Assert.Empty(storage.DeletedUrls);
        Assert.Equal(1, unit.RollbackCalls);
    }

    private static void AssertValidationError(AppException exception, int expectedCode)
    {
        Assert.Equal(expectedCode, exception.ErrorCode.Code);
        Assert.Equal(ErrorType.Validation, exception.ErrorCode.Type);
    }

    private static UploadPortfolioMediaHandler UploadHandler(
        IJobSeekerPortfolioMediaRepository repository,
        IFileStorage storage,
        IUnitOfWork unitOfWork,
        bool authenticated = true,
        ICurrentUser? currentUser = null,
        ILogger<UploadPortfolioMediaHandler>? logger = null) =>
        new(currentUser ?? new FakeCurrentUser(authenticated ? "jobseeker-1" : null, authenticated), repository,
            storage, unitOfWork, new UploadPortfolioMediaValidator(),
            logger ?? NullLogger<UploadPortfolioMediaHandler>.Instance);

    private static AddPortfolioLinkHandler LinkHandler(
        IJobSeekerPortfolioMediaRepository repository,
        IUnitOfWork unitOfWork,
        ICurrentUser? currentUser = null) =>
        new(currentUser ?? new FakeCurrentUser("jobseeker-1", true), repository,
            unitOfWork, new AddPortfolioLinkValidator());

    private static ReorderPortfolioMediaHandler ReorderHandler(
        IJobSeekerPortfolioMediaRepository repository,
        IUnitOfWork unitOfWork,
        ICurrentUser? currentUser = null) =>
        new(currentUser ?? new FakeCurrentUser("jobseeker-1", true), repository,
            unitOfWork, new ReorderPortfolioMediaValidator());

    private static DeletePortfolioMediaHandler DeleteHandler(
        IJobSeekerPortfolioMediaRepository repository,
        IFileStorage storage,
        IUnitOfWork unitOfWork,
        ICurrentUser? currentUser = null,
        ILogger<DeletePortfolioMediaHandler>? logger = null) =>
        new(currentUser ?? new FakeCurrentUser("jobseeker-1", true), repository,
            storage, unitOfWork, new DeletePortfolioMediaValidator(),
            logger ?? NullLogger<DeletePortfolioMediaHandler>.Instance);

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
        private readonly List<JobSeekerPortfolioIdempotencyRecord> _idempotencyRecords = [];

        public FakePortfolioRepository(JobSeeker? jobSeeker) => _jobSeeker = jobSeeker;

        public int GetCalls { get; private set; }
        public string? RequestedJobSeekerId { get; private set; }
        public CancellationToken GetToken { get; private set; }
        public JobSeekerPortfolioMedia? Removed { get; private set; }
        public Action? OnMutationRead { get; init; }
        public IReadOnlyList<JobSeekerPortfolioIdempotencyRecord> IdempotencyRecords => _idempotencyRecords;

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            GetCalls++;
            return Task.FromResult(_jobSeeker is not null);
        }

        public Task<JobSeeker?> GetForUpdateAsync(
            string jobSeekerId,
            CancellationToken cancellationToken = default)
        {
            OnMutationRead?.Invoke();
            GetCalls++;
            RequestedJobSeekerId = jobSeekerId;
            GetToken = cancellationToken;
            return Task.FromResult(_jobSeeker);
        }

        public Task<JobSeekerPortfolioIdempotencyRecord?> FindIdempotencyRecordAsync(
            string jobSeekerId,
            PortfolioCreationOperationType operationType,
            string idempotencyKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_idempotencyRecords.SingleOrDefault(record =>
                record.JobSeekerId == jobSeekerId
                && record.OperationType == operationType
                && record.IdempotencyKey == idempotencyKey));

        public void AddIdempotencyRecord(JobSeekerPortfolioIdempotencyRecord record)
        {
            if (record.MediaId == 0 && _jobSeeker is not null)
            {
                var created = _jobSeeker.JobSeekerPortfolioMedia.LastOrDefault();
                if (created is not null && created.Id == 0)
                {
                    created.Id = _jobSeeker.JobSeekerPortfolioMedia.Count;
                    record.MediaId = created.Id;
                }
            }
            _idempotencyRecords.Add(record);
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
        public Action? OnUpload { get; init; }

        public Task<string> UploadFileAsync(
            Stream fileStream,
            string fileName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            OnUpload?.Invoke();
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
        public Exception? CommitException { get; init; }
        public Exception? RollbackException { get; init; }
        public int CommitCalls { get; private set; }
        public int RollbackCalls { get; private set; }
        public bool IsActive { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            return SaveException is null
                ? Task.FromResult(1)
                : Task.FromException<int>(SaveException);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        { IsActive = true; return Task.CompletedTask; }
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            CommitCalls++;
            if (CommitException is not null) return Task.FromException(CommitException);
            IsActive = false;
            return Task.CompletedTask;
        }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            RollbackCalls++;
            if (RollbackException is not null) return Task.FromException(RollbackException);
            IsActive = false;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<Exception?> Warnings { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
                Warnings.Add(exception);
        }
    }
}
