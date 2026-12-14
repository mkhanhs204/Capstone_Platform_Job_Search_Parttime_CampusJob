using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using System.Text.Json;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using Xunit;

namespace CampusJob.Application.Tests;

public class CreateJobPostingHandlerTests
{
    private class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter_test_1";
        public string? Email { get; set; } = "recruiter@campusjob.test";
        public string? Role { get; set; } = "Recruiter";
        public bool IsAuthenticated { get; set; } = true;
    }

    private class FakeJobRepository : IJobRepository
    {
        public readonly HashSet<int> ExistingCategoryIds = new();
        public readonly List<Job> AddedJobs = new();
        public bool ThrowOnAdd { get; set; } = false;
        public int DraftCountToReturn { get; set; } = 0;

        public Task<int> CountDraftJobsByRecruiterAsync(string recruiterId, CancellationToken cancellationToken = default)
            => Task.FromResult(DraftCountToReturn);

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(AddedJobs.FirstOrDefault(j => j.Id == id));
        }

        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Job>>(AddedJobs.Where(j => j.Status == JobStatus.Open).ToList());
        }

        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Job>>(AddedJobs.Where(j => j.RecruiterId == recruiterId).ToList());
        }

        public Task AddAsync(Job job, CancellationToken cancellationToken = default)
        {
            if (ThrowOnAdd)
                throw new InvalidOperationException("Simulated database failure during AddAsync.");

            job.Id = AddedJobs.Count + 1;
            AddedJobs.Add(job);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ExistingCategoryIds.Contains(categoryId));
        }

        public Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(
            string recruiterId,
            string? keyword,
            JobStatus? status,
            bool? isHidden,
            JobAiModerationStatus? aiModerationStatus,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var query = AddedJobs.Where(j => j.RecruiterId == recruiterId);
            if (!string.IsNullOrWhiteSpace(keyword)) query = query.Where(j => j.Title.Contains(keyword));
            if (status.HasValue) query = query.Where(j => j.Status == status.Value);
            if (isHidden.HasValue) query = query.Where(j => j.IsHidden == isHidden.Value);
            if (aiModerationStatus.HasValue) query = query.Where(j => j.AiModerationStatus == aiModerationStatus.Value);
            var list = query.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult< (IReadOnlyList<Job> Items, int TotalCount) >((list, query.Count()));
        }

        public Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
    }

    private class FakeRecruiterRepository : IRecruiterRepository
    {
        public readonly HashSet<string> ExistingRecruiterIds = new();
        public readonly Dictionary<string, RecruiterQuota> Quotas = new();
        public readonly List<RecruiterQuotaLedger> Ledgers = new();
        public Point? Location { get; set; }
        public string? ContactPhone { get; set; } = "0912345678";
        public string CompanyName { get; set; } = "Campus Test Store";
        public string? CompanyAddress { get; set; } = "144 Xuân Thủy, Cầu Giấy, Hà Nội";
        public string? Description { get; set; } = "Cửa hàng tuyển sinh viên bán thời gian.";

        public Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ExistingRecruiterIds.Contains(id)
                ? new Recruiter
                {
                    Id = id,
                    Location = Location,
                    ContactPhone = ContactPhone,
                    CompanyName = CompanyName,
                    CompanyAddress = CompanyAddress,
                    Description = Description,
                }
                : null);
        }

        public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ExistingRecruiterIds.Contains(id));
        }

        public Task<RecruiterQuota?> GetQuotaByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
        {
            Quotas.TryGetValue(recruiterId, out var quota);
            return Task.FromResult(quota);
        }

        public Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            Quotas[quota.RecruiterId] = quota;
            return Task.CompletedTask;
        }

        public Task UpdateQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            Quotas[quota.RecruiterId] = quota;
            return Task.CompletedTask;
        }

        public Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default)
        {
            Ledgers.Add(ledger);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<RecruiterQuotaLedger>>(Ledgers.Where(l => l.RecruiterId == recruiterId).ToList());
        }

        public Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default) => Task.FromResult<PaymentEvent?>(null);
        public Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private class FakeLocationService : ILocationService
    {
        public (double Latitude, double Longitude)? GeocodedResult { get; set; } = (10.8412, 106.8099);
        public int GeocodeCallCount { get; private set; }

        public Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(string address, CancellationToken cancellationToken = default)
        {
            GeocodeCallCount++;
            return Task.FromResult(GeocodedResult);
        }

        public Task<double> CalculateDistanceKmAsync(double lat1, double lon1, double lat2, double lon2, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(0.0);
        }
    }

    private class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }
        public bool InTransaction { get; private set; }
        public bool TransactionCommitted { get; private set; }
        public bool TransactionRolledBack { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            InTransaction = true;
            return Task.CompletedTask;
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            InTransaction = false;
            TransactionCommitted = true;
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            InTransaction = false;
            TransactionRolledBack = true;
            return Task.CompletedTask;
        }
    }

    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeRecruiterRepository _recruiterRepo = new();
    private readonly FakeLocationService _locationService = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly CreateJobPostingValidator _validator = new();
    private readonly JobAiClientStub _aiClient = new();

    public CreateJobPostingHandlerTests()
    {
        // Setup standard valid environment
        _recruiterRepo.ExistingRecruiterIds.Add("recruiter_test_1");
        _recruiterRepo.Quotas["recruiter_test_1"] = new RecruiterQuota
        {
            RecruiterId = "recruiter_test_1",
            NormalPostsRemaining = 5,
            UrgentPostsRemaining = 2
        };
        _jobRepo.ExistingCategoryIds.Add(1);
    }

    private CreateJobPostingHandler CreateHandler(
        IContentModerationPolicyRepository? policies = null,
        IModerationNotificationService? notifications = null,
        ISystemAudit? audit = null)
    {
        return new CreateJobPostingHandler(
            _currentUser,
            _jobRepo,
            _recruiterRepo,
            _locationService,
            _unitOfWork,
            _validator,
            new AnalyzeJobHandler(_aiClient, new()),
            moderationNotificationService: notifications,
            moderationPolicies: policies,
            audit: audit);
    }

    private static CreateJobPostingCommand CreateValidCommand()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        return new CreateJobPostingCommand
        {
            CategoryId = 1,
            Title = "Nhân viên phục vụ trà sữa",
            Description = "Pha chế và phục vụ trà sữa theo ca linh hoạt",
            Requirements = "Nhanh nhẹn, trung thực",
            Urgent = false,
            Address = "123 Đường D2, Bình Thạnh, TP.HCM",
            Latitude = 10.8015,
            Longitude = 106.7115,
            Salary = 30000,
            ExpiredAtUtc = DateTime.UtcNow.AddHours(6),
            PublishNow = false,
            Shifts = new List<CreateJobShiftInput>
            {
                new()
                {
                    WorkDate = tomorrow,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = 2
                }
            },
            CandidateCriteria = new List<CreateJobCriterionInput>
            {
                new() { CriterionName = "Độ tuổi", CriterionValue = "18 - 25", IsRequired = true }
            }
        };
    }

    [Fact]
    public async Task HandleAsync_StoresRecurringScheduleAndNormalizesShiftNames()
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var first = new CreateRecurringShiftInput("  Nhóm sáng  ", "[1,3,5]", TimeSpan.FromHours(8),
            TimeSpan.FromHours(12), start, start.AddDays(30), 3);
        var second = first with { ShiftName = "", StartTime = TimeSpan.FromHours(14), EndTime = TimeSpan.FromHours(17) };
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            SalaryType = SalaryType.Monthly,
            Salary = 3000000,
            PublishNow = true,
            Shifts = [],
            RecurringShifts = [first, second]
        };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal(JobType.RecurringParttime, job.JobType);
        Assert.Equal(JobStatus.Open, job.Status);
        Assert.NotNull(job.FeaturedScoreUpdatedAtUtc);
        Assert.Empty(job.JobTimeSlots);
        Assert.Collection(job.RecurringShifts,
            shift =>
            {
                Assert.Equal("Nhóm sáng", shift.ShiftName);
                Assert.Equal(("[1,3,5]", first.StartTime, first.EndTime, start, start.AddDays(30), 3),
                    (shift.DaysOfWeek, shift.StartTime, shift.EndTime, shift.StartDate, shift.EndDate, shift.Vacancies));
            },
            shift => Assert.Contains("14:00", shift.ShiftName));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HandleAsync_StoresRemoteProjectWithoutCallingGeocoder(bool hasRecruiterLocation)
    {
        if (hasRecruiterLocation)
            _recruiterRepo.Location = new Point(106.7, 10.8) { SRID = 4326 };

        var deadline = DateTime.UtcNow.AddDays(20);
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline,
            SalaryType = SalaryType.Project,
            Salary = 2500000,
            Vacancies = 4,
            Deadline = deadline,
            PublishNow = true,
            IsRemote = true,
            Address = "",
            Latitude = null,
            Longitude = null,
            Shifts = []
        };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal((JobType.ProjectDeadline, SalaryType.Project, 4, (DateTime?)deadline),
            (job.JobType, job.SalaryType, job.Vacancies, job.Deadline));
        Assert.True(job.IsRemote);
        Assert.Equal("Làm việc trực tuyến (Online)", job.Address);
        Assert.Equal(hasRecruiterLocation ? (106.7, 10.8) : (105.5253, 21.0134), (job.Location.X, job.Location.Y));
        Assert.NotNull(job.FeaturedScoreUpdatedAtUtc);
        Assert.Empty(job.JobTimeSlots);
        Assert.Empty(job.RecurringShifts);
        Assert.Equal(0, _locationService.GeocodeCallCount);
    }

    [Fact]
    public async Task HandleAsync_UsesDefaultVacanciesAndEmptyCollectionsForOptionalDraftFields()
    {
        var command = CreateValidCommand() with
        {
            Requirements = "   ",
            Vacancies = 0,
            CandidateCriteria = null!
        };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal(JobStatus.Draft, job.Status);
        Assert.Null(job.Requirements);
        Assert.Equal(1, job.Vacancies);
        Assert.Empty(job.JobCandidateCriteria);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();
        var command = CreateValidCommand();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIdIsEmpty(string? userId)
    {
        _currentUser.UserId = userId;
        var handler = CreateHandler();
        var command = CreateValidCommand();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowValidationException_WhenInputFailsValidation()
    {
        var handler = CreateHandler();
        var command = CreateValidCommand() with { Title = "" }; // Empty title violates validator

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenRecruiterProfileDoesNotExist()
    {
        _recruiterRepo.ExistingRecruiterIds.Clear();
        var handler = CreateHandler();
        var command = CreateValidCommand();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.RecruiterProfileNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task CreatingJobWithoutRecruiterContact_AllowsDraftAndRejectsPublication()
    {
        _recruiterRepo.ContactPhone = null;
        var command = CreateValidCommand();

        var error = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(command with { PublishNow = true }));
        Assert.Same(ErrorCode.RecruiterContactMethodRequired, error.ErrorCode);
        Assert.Empty(_recruiterRepo.Ledgers);

        var draft = await CreateHandler().HandleAsync(command with { PublishNow = false });
        Assert.True(draft.IsSuccess);
        Assert.False(draft.Value.QuotaConsumed);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenCategoryDoesNotExist()
    {
        _jobRepo.ExistingCategoryIds.Clear();
        var handler = CreateHandler();
        var command = CreateValidCommand();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.CategoryNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldUseProvidedCoordinates_WithoutCallingLocationService()
    {
        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Latitude = 10.1234,
            Longitude = 106.5678
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _locationService.GeocodeCallCount);
        var createdJob = _jobRepo.AddedJobs.First();
        Assert.Equal(10.1234, createdJob.Location.Y);
        Assert.Equal(106.5678, createdJob.Location.X);
    }

    [Fact]
    public async Task HandleAsync_ShouldCallLocationService_WhenCoordinatesAreOmitted()
    {
        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Latitude = null,
            Longitude = null
        };
        _locationService.GeocodedResult = (10.9999, 106.8888);

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _locationService.GeocodeCallCount);
        var createdJob = _jobRepo.AddedJobs.First();
        Assert.Equal(10.9999, createdJob.Location.Y);
        Assert.Equal(106.8888, createdJob.Location.X);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenGeocodingReturnsNull()
    {
        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Latitude = null,
            Longitude = null
        };
        _locationService.GeocodedResult = null;

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.GeocodingFailed.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldSaveAsDraft_WithoutCheckingOrDeductingQuota_WhenPublishNowIsFalse()
    {
        _recruiterRepo.Quotas.Clear(); // No quota available
        var handler = CreateHandler();
        var command = CreateValidCommand() with { PublishNow = false };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        var createdJob = _jobRepo.AddedJobs.First();
        Assert.Equal(JobStatus.Draft, createdJob.Status);
        Assert.Empty(_recruiterRepo.Ledgers);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenPublishNowIsNormal_AndQuotaRecordNotFound()
    {
        _recruiterRepo.Quotas.Clear();
        var handler = CreateHandler();
        var command = CreateValidCommand() with { PublishNow = true, Urgent = false };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InsufficientNormalQuota.Code, ex.ErrorCode.Code);
        Assert.False(_unitOfWork.TransactionCommitted);
        Assert.Equal(0, _aiClient.Calls);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenPublishNowIsNormal_AndNormalQuotaIsZero()
    {
        _recruiterRepo.Quotas["recruiter_test_1"].NormalPostsRemaining = 0;
        var handler = CreateHandler();
        var command = CreateValidCommand() with { PublishNow = true, Urgent = false };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InsufficientNormalQuota.Code, ex.ErrorCode.Code);
        Assert.False(_unitOfWork.TransactionCommitted);
        Assert.Equal(0, _aiClient.Calls);
    }

    [Fact]
    public async Task HandleAsync_ShouldDeductNormalQuotaAndAddLedger_WhenPublishNowIsNormal()
    {
        _recruiterRepo.Quotas["recruiter_test_1"].NormalPostsRemaining = 3;
        var handler = CreateHandler();
        var command = CreateValidCommand() with { PublishNow = true, Urgent = false };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, _recruiterRepo.Quotas["recruiter_test_1"].NormalPostsRemaining);
        Assert.Single(_recruiterRepo.Ledgers);

        var ledger = _recruiterRepo.Ledgers.First();
        Assert.Equal("recruiter_test_1", ledger.RecruiterId);
        Assert.Equal(result.Value.JobId, ledger.JobId);
        Assert.Equal(RecruiterQuotaLedgerQuotaType.Normal, ledger.QuotaType);
        Assert.Equal(-1, ledger.QuantityChange);
        Assert.Equal(RecruiterQuotaLedgerReason.JobPosted, ledger.Reason);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenPublishNowIsUrgent_AndQuotaRecordNotFound()
    {
        _recruiterRepo.Quotas.Clear();
        var handler = CreateHandler();
        var command = CreateValidCommand() with { PublishNow = true, Urgent = true };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InsufficientUrgentQuota.Code, ex.ErrorCode.Code);
        Assert.False(_unitOfWork.TransactionCommitted);
        Assert.Equal(0, _aiClient.Calls);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenPublishNowIsUrgent_AndUrgentQuotaIsZero()
    {
        _recruiterRepo.Quotas["recruiter_test_1"].UrgentPostsRemaining = 0;
        var handler = CreateHandler();
        var command = CreateValidCommand() with { PublishNow = true, Urgent = true };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InsufficientUrgentQuota.Code, ex.ErrorCode.Code);
        Assert.False(_unitOfWork.TransactionCommitted);
        Assert.Equal(0, _aiClient.Calls);
    }

    [Fact]
    public async Task HandleAsync_ShouldDeductUrgentQuotaAndAddLedger_WhenPublishNowIsUrgent()
    {
        _recruiterRepo.Quotas["recruiter_test_1"].UrgentPostsRemaining = 4;
        var handler = CreateHandler();
        var command = CreateValidCommand() with { PublishNow = true, Urgent = true };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, _recruiterRepo.Quotas["recruiter_test_1"].UrgentPostsRemaining);
        Assert.Single(_recruiterRepo.Ledgers);

        var ledger = _recruiterRepo.Ledgers.First();
        Assert.Equal("recruiter_test_1", ledger.RecruiterId);
        Assert.Equal(result.Value.JobId, ledger.JobId);
        Assert.Equal(RecruiterQuotaLedgerQuotaType.Urgent, ledger.QuotaType);
        Assert.Equal(-1, ledger.QuantityChange);
        Assert.Equal(RecruiterQuotaLedgerReason.JobPosted, ledger.Reason);
    }

    [Fact]
    public async Task HandleAsync_ShouldSetDefaultStatusesAndMapEntitiesCorrectly()
    {
        var handler = CreateHandler();
        var command = CreateValidCommand() with { PublishNow = true };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        var job = _jobRepo.AddedJobs.First();
        Assert.Equal(JobStatus.Open, job.Status);
        Assert.False(job.IsHidden);
        Assert.Equal(JobAiModerationStatus.Approved, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.NotRequired, job.ManagerModerationStatus);
        Assert.Equal("recruiter_test_1", job.RecruiterId);
        Assert.Equal(command.CategoryId, job.CategoryId);
        Assert.Equal(command.Title, job.Title);
        Assert.Equal(command.Description, job.Description);
        Assert.Equal(command.Requirements, job.Requirements);
        Assert.Equal(command.Salary, job.Salary);

        // Shifts mapping
        Assert.Single(job.JobTimeSlots);
        var shift = job.JobTimeSlots.First();
        Assert.Equal(command.Shifts[0].WorkDate, shift.WorkDate);
        Assert.Equal(command.Shifts[0].StartTime, shift.StartTime);
        Assert.Equal(command.Shifts[0].EndTime, shift.EndTime);
        Assert.Equal(command.Shifts[0].Vacancies, shift.Vacancies);

        // Criteria mapping
        Assert.Single(job.JobCandidateCriteria);
        var criterion = job.JobCandidateCriteria.First();
        Assert.Equal("Độ tuổi", criterion.CriterionName);
        Assert.Equal("18 - 25", criterion.CriterionValue);
        Assert.True(criterion.IsRequired);
    }

    [Fact]
    public async Task HandleAsync_ShouldCommitTransaction_WhenAllOperationsSucceed()
    {
        var handler = CreateHandler();
        var command = CreateValidCommand();

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.True(_unitOfWork.TransactionCommitted);
        Assert.False(_unitOfWork.TransactionRolledBack);
        Assert.True(_unitOfWork.SaveChangesCallCount >= 1);
    }

    [Fact]
    public async Task HandleAsync_ShouldRollbackTransactionAndRethrow_WhenRepositoryThrowsException()
    {
        _jobRepo.ThrowOnAdd = true;
        var handler = CreateHandler();
        var command = CreateValidCommand();

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(command));

        Assert.True(_unitOfWork.TransactionRolledBack);
        Assert.False(_unitOfWork.TransactionCommitted);
    }

    [Fact]
    public async Task DraftDoesNotCallAiOrConsumeQuota()
    {
        var result = await CreateHandler().HandleAsync(CreateValidCommand());

        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal(0, _aiClient.Calls);
        Assert.Null(job.AiModerationResultJson);
        Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
        Assert.Equal("DRAFT", result.Value.Status);
        Assert.False(result.Value.QuotaConsumed);
        Assert.Equal(5, _recruiterRepo.Quotas["recruiter_test_1"].NormalPostsRemaining);
        Assert.Empty(_recruiterRepo.Ledgers);
    }

    [Fact]
    public async Task PublishAnalyzesAllContentBeforeOpeningTransaction()
    {
        _aiClient.OnModerate = () => Assert.False(_unitOfWork.InTransaction);
        var command = CreateValidCommand() with { PublishNow = true };

        var result = await CreateHandler().HandleAsync(command);

        using var input = JsonDocument.Parse(_aiClient.LastText!);
        Assert.Equal(command.Salary, input.RootElement.GetProperty("salary").GetDecimal());
        Assert.Equal(command.CandidateCriteria[0].CriterionValue,
            input.RootElement.GetProperty("candidateCriteria")[0].GetProperty("criterionValue").GetString());
        var job = Assert.Single(_jobRepo.AddedJobs);
        var analysis = JsonSerializer.Deserialize<AiModerationResult>(job.AiModerationResultJson!);
        Assert.Equal(_aiClient.Response.Summary, analysis!.Summary);
        Assert.Equal("APPROVED", result.Value.AiModerationStatus);
        Assert.Equal("NOT_REQUIRED", result.Value.ManagerModerationStatus);
        Assert.True(result.Value.QuotaConsumed);
        Assert.Equal(4, _recruiterRepo.Quotas["recruiter_test_1"].NormalPostsRemaining);
        Assert.Single(_recruiterRepo.Ledgers);
    }

    [Fact]
    public async Task FindingsRequireManagerReviewAndPreserveEvidence()
    {
        const string evidence = "Đặt cọc trước khi nhận việc.";
        _aiClient.Response = new(AiAnalysisStatus.Success,
            [new("SCAM_DEPOSIT", 97m, evidence)], "Yêu cầu đặt cọc.");
        var command = CreateValidCommand() with { PublishNow = true, Description = evidence };

        var result = await CreateHandler().HandleAsync(command);

        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal(JobAiModerationStatus.Flagged, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.Equal(97m, job.AiConfidenceScore);
        var saved = JsonSerializer.Deserialize<AiModerationResult>(job.AiModerationResultJson!);
        Assert.Equal(evidence, Assert.Single(saved!.Findings).Evidence);
        Assert.Equal("FLAGGED", result.Value.AiModerationStatus);
        Assert.Equal("PENDING", result.Value.ManagerModerationStatus);
    }

    private sealed class ModerationPolicies(params ModerationRule[] rules) : IContentModerationPolicyRepository
    {
        public Task<IReadOnlyList<ModerationRule>> GetActiveAsync(
            ModerationRuleRuleScope scope, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ModerationRule>>(rules);
    }

    [Theory]
    [InlineData(ModerationRuleRuleScope.Job, true, 75, ModerationRuleModerationAction.Hide, true)]
    [InlineData(ModerationRuleRuleScope.All, true, 74, ModerationRuleModerationAction.Hide, true)]
    [InlineData(ModerationRuleRuleScope.Job, false, 75, ModerationRuleModerationAction.Hide, false)]
    [InlineData(ModerationRuleRuleScope.Post, true, 75, ModerationRuleModerationAction.Hide, false)]
    [InlineData(ModerationRuleRuleScope.Job, true, 76, ModerationRuleModerationAction.Hide, false)]
    [InlineData(ModerationRuleRuleScope.Job, true, 75, ModerationRuleModerationAction.Flag, false)]
    [InlineData(ModerationRuleRuleScope.All, true, 75, ModerationRuleModerationAction.Flag, false)]
    [InlineData(ModerationRuleRuleScope.Job, false, 75, ModerationRuleModerationAction.Flag, false)]
    [InlineData(ModerationRuleRuleScope.Job, true, 76, ModerationRuleModerationAction.Flag, false)]
    [InlineData(ModerationRuleRuleScope.Post, true, 75, ModerationRuleModerationAction.Flag, false)]
    [InlineData(ModerationRuleRuleScope.Job, true, 75, ModerationRuleModerationAction.PendingReview, false)]
    public async Task Publish_AppliesMatchingHidePoliciesAndSavesRuleEvidence(
        ModerationRuleRuleScope scope, bool enabled, int threshold,
        ModerationRuleModerationAction action, bool hidden)
    {
        _aiClient.Response = new(AiAnalysisStatus.Success, [new("SPAM", 75m, "Test finding")], "Test analysis");
        var rule = new ModerationRule
        {
            Id = 91, RuleName = "Test policy", RuleScope = scope, IsActive = enabled,
            ConfidenceThreshold = threshold, ModerationAction = action
        };

        await CreateHandler(new ModerationPolicies(rule)).HandleAsync(CreateValidCommand() with { PublishNow = true });

        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal(hidden, job.IsHidden);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        using var stored = JsonDocument.Parse(job.AiModerationResultJson!);
        var matched = stored.RootElement.GetProperty("matchedRules");
        var matches = enabled && (scope is ModerationRuleRuleScope.Job or ModerationRuleRuleScope.All) && threshold <= 75;
        Assert.Equal(matches ? 1 : 0, matched.GetArrayLength());
        Assert.Equal(matches && action == ModerationRuleModerationAction.Flag,
            job.DomainEvents.OfType<CampusJob.Domain.Events.AiModerationWarning>().Any());
        if (matches)
            Assert.Equal(91, matched[0].GetProperty("Id").GetInt64());
    }

    [Fact]
    public async Task BlockedAnalysisRoutesJobToManagerPendingQueueHidden()
    {
        _aiClient.Response = new(AiAnalysisStatus.Blocked, [], "Safety filter blocked.");

        var result = await CreateHandler().HandleAsync(
            CreateValidCommand() with { PublishNow = true });

        Assert.True(result.IsSuccess);
        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal(JobStatus.Open, job.Status);
        Assert.Equal(JobAiModerationStatus.Flagged, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.True(job.IsHidden);
        Assert.True(_unitOfWork.TransactionCommitted);
    }

    [Fact]
    public async Task FailedAnalysisRoutesJobToManagerQueueLogsSystemErrorAndNotifiesAdmins()
    {
        _aiClient.Response = new(AiAnalysisStatus.Failed, [], "Gemini internal failure.");
        var audit = new FakeSystemAudit();
        var notifications = new FakeModerationNotifications();

        var result = await CreateHandler(notifications: notifications, audit: audit).HandleAsync(
            CreateValidCommand() with { PublishNow = true });

        Assert.True(result.IsSuccess);
        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal(JobStatus.Open, job.Status);
        Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.True(job.IsHidden);
        Assert.True(_unitOfWork.TransactionCommitted);
        Assert.Contains(job.Id, notifications.PendingJobIds);
        var adminAlert = Assert.Single(notifications.AdminGeminiFailures);
        Assert.Equal("JOB", adminAlert.ContentType);
        Assert.Equal(job.Id, adminAlert.ContentId);
        Assert.Equal("AI_ANALYSIS_FAILED", adminAlert.ErrorCode);
        var log = Assert.Single(audit.Logs);
        Assert.Equal("AI_MODERATION_FAILED", log.EventType);
        Assert.Equal(SystemLogLevel.Error, log.Level);
        Assert.Contains("AI_ANALYSIS_FAILED", log.Message);
    }

    [Fact]
    public async Task ProviderFailureRoutesJobToManagerQueueLogsSystemErrorAndNotifiesAdmins()
    {
        _aiClient.Failure = new HttpRequestException(
            "HTTP 429 (RESOURCE_EXHAUSTED): Quota exceeded for Gemini API.",
            null,
            System.Net.HttpStatusCode.TooManyRequests);
        var audit = new FakeSystemAudit();
        var notifications = new FakeModerationNotifications();

        var result = await CreateHandler(notifications: notifications, audit: audit).HandleAsync(
            CreateValidCommand() with { PublishNow = true });

        Assert.True(result.IsSuccess);
        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal(JobStatus.Open, job.Status);
        Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.True(job.IsHidden);
        Assert.Equal(4, _recruiterRepo.Quotas["recruiter_test_1"].NormalPostsRemaining);
        Assert.Contains(job.Id, notifications.PendingJobIds);
        var adminAlert = Assert.Single(notifications.AdminGeminiFailures);
        Assert.Equal("JOB", adminAlert.ContentType);
        Assert.Equal(job.Id, adminAlert.ContentId);
        Assert.Equal("HTTP_429", adminAlert.ErrorCode);
        var log = Assert.Single(audit.Logs);
        Assert.Equal("AI_MODERATION_FAILED", log.EventType);
        Assert.Equal(SystemLogLevel.Error, log.Level);
        Assert.Equal(429, log.StatusCode);
        Assert.Contains("HTTP_429", log.Message);
        Assert.Contains("RESOURCE_EXHAUSTED", log.DetailsJson!);
    }

    private sealed class FakeSystemAudit : ISystemAudit
    {
        public List<SystemLog> Logs { get; } = [];
        public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default)
        {
            Logs.Add(log);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeModerationNotifications : IModerationNotificationService
    {
        public List<long> PendingJobIds { get; } = [];
        public List<(string ContentType, long ContentId, string ErrorCode, string ErrorSummary)> AdminGeminiFailures { get; } = [];

        public Task NotifyManagersPendingJobAsync(long jobId, string jobTitle, CancellationToken cancellationToken = default)
        {
            PendingJobIds.Add(jobId);
            return Task.CompletedTask;
        }

        public Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobModeratedAsync(string recruiterId, long jobId, string jobTitle, string decision, string? note, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostModeratedAsync(string authorId, long postId, string contentSnippet, bool isHidden, string? reason, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifyAdminsGeminiFailureAsync(
            string contentType, long contentId, string contentLabel, string operation,
            string errorCode, string errorSummary, string? providerDetail, CancellationToken cancellationToken = default)
        {
            AdminGeminiFailures.Add((contentType, contentId, errorCode, errorSummary));
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowDraftJobLimitReached_WhenCreatingDraftAtMaxTen()
    {
        _jobRepo.DraftCountToReturn = 10;
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(CreateValidCommand() with { PublishNow = false }));

        Assert.Equal(ErrorCode.DraftJobLimitReached, ex.ErrorCode);
        Assert.Empty(_jobRepo.AddedJobs);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowPublishNow_EvenWhenDraftCountIsTen()
    {
        _jobRepo.DraftCountToReturn = 10;
        var result = await CreateHandler().HandleAsync(CreateValidCommand() with { PublishNow = true });

        Assert.True(result.IsSuccess);
        Assert.Single(_jobRepo.AddedJobs);
    }

    [Fact]
    public async Task PublishNowWithPendingCoverImage_HoldsJobHiddenPendingAiImageModeration()
    {
        var command = CreateValidCommand() with
        {
            PublishNow = true,
            HasPendingCoverImage = true
        };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _aiClient.Calls);
        var job = Assert.Single(_jobRepo.AddedJobs);
        Assert.Equal(JobStatus.Open, job.Status);
        Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.True(job.IsHidden);
        Assert.False(CampusJob.Domain.Rules.JobPublicationRules.IsPublic(job, DateTime.UtcNow));
        Assert.Equal("PENDING", result.Value.AiModerationStatus);
        Assert.Equal("PENDING", result.Value.ManagerModerationStatus);
        Assert.True(result.Value.QuotaConsumed);
    }
}
