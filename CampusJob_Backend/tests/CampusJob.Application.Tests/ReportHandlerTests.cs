using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Report.Commands.CreateReport;
using CampusJob.Application.Features.Report.Commands.CreationModerationAction;
using CampusJob.Application.Features.Report.Commands.UpdateReportStatus;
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
        TargetType = ReportTargetType.Post, TargetId = "1", Reason = "Spam content"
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
        Assert.Equal(1, store.Saves);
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
        Assert.Equal(targetType == ReportTargetType.User ? "Active" : "Visible", store.AddedModeration.PreviousStatus);
        Assert.Equal(expectedStatus, store.AddedModeration.NewStatus);
        Assert.Equal(ReportStatus.InReview, store.Rows[0].Status);
        Assert.True(targetType switch
        {
            ReportTargetType.Job => store.Job.IsHidden,
            ReportTargetType.Post => store.Post.IsHidden,
            ReportTargetType.Comment => store.Comment.IsDeleted,
            ReportTargetType.Review => store.Review.IsHidden,
            ReportTargetType.User => store.TargetUser.AccountStatus == AccountStatus.Blocked,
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
    [InlineData(ReportTargetType.Application)]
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

    [Theory]
    [InlineData(ReportTargetType.Job, ModerationActionAction.Show, "Hidden", "Visible")]
    [InlineData(ReportTargetType.Post, ModerationActionAction.Show, "Hidden", "Visible")]
    [InlineData(ReportTargetType.Comment, ModerationActionAction.Show, "Deleted", "Visible")]
    [InlineData(ReportTargetType.Review, ModerationActionAction.Show, "Hidden", "Visible")]
    [InlineData(ReportTargetType.User, ModerationActionAction.Unblock, "Blocked", "Active")]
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
            ReportTargetType.User => store.TargetUser.AccountStatus == AccountStatus.Active,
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
        public List<ReportEntity> Rows { get; } =
        [
            new() { Id = 1, ReporterId = "reporter", TargetId = "1", Reason = "Spam" },
            new() { Id = 2, ReporterId = "other", TargetId = "2", Reason = "Spam" },
            new() { Id = 3, ReporterId = "reporter", TargetId = "3", Reason = "Spam" }
        ];
        public bool TargetExists { get; set; } = true;
        public bool IsTargetOwnedByUser { get; set; } = false;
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
        public Task<bool> IsTargetOwnedByUserAsync(ReportTargetType targetType, string targetId, string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(IsTargetOwnedByUser);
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
}
