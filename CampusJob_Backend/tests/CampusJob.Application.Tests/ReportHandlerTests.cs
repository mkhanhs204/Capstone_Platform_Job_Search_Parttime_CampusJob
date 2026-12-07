using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Report;
using CampusJob.Application.Features.Report.Commands.CreateReport;
using CampusJob.Application.Features.Report.Commands.CreationModerationAction;
using CampusJob.Application.Features.Report.Commands.UpdateReportStatus;
using CampusJob.Application.Features.Report.Commands.UploadEvidenceImage;
using CampusJob.Application.Features.Report.DTOs;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Application.Features.Report.Queries.GetReportDetail;
using CampusJob.Application.Features.Report.Queries.GetReports;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Entities;
using ReportEntity = CampusJob.Domain.Entities.Report;

namespace CampusJob.Application.Tests;

public class ReportHandlerTests
{
    private static CreateReportCommand ValidCommand() => new()
    {
        TargetType = ReportTargetType.Post,
        TargetId = "1",
        Reason = "Spam content",
        EvidenceImageUrls = ["https://res.cloudinary.com/demo/image/upload/v1/evidence.jpg"]
    };

    [Theory]
    [InlineData(ReportTargetType.User, "user-001")]
    [InlineData(ReportTargetType.Job, "1")]
    [InlineData(ReportTargetType.Application, "2")]
    [InlineData(ReportTargetType.Review, "3")]
    [InlineData(ReportTargetType.Post, "4")]
    [InlineData(ReportTargetType.Comment, "5")]
    public async Task Create_StoresAuthenticatedReporterAndPendingStatus(ReportTargetType type, string targetId)
    {
        var store = new Store();
        var command = ValidCommand();
        command.TargetType = type;
        command.TargetId = targetId;
        var result = await new CreateReportHandler(store, store, new()).HandleAsync(command, "reporter");
        Assert.Equal(100, result.Value);
        Assert.Equal("reporter", store.Added!.ReporterId);
        Assert.Equal(type, store.Added.TargetType);
        Assert.Equal(targetId, store.Added.TargetId);
        Assert.Equal(ReportStatus.Pending, store.Added.Status);
        Assert.Equal(
            ["https://res.cloudinary.com/demo/image/upload/v1/evidence.jpg"],
            ReportEvidenceSerializer.Deserialize(store.Added.EvidenceImagesJson));
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task Create_AllowsNullOrEmptyEvidenceImages()
    {
        var storeForNull = new Store();
        var withoutImages = ValidCommand();
        withoutImages.EvidenceImageUrls = null;

        var resNull = await new CreateReportHandler(storeForNull, storeForNull, new()).HandleAsync(withoutImages, "reporter");
        Assert.Equal(100, resNull.Value);
        Assert.Null(storeForNull.Added!.EvidenceImagesJson);
        Assert.Empty(ReportEvidenceSerializer.Deserialize(storeForNull.Added.EvidenceImagesJson));
        Assert.Equal(1, storeForNull.Saves);

        var storeForEmpty = new Store();
        var emptyImages = ValidCommand();
        emptyImages.EvidenceImageUrls = [];

        var resEmpty = await new CreateReportHandler(storeForEmpty, storeForEmpty, new()).HandleAsync(emptyImages, "reporter");
        Assert.Equal(100, resEmpty.Value);
        Assert.Null(storeForEmpty.Added!.EvidenceImagesJson);
        Assert.Empty(ReportEvidenceSerializer.Deserialize(storeForEmpty.Added.EvidenceImagesJson));
        Assert.Equal(1, storeForEmpty.Saves);
    }

    [Fact]
    public async Task Create_RejectsInvalidOrTooManyEvidenceImagesWithoutSaving()
    {
        var store = new Store();
        var handler = new CreateReportHandler(store, store, new());

        var invalid = ValidCommand();
        invalid.EvidenceImageUrls = ["not-a-valid-url"];
        var exUrl = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(invalid, "reporter"));
        Assert.Same(ErrorCode.ReportEvidenceInvalid, exUrl.ErrorCode);

        invalid.EvidenceImageUrls = ["   "];
        var exBlank = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(invalid, "reporter"));
        Assert.Same(ErrorCode.ReportEvidenceInvalid, exBlank.ErrorCode);

