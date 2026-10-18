using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Report.Commands.CreateReport;
using CampusJob.Application.Features.Report.Commands.UpdateReportStatus;
using CampusJob.Application.Features.Report.DTOs;
using CampusJob.Application.Features.Report.Queries.GetReportDetail;
using CampusJob.Application.Features.Report.Queries.GetReports;
using CampusJob.Domain.Enums;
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
        var handler = new GetReportsHandler(store);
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
        var handler = new GetReportsHandler(store);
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
            new GetReportsHandler(store).HandleAsync(new() { Limit = limit, AfterId = afterId }, "manager", true));
        Assert.Same(ErrorCode.ReportPaginationInvalid, ex.ErrorCode);
    }

    [Fact]
    public async Task List_RejectsUndefinedStatus()
    {
        var store = new Store();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new GetReportsHandler(store).HandleAsync(new() { Status = (ReportStatus)99 }, "manager", true));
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
        var handler = new UpdateReportStatusHandler(store, store);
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
        var handler = new UpdateReportStatusHandler(store, store);
        var missing = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(999, new() { Status = ReportStatus.InReview }, "manager", true));
        Assert.Same(ErrorCode.ReportNotFound, missing.ErrorCode);
        using var source = new CancellationTokenSource();
        await handler.HandleAsync(1, new() { Status = ReportStatus.InReview }, "manager", true, source.Token);
        Assert.Equal(ReportStatus.InReview, store.Rows[0].Status);
        Assert.Equal(1, store.Saves);
        Assert.Equal(source.Token, store.LastSaveToken);
    }

    private sealed class Store : IReportRepository, IUnitOfWork
    {
        public List<ReportEntity> Rows { get; } =
        [
            new() { Id = 1, ReporterId = "reporter", TargetId = "1", Reason = "Spam" },
            new() { Id = 2, ReporterId = "other", TargetId = "2", Reason = "Spam" },
            new() { Id = 3, ReporterId = "reporter", TargetId = "3", Reason = "Spam" }
        ];
        public bool TargetExists { get; set; } = true;
        public ReportEntity? Added { get; private set; }
        public int Saves { get; private set; }
        public int LastTake { get; private set; }
        public string? LastReporterFilter { get; private set; }
        public CancellationToken LastSaveToken { get; private set; }
        public Task<bool> TargetExistsAsync(ReportTargetType targetType, string targetId, CancellationToken cancellationToken = default) =>
            Task.FromResult(TargetExists);
        public Task CreateReportAsync(ReportEntity report, CancellationToken cancellationToken = default)
        {
            report.Id = 100;
            Added = report;
            return Task.CompletedTask;
        }
        public Task<ReportEntity?> GetByIdAsync(long reportId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rows.FirstOrDefault(r => r.Id == reportId));
        public Task<IReadOnlyList<ReportDto>> GetReportAsync(CancellationToken cancellationToken = default) =>
            GetReportsAsync(null, int.MaxValue, null, null, cancellationToken);
        public Task<IReadOnlyList<ReportDto>> GetReportsAsync(long? afterId, int take,
            ReportStatus? status, string? reporterId, CancellationToken cancellationToken = default)
        {
            LastTake = take;
            LastReporterFilter = reporterId;
            return Task.FromResult<IReadOnlyList<ReportDto>>(Rows
                .Where(r => (!afterId.HasValue || r.Id < afterId) &&
                    (!status.HasValue || r.Status == status) && (reporterId == null || r.ReporterId == reporterId))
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
            return Task.FromResult(1);
        }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