        invalid.EvidenceImageUrls = Enumerable.Range(1, 2).Select(i => $"https://cdn.example.com/{i}.jpg").ToList();
        var exTooMany = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(invalid, "reporter"));
        Assert.Same(ErrorCode.ReportEvidenceInvalid, exTooMany.ErrorCode);

        Assert.Equal(0, store.Saves);
        Assert.Null(store.Added);
    }

    [Fact]
    public async Task UploadEvidenceImage_ValidatesFormatSizeAndUploadsValidPng()
    {
        var storage = new FakeFileStorage();
        var handler = new UploadReportEvidenceImageHandler(storage);

        using var badStream = new MemoryStream("not an image"u8.ToArray());
        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(badStream, "image/png", badStream.Length, "reporter"));

        var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00 };
        using var pngStream = new MemoryStream(pngHeader);
        var result = await handler.HandleAsync(pngStream, "image/png", pngHeader.Length, "reporter");

        Assert.True(result.IsSuccess);
        Assert.StartsWith("https://res.cloudinary.com/demo/", result.Value);
        Assert.Equal("image/png", storage.LastContentType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_RejectsBlankReason(string? reason)
    {
        var store = new Store();
        var command = ValidCommand();
        command.Reason = reason;
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateReportHandler(store, store, new()).HandleAsync(command, "reporter"));
        Assert.Same(ErrorCode.ReportReasonRequired, ex.ErrorCode);
        Assert.Equal(0, store.Saves);
        Assert.Null(store.Added);
    }

    [Fact]
    public async Task CreateReport_ThrowsWhenReportingOwnContent()
    {
        var store = new Store { IsTargetOwnedByUser = true };
        var command = ValidCommand();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateReportHandler(store, store, new()).HandleAsync(command, "reporter"));
        Assert.Same(ErrorCode.CannotReportOwnContent, ex.ErrorCode);
        Assert.Equal(0, store.Saves);
        Assert.Null(store.Added);
    }

    [Fact]
    public async Task CreateReport_Review_RejectsNonSubjectAndDuplicateReport()
    {
        var nonSubjectStore = new Store { IsReviewSubject = false };
        var cmd = new CreateReportCommand { TargetType = ReportTargetType.Review, TargetId = "42", Reason = "Sai sự thật" };
        var exForbidden = await Assert.ThrowsAsync<AppException>(() =>
            new CreateReportHandler(nonSubjectStore, nonSubjectStore, new()).HandleAsync(cmd, "stranger"));
        Assert.Same(ErrorCode.ReviewReportForbidden, exForbidden.ErrorCode);

        var dupStore = new Store { IsReviewSubject = true, HasUserReportedTarget = true };
        var exDup = await Assert.ThrowsAsync<AppException>(() =>
            new CreateReportHandler(dupStore, dupStore, new()).HandleAsync(cmd, "seeker-1"));
        Assert.Same(ErrorCode.ReviewReportAlreadyExists, exDup.ErrorCode);
    }

    [Fact]
    public async Task GetReportDetail_PopulatesReviewDetail_ForManager()
    {
        var store = new Store
        {
            ReviewDetailToReturn = new ReportReviewDetailDto
            {
                ReviewId = 42,
                Rating = 1,
                Comment = "Đánh giá không đúng thực tế",
                JobTitle = "Thiết kế banner Online",
                CompanyName = "ABC Studio"
            }
        };
        store.Rows.Add(new ReportEntity
        {
            Id = 500,
            ReporterId = "seeker-1",
            TargetType = ReportTargetType.Review,
            TargetId = "42",
            Reason = "Sai sự thật",
            Status = ReportStatus.Pending
        });

        var result = await new GetReportDetailHandler(store).HandleAsync(500, "manager-1", canManage: true);
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.ReviewDetail);
        Assert.Equal(42, result.Value.ReviewDetail!.ReviewId);
        Assert.Equal("Thiết kế banner Online", result.Value.ReviewDetail.JobTitle);
    }

    [Fact]
    public void Validator_EnforcesReasonLengthAndNormalizesInput()
    {
        var validator = new CreateReportCommandValidator();
        var command = ValidCommand();
        command.TargetId = " 0001 ";
        command.Reason = " " + new string('a', 1000) + " ";
        var input = validator.Validate(command);
        Assert.Equal("1", input.TargetId);
        Assert.Equal(1000, input.Reason.Length);
        command.Reason = new string('a', 1001);
        var ex = Assert.Throws<AppException>(() => validator.Validate(command));
        Assert.Same(ErrorCode.ReportReasonTooLong, ex.ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("9223372036854775808")]
    public void Validator_RejectsInvalidNumericTargetIds(string? id)
    {
        var command = ValidCommand();
        command.TargetId = id;
        var ex = Assert.Throws<AppException>(() => new CreateReportCommandValidator().Validate(command));
        Assert.Same(ErrorCode.ReportTargetIdInvalid, ex.ErrorCode);
    }

    [Fact]
    public void Validator_RejectsMissingOrUndefinedTypeAndOversizedUserId()
    {
        var command = ValidCommand();
        command.TargetType = null;
        Assert.Same(ErrorCode.ReportTargetTypeInvalid,
            Assert.Throws<AppException>(() => new CreateReportCommandValidator().Validate(command)).ErrorCode);
        command.TargetType = (ReportTargetType)99;
        Assert.Same(ErrorCode.ReportTargetTypeInvalid,
            Assert.Throws<AppException>(() => new CreateReportCommandValidator().Validate(command)).ErrorCode);
        command.TargetType = ReportTargetType.User;
        command.TargetId = new string('a', 50);
        Assert.Equal(50, new CreateReportCommandValidator().Validate(command).TargetId.Length);
        command.TargetId = new string('a', 51);
        Assert.Same(ErrorCode.ReportTargetIdInvalid,
            Assert.Throws<AppException>(() => new CreateReportCommandValidator().Validate(command)).ErrorCode);
    }

    [Fact]
    public async Task Create_RejectsMissingUserAndNonexistentTargetWithoutSaving()
    {
        var store = new Store();
        var handler = new CreateReportHandler(store, store, new());
        var auth = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(ValidCommand(), ""));
        Assert.Same(ErrorCode.AuthenticationRequired, auth.ErrorCode);
        store.TargetExists = false;
        var target = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(ValidCommand(), "reporter"));
        Assert.Same(ErrorCode.ReportTargetNotFound, target.ErrorCode);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task List_MineIsScopedToCurrentUserEvenForManager()
    {
        var store = new Store();
        var handler = new GetReportsHandler(store, new());
        var response = await handler.HandleAsync(new() { Limit = 1 }, "reporter", canManage: true, mine: true);
        Assert.Equal("reporter", store.LastReporterFilter);
        Assert.Single(response.Value.Items);
        Assert.True(response.Value.HasMore);
        Assert.Equal(3, response.Value.NextAfterId);
        Assert.Equal(2, store.LastTake);
        Assert.Equal("reporter", response.Value.Items[0].ReporterId);
    }

    [Fact]
    public async Task List_OnlyManagersCanReadAllAndSupportsCursorAndStatus()
    {
        var store = new Store();
        var handler = new GetReportsHandler(store, new());
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new(), "reporter", false));
        Assert.Same(ErrorCode.ReportForbidden, ex.ErrorCode);
        var response = await handler.HandleAsync(new() { AfterId = 3, Status = ReportStatus.Pending },
            "manager", true);
        Assert.Null(store.LastReporterFilter);
        Assert.Equal(new long[] { 2, 1 }, response.Value.Items.Select(r => r.Id));
        Assert.False(response.Value.HasMore);
        Assert.Null(response.Value.NextAfterId);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(51, null)]
    [InlineData(10, 0L)]
    [InlineData(10, -1L)]
    public async Task List_RejectsInvalidPagination(int limit, long? afterId)
    {
        var store = new Store();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new GetReportsHandler(store, new()).HandleAsync(new() { Limit = limit, AfterId = afterId }, "manager", true));
        Assert.Same(ErrorCode.ReportPaginationInvalid, ex.ErrorCode);
    }

    [Fact]
    public async Task List_RejectsUndefinedStatus()
    {
        var store = new Store();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new GetReportsHandler(store, new()).HandleAsync(new() { Status = (ReportStatus)99 }, "manager", true));
        Assert.Same(ErrorCode.ReportStatusInvalid, ex.ErrorCode);
    }

    [Theory]
    [InlineData("reporter", false)]
    [InlineData("manager", true)]
    public async Task Detail_AllowsOwnerOrManager(string userId, bool canManage)
    {
        var store = new Store();
        var result = await new GetReportDetailHandler(store).HandleAsync(1, userId, canManage);
        Assert.Equal("Spam", result.Value.Reason);
        Assert.Equal("reporter", result.Value.ReporterId);
    }

    [Fact]
    public async Task Detail_IncludesApplicationDetailOnlyForManager()
    {
        var store = new Store
        {
            ApplicationDetail = new ReportApplicationDetailDto
            {
                ApplicationId = 1,
                JobId = 10,
                JobTitle = "Phục vụ quán cà phê",
                CandidateId = "seeker-1",
                CandidateName = "Bùi Duy Khánh",
                HasCv = true,
                CvStorageReference = "https://cdn.example.com/cv.pdf"
            }
        };
        store.Rows[0].TargetType = ReportTargetType.Application;
        store.Rows[0].TargetId = "1";

        var managerResult = await new GetReportDetailHandler(store).HandleAsync(1, "manager", canManage: true);
        Assert.NotNull(managerResult.Value.ApplicationDetail);
        Assert.Equal("Bùi Duy Khánh", managerResult.Value.ApplicationDetail!.CandidateName);
        Assert.Equal("https://cdn.example.com/cv.pdf", managerResult.Value.ApplicationDetail.CvAccessUrl);

        var reporterResult = await new GetReportDetailHandler(store).HandleAsync(1, "reporter", canManage: false);
        Assert.Null(reporterResult.Value.ApplicationDetail);
    }

    [Fact]
    public async Task Detail_RejectsOtherUserAndMissingReport()
    {
        var store = new Store();
        var handler = new GetReportDetailHandler(store);
        var forbidden = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(1, "other", false));
        Assert.Same(ErrorCode.ReportForbidden, forbidden.ErrorCode);
        var missing = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(999, "manager", true));
        Assert.Same(ErrorCode.ReportNotFound, missing.ErrorCode);
    }

    [Fact]
    public async Task UpdateStatus_RequiresManagerAndDefinedStatus()
    {
        var store = new Store();
        var handler = new UpdateReportStatusHandler(store, store, new());
        var forbidden = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(1, new() { Status = ReportStatus.Accepted }, "reporter", false));
        Assert.Same(ErrorCode.ReportForbidden, forbidden.ErrorCode);
        foreach (var status in new ReportStatus?[] { null, (ReportStatus)99 })
        {
            var invalid = await Assert.ThrowsAsync<AppException>(() =>
                handler.HandleAsync(1, new() { Status = status }, "manager", true));
            Assert.Same(ErrorCode.ReportStatusInvalid, invalid.ErrorCode);
        }
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task UpdateStatus_SavesExistingReportAndRejectsMissingReport()
    {
        var store = new Store();
        var handler = new UpdateReportStatusHandler(store, store, new());
        var missing = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(999, new() { Status = ReportStatus.InReview }, "manager", true));
        Assert.Same(ErrorCode.ReportNotFound, missing.ErrorCode);
        using var source = new CancellationTokenSource();
        await handler.HandleAsync(1, new() { Status = ReportStatus.InReview }, "manager", true, source.Token);
        Assert.Equal(ReportStatus.InReview, store.Rows[0].Status);
        Assert.Equal(1, store.Saves);
        Assert.Equal(source.Token, store.LastSaveToken);
    }

    [Theory]
    [InlineData(ReportTargetType.Job, ModerationActionContentType.Job, ModerationActionAction.Hide, "Hidden")]
    [InlineData(ReportTargetType.Post, ModerationActionContentType.Post, ModerationActionAction.Hide, "Hidden")]
    [InlineData(ReportTargetType.Comment, ModerationActionContentType.Comment, ModerationActionAction.Hide, "Deleted")]
    [InlineData(ReportTargetType.Review, ModerationActionContentType.Review, ModerationActionAction.Hide, "Hidden")]
    [InlineData(ReportTargetType.User, ModerationActionContentType.User, ModerationActionAction.Block, "Blocked")]
    [InlineData(ReportTargetType.Application, ModerationActionContentType.User, ModerationActionAction.Block, "Blocked")]
    public async Task CreateModerationAction_UsesReportTargetAndReturnsGeneratedId(
        ReportTargetType targetType, ModerationActionContentType contentType, ModerationActionAction action,
        string expectedStatus)
    {
        var store = new Store();
        store.Rows[0].TargetType = targetType;
        store.Rows[0].Status = ReportStatus.InReview;
        using var source = new CancellationTokenSource();
        var before = DateTime.UtcNow;
        var result = await new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1, new()
        {
            Action = action,
            CreatedAtUtc = DateTime.UnixEpoch
        }, "manager", source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(101L, result.Value);
        Assert.Equal("manager", store.AddedModeration!.ModeratorId);
        Assert.Equal(1L, store.AddedModeration.ReportId);
        Assert.Equal(contentType, store.AddedModeration.ContentType);
        Assert.Equal(store.Rows[0].TargetId, store.AddedModeration.TargetId);
        Assert.Equal(targetType is ReportTargetType.User or ReportTargetType.Application ? "Active" : "Visible", store.AddedModeration.PreviousStatus);
        Assert.Equal(expectedStatus, store.AddedModeration.NewStatus);
        Assert.Equal(ReportStatus.InReview, store.Rows[0].Status);
        Assert.True(targetType switch
        {
            ReportTargetType.Job => store.Job.IsHidden,
            ReportTargetType.Post => store.Post.IsHidden,
            ReportTargetType.Comment => store.Comment.IsDeleted,
            ReportTargetType.Review => store.Review.IsHidden,
            ReportTargetType.User or ReportTargetType.Application => store.TargetUser.AccountStatus == AccountStatus.Blocked,
            _ => false
        });
        Assert.InRange(store.AddedModeration.CreatedAtUtc, before, DateTime.UtcNow);
        Assert.Equal(1, store.Saves);
        Assert.Equal(source.Token, store.LastModerationCreateToken);
        Assert.Equal(source.Token, store.LastSaveToken);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateModerationAction_RejectsMissingUserWithoutSaving(string userId)
    {
        var store = new Store();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1, new(), userId));

        Assert.Same(ErrorCode.AuthenticationRequired, ex.ErrorCode);
        Assert.Null(store.AddedModeration);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task CreateModerationAction_RejectsMissingReportWithoutSaving()
    {
        var store = new Store();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateModerationActionHandler(store, store, new(), store).HandleAsync(999, new(), "manager"));

        Assert.Same(ErrorCode.ReportNotFound, ex.ErrorCode);
        Assert.Null(store.AddedModeration);
        Assert.Equal(0, store.Saves);
    }

    [Theory]
    [InlineData((ReportTargetType)99)]
    public async Task CreateModerationAction_RejectsUnsupportedTargetTypeWithoutSaving(ReportTargetType targetType)
    {
        var store = new Store();
        store.Rows[0].TargetType = targetType;
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1, new(), "manager"));

        Assert.Same(ErrorCode.ReportTargetTypeInvalid, ex.ErrorCode);
        Assert.Null(store.AddedModeration);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task CreateModerationAction_ApplicationReportModeratesApplicantUserAndRecordsApplicantId()
    {
        var store = new Store();
        store.Application.Id = 42;
        store.Application.JobSeekerId = "seeker-42";
        store.TargetUser.Id = "seeker-42";
        store.Rows[0].TargetType = ReportTargetType.Application;
        store.Rows[0].TargetId = "42";

        var result = await new CreateModerationActionHandler(store, store, new(), store).HandleAsync(
            1, new() { Action = ModerationActionAction.Block, Reason = "Bùng ca nhiều lần" }, "manager");

        Assert.True(result.IsSuccess);
        Assert.Equal(AccountStatus.Blocked, store.TargetUser.AccountStatus);
        Assert.Equal(ModerationActionContentType.User, store.AddedModeration!.ContentType);
        Assert.Equal("seeker-42", store.AddedModeration.TargetId);
        Assert.Equal(1L, store.AddedModeration.ReportId);
        Assert.Equal("Active", store.AddedModeration.PreviousStatus);
        Assert.Equal("Blocked", store.AddedModeration.NewStatus);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task CreateModerationAction_ApplicationReportSupportsChangeAccountStatusAndRejectsBadIdsOrMissingApplicant()
    {
        var store = new Store();
        store.Application.Id = 42;
        store.Application.JobSeekerId = "seeker-42";
        store.TargetUser.Id = "seeker-42";
        store.Rows[0].TargetType = ReportTargetType.Application;
        store.Rows[0].TargetId = "abc";

        var invalidId = await Assert.ThrowsAsync<AppException>(() =>
            new CreateModerationActionHandler(store, store, new(), store).HandleAsync(
                1, new() { Action = ModerationActionAction.Block }, "manager"));
        Assert.Same(ErrorCode.ReportTargetIdInvalid, invalidId.ErrorCode);

        store.Rows[0].TargetId = "42";
        store.TargetUser.Id = "other-user";
        var missingUser = await Assert.ThrowsAsync<AppException>(() =>
            new CreateModerationActionHandler(store, store, new(), store).HandleAsync(
                1, new() { Action = ModerationActionAction.Block }, "manager"));
        Assert.Same(ErrorCode.ReportTargetNotFound, missingUser.ErrorCode);

        store.TargetUser.Id = "seeker-42";
        await new CreateModerationActionHandler(store, store, new(), store).HandleAsync(
            1, new() { Action = ModerationActionAction.ChangeAccountStatus, NewStatus = "SUSPENDED" }, "manager");
        Assert.Equal(AccountStatus.Suspended, store.TargetUser.AccountStatus);
        Assert.Equal("seeker-42", store.AddedModeration!.TargetId);
        Assert.Equal(1, store.Saves);
    }

    [Theory]
    [InlineData(ReportTargetType.Job, ModerationActionAction.Show, "Hidden", "Visible")]
    [InlineData(ReportTargetType.Post, ModerationActionAction.Show, "Hidden", "Visible")]
    [InlineData(ReportTargetType.Comment, ModerationActionAction.Show, "Deleted", "Visible")]
    [InlineData(ReportTargetType.Review, ModerationActionAction.Show, "Hidden", "Visible")]
    [InlineData(ReportTargetType.User, ModerationActionAction.Unblock, "Blocked", "Active")]
    [InlineData(ReportTargetType.Application, ModerationActionAction.Unblock, "Blocked", "Active")]
    public async Task CreateModerationAction_CapturesExistingTargetStateBeforeRestoring(
        ReportTargetType targetType, ModerationActionAction action, string previousStatus, string newStatus)
    {
        var store = new Store();
        store.Rows[0].TargetType = targetType;
        store.Job.IsHidden = store.Post.IsHidden = store.Review.IsHidden = store.Comment.IsDeleted = true;
        store.TargetUser.AccountStatus = AccountStatus.Blocked;

        await new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1, new() { Action = action }, "manager");

        Assert.Equal(previousStatus, store.AddedModeration!.PreviousStatus);
        Assert.Equal(newStatus, store.AddedModeration.NewStatus);
        Assert.True(targetType switch
        {
            ReportTargetType.Job => !store.Job.IsHidden,
            ReportTargetType.Post => !store.Post.IsHidden,
            ReportTargetType.Comment => !store.Comment.IsDeleted,
            ReportTargetType.Review => !store.Review.IsHidden,
            ReportTargetType.User or ReportTargetType.Application => store.TargetUser.AccountStatus == AccountStatus.Active,
            _ => false
        });
        Assert.Equal(1, store.Saves);
    }

    [Theory]
    [InlineData(ModerationActionAction.Approve, JobManagerModerationStatus.Approved)]
    [InlineData(ModerationActionAction.Reject, JobManagerModerationStatus.Rejected)]
    public async Task CreateModerationAction_UpdatesJobModerationStatus(
        ModerationActionAction action, JobManagerModerationStatus expectedStatus)
    {
        var store = new Store();
        store.Rows[0].TargetType = ReportTargetType.Job;

        await new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1, new() { Action = action }, "manager");

        Assert.Equal(JobManagerModerationStatus.Pending.ToString(), store.AddedModeration!.PreviousStatus);
        Assert.Equal(expectedStatus.ToString(), store.AddedModeration.NewStatus);
        Assert.Equal(expectedStatus, store.Job.ManagerModerationStatus);
        Assert.Equal(JobStatus.Draft, store.Job.Status);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task CreateModerationAction_HideJobFromReport_AlsoMarksManagerModerationRejectedAndUpdatesVersion()
    {
        var store = new Store();
        store.Rows[0].TargetType = ReportTargetType.Job;
        store.Job.Status = JobStatus.Open;
        store.Job.IsHidden = false;
        store.Job.AiModerationStatus = JobAiModerationStatus.Approved;
        store.Job.ManagerModerationStatus = JobManagerModerationStatus.NotRequired;
        var initialVersion = store.Job.Version;

        await new CreateModerationActionHandler(store, store, new(), store).HandleAsync(
            1, new() { Action = ModerationActionAction.Hide, Reason = "Tin lừa đảo đặt cọc" }, "manager");

        Assert.True(store.Job.IsHidden);
        Assert.Equal(JobManagerModerationStatus.Rejected, store.Job.ManagerModerationStatus);
        Assert.NotEqual(initialVersion, store.Job.Version);
        Assert.Equal("Visible", store.AddedModeration!.PreviousStatus);
        Assert.Equal("Hidden", store.AddedModeration.NewStatus);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task CreateModerationAction_ShowJobFromReport_RestoresRejectedModerationToApproved()
    {
        var store = new Store();
        store.Rows[0].TargetType = ReportTargetType.Job;
        store.Job.Status = JobStatus.Open;
        store.Job.IsHidden = true;
        store.Job.ManagerModerationStatus = JobManagerModerationStatus.Rejected;
        var initialVersion = store.Job.Version;

        await new CreateModerationActionHandler(store, store, new(), store).HandleAsync(
            1, new() { Action = ModerationActionAction.Show, Reason = "Khôi phục tin sau xác minh" }, "manager");

        Assert.False(store.Job.IsHidden);
        Assert.Equal(JobManagerModerationStatus.Approved, store.Job.ManagerModerationStatus);
        Assert.NotEqual(initialVersion, store.Job.Version);
        Assert.Equal("Hidden", store.AddedModeration!.PreviousStatus);
        Assert.Equal("Visible", store.AddedModeration.NewStatus);
        Assert.Equal(1, store.Saves);
    }

    [Theory]
    [InlineData("pending_verification", AccountStatus.PendingVerification)]
    [InlineData(" SUSPENDED ", AccountStatus.Suspended)]
    [InlineData("Deactivated", AccountStatus.Deactivated)]
    public async Task CreateModerationAction_ChangesAccountToValidatedRequestedStatus(
        string newStatus, AccountStatus expectedStatus)
    {
        var store = new Store();
        store.Rows[0].TargetType = ReportTargetType.User;
        var before = DateTime.UtcNow;

        await new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1,
            new() { Action = ModerationActionAction.ChangeAccountStatus, NewStatus = newStatus }, "manager");

        Assert.Equal(AccountStatus.Active.ToString(), store.AddedModeration!.PreviousStatus);
        Assert.Equal(expectedStatus.ToString(), store.AddedModeration.NewStatus);
        Assert.Equal(expectedStatus, store.TargetUser.AccountStatus);
        Assert.InRange(store.TargetUser.UpdatedAtUtc, before, DateTime.UtcNow);
        Assert.Equal(1, store.Saves);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Resolved")]
    [InlineData("99")]
    [InlineData("3")]
    public async Task CreateModerationAction_RejectsInvalidAccountStatusWithoutChangingTarget(string? newStatus)
    {
        var store = new Store();
        store.Rows[0].TargetType = ReportTargetType.User;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1,
                new() { Action = ModerationActionAction.ChangeAccountStatus, NewStatus = newStatus }, "manager"));

        Assert.Same(ErrorCode.ModerationStatusInvalid, ex.ErrorCode);
        Assert.Equal(AccountStatus.Active, store.TargetUser.AccountStatus);
        Assert.Null(store.AddedModeration);
        Assert.Equal(0, store.Saves);
    }

    [Theory]
    [InlineData(ReportTargetType.Job, ModerationActionAction.Block)]
    [InlineData(ReportTargetType.Post, ModerationActionAction.Approve)]
    [InlineData(ReportTargetType.Comment, ModerationActionAction.Block)]
    [InlineData(ReportTargetType.Review, ModerationActionAction.Reject)]
    [InlineData(ReportTargetType.User, ModerationActionAction.Hide)]
    [InlineData(ReportTargetType.User, (ModerationActionAction)99)]
    [InlineData(ReportTargetType.Application, ModerationActionAction.Hide)]
    public async Task CreateModerationAction_RejectsInvalidActionWithoutChangingTarget(
        ReportTargetType targetType, ModerationActionAction action)
    {
        var store = new Store();
        store.Rows[0].TargetType = targetType;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1, new() { Action = action }, "manager"));

        Assert.Same(ErrorCode.ModerationActionInvalid, ex.ErrorCode);
        Assert.False(store.Job.IsHidden || store.Post.IsHidden || store.Review.IsHidden || store.Comment.IsDeleted);
        Assert.Equal(JobManagerModerationStatus.Pending, store.Job.ManagerModerationStatus);
        Assert.Equal(AccountStatus.Active, store.TargetUser.AccountStatus);
        Assert.Null(store.AddedModeration);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task CreateModerationAction_RejectsStatusThatDisagreesWithActionBeforeChangingTarget()
    {
        var store = new Store();
        store.Rows[0].TargetType = ReportTargetType.Post;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1,
                new() { Action = ModerationActionAction.Hide, NewStatus = "Resolved" }, "manager"));

        Assert.Same(ErrorCode.ModerationStatusInvalid, ex.ErrorCode);
        Assert.False(store.Post.IsHidden);
        Assert.Null(store.AddedModeration);
        Assert.Equal(0, store.Saves);
    }

    [Theory]
    [InlineData(ReportTargetType.Job)]
    [InlineData(ReportTargetType.Post)]
    [InlineData(ReportTargetType.Comment)]
    [InlineData(ReportTargetType.Review)]
    [InlineData(ReportTargetType.User)]
    [InlineData(ReportTargetType.Application)]
    public async Task CreateModerationAction_RejectsMissingTargetWithoutSaving(ReportTargetType targetType)
    {
        var store = new Store { TargetExists = false };
        store.Rows[0].TargetType = targetType;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateModerationActionHandler(store, store, new(), store).HandleAsync(1, new(), "manager"));

        Assert.Same(ErrorCode.ReportTargetNotFound, ex.ErrorCode);
        Assert.Null(store.AddedModeration);
        Assert.Equal(0, store.Saves);
    }

    private sealed class Store : IReportRepository, IModerationRepository, IUnitOfWork
    {
        public Job Job { get; } = new() { Id = 1, ManagerModerationStatus = JobManagerModerationStatus.Pending };
        public Post Post { get; } = new() { Id = 1 };
        public PostComment Comment { get; } = new() { Id = 1 };
        public Review Review { get; } = new() { Id = 1 };
        public User TargetUser { get; } = new() { Id = "1", AccountStatus = AccountStatus.Active };
        public CampusJob.Domain.Entities.Application Application { get; } = new() { Id = 1, JobSeekerId = "1", JobId = 1 };
        public List<ReportEntity> Rows { get; } =
        [
            new() { Id = 1, ReporterId = "reporter", TargetId = "1", Reason = "Spam" },
            new() { Id = 2, ReporterId = "other", TargetId = "2", Reason = "Spam" },
            new() { Id = 3, ReporterId = "reporter", TargetId = "3", Reason = "Spam" }
        ];
        public bool TargetExists { get; set; } = true;
        public bool IsTargetOwnedByUser { get; set; } = false;
        public ReportApplicationDetailDto? ApplicationDetail { get; set; }
        public Task<ReportApplicationDetailDto?> GetApplicationDetailAsync(long applicationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ApplicationDetail is not null && ApplicationDetail.ApplicationId == applicationId ? ApplicationDetail : null);
        public Task<IReadOnlyList<ModerationDto>> GetPendingJobsAsync(
            long? afterId, int take, ModerationJobFilters filters, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModerationDto>>(Array.Empty<ModerationDto>());
        public ReportEntity? Added { get; private set; }
        public ModerationAction? AddedModeration { get; private set; }
        public int Saves { get; private set; }
        public int LastTake { get; private set; }
        public string? LastReporterFilter { get; private set; }
        public CancellationToken LastSaveToken { get; private set; }
        public CancellationToken LastModerationCreateToken { get; private set; }
        public Task<bool> TargetExistsAsync(ReportTargetType targetType, string targetId, CancellationToken cancellationToken = default) =>
            Task.FromResult(TargetExists);
        public bool IsReviewSubject { get; set; } = true;
        public bool HasUserReportedTarget { get; set; }
        public ReportReviewDetailDto? ReviewDetailToReturn { get; set; }
        public Task<bool> IsTargetOwnedByUserAsync(ReportTargetType targetType, string targetId, string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(IsTargetOwnedByUser);
        public Task<bool> IsReviewSubjectAsync(long reviewId, string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(IsReviewSubject);
        public Task<bool> HasUserReportedTargetAsync(ReportTargetType targetType, string targetId, string reporterId, CancellationToken cancellationToken = default) =>
            Task.FromResult(HasUserReportedTarget);
        public Task<ReportReviewDetailDto?> GetReviewDetailAsync(long reviewId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ReviewDetailToReturn);
        public Task EnrichTargetTitlesAsync(IReadOnlyList<ReportDto> items, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<Job?> GetJobForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(TargetExists && Job.Id == id ? Job : null);
        public Task<Post?> GetPostForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(TargetExists && Post.Id == id ? Post : null);
        public Task<PostComment?> GetCommentForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(TargetExists && Comment.Id == id ? Comment : null);
        public Task<Review?> GetReviewForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(TargetExists && Review.Id == id ? Review : null);
        public Task<User?> GetUserForModerationAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult(TargetExists && TargetUser.Id == id ? TargetUser : null);
        public Task<CampusJob.Domain.Entities.Application?> GetApplicationForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(TargetExists && Application.Id == id ? Application : null);
        public Task CreateReportAsync(ReportEntity report, CancellationToken cancellationToken = default)
        {
            report.Id = 100;
            Added = report;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<string>> NotifyManagersNewReportAsync(ReportEntity report, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        public Task<IReadOnlyList<string>> NotifyReportResolvedAsync(ReportEntity report, ReportStatus newStatus, string? managerId, string? managerNote = null, string? actionNote = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        public Task<IReadOnlyList<ModerationDto>> GetHistoryJobsAsync(long? afterId, int take,
            ModerationJobFilters filters, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task CreateModerationActionAsync(ModerationAction moderation, CancellationToken cancellationToken = default)
        {
            AddedModeration = moderation;
            LastModerationCreateToken = cancellationToken;
            return Task.CompletedTask;
        }
        public Task<ReportEntity?> GetByIdAsync(long reportId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rows.FirstOrDefault(r => r.Id == reportId));
        public Task<IReadOnlyList<ReportDto>> GetReportAsync(CancellationToken cancellationToken = default) =>
            GetReportsAsync(null, int.MaxValue, new(), null, cancellationToken);
        public Task<IReadOnlyList<ReportDto>> GetReportsAsync(long? afterId, int take,
            ReportFilters filters, string? reporterId, CancellationToken cancellationToken = default)
        {
            LastTake = take;
            LastReporterFilter = reporterId;
            return Task.FromResult<IReadOnlyList<ReportDto>>(Rows
                .Where(r => (!afterId.HasValue || r.Id < afterId) &&
                    (!filters.Status.HasValue || r.Status == filters.Status) && (reporterId == null || r.ReporterId == reporterId))
                .OrderByDescending(r => r.Id).Take(take)
                .Select(r => new ReportDto
                {
                    Id = r.Id, ReporterId = r.ReporterId, TargetId = r.TargetId,
                    TargetType = r.TargetType, Reason = r.Reason, Status = r.Status, CreatedAtUtc = r.CreatedAtUtc
                }).ToList());
        }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            LastSaveToken = cancellationToken;
            Saves++;
            if (AddedModeration is not null)
                AddedModeration.Id = 101;
            return Task.FromResult(1);
        }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public string? LastContentType { get; private set; }
        public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default)
        {
            LastContentType = contentType;
            return Task.FromResult($"https://res.cloudinary.com/demo/image/upload/v1/{fileName}");
        }
        public Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
