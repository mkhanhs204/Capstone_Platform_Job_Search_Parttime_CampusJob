using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Recruiters.Verification.Commands.ReviewRecruiterVerification;
using CampusJob.Application.Features.Recruiters.Verification.Commands.SubmitRecruiterVerification;
using CampusJob.Application.Features.Recruiters.Verification.Queries.GetMyRecruiterVerification;
using CampusJob.Application.Features.Recruiters.Verification.Queries.GetRecruiterVerificationDocumentAccess;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Tests;

public class RecruiterVerificationHandlerTests
{
    [Fact]
    public async Task SubmitIndividual_WithValidDeclaredCccd_CreatesPendingRequestAndHashesCccd()
    {
        var recruiter = CreateRecruiter("rec-01");
        var recRepo = new FakeRecruiterRepository(recruiter);
        var verifRepo = new FakeVerificationRepository();
        var storage = new FakeDocStorage();
        var notify = new FakeModerationNotificationService();

        var handler = new SubmitRecruiterVerificationHandler(
            recRepo,
            verifRepo,
            new FakeUserRepository(),
            storage,
            new FakeCccdSecurity(),
            new FakeUnitOfWork(),
            new FakeCurrentUser("rec-01", "RECRUITER"),
            new FakeClock(new DateTime(2026, 11, 18, 6, 0, 0, DateTimeKind.Utc)),
            notify);

        var cmd = new SubmitRecruiterVerificationCommand(
            EmployerType: RecruiterEmployerType.Individual,
            AgreePrivacyPolicy: true,
            ContactPersonName: "Nguyễn Thị Lan",
            ContactPersonRole: "Phụ huynh",
            ContactPhone: "0912345678",
            ContactEmail: "lan.parent@gmail.com",
            WorkplaceAddress: "Số 15 Ngõ 100 Trần Duy Hưng, Cầu Giấy, Hà Nội",
            RelationToJob: "Phụ huynh tìm gia sư cho con học lớp 8",
            RecruitmentPurpose: "Tuyển sinh viên sư phạm/Toán dạy kèm 3 buổi tối mỗi tuần tại nhà.",
            SocialProfileUrl: "https://facebook.com/lan.nguyen",
            DeclaredCitizenId: "001200012345");

        var result = await handler.HandleAsync(cmd);

        Assert.True(result.IsSuccess);
        Assert.Equal("INDIVIDUAL", result.Value!.EmployerType);
        Assert.Equal("PENDING_REVIEW", result.Value.Status);
        Assert.False(recruiter.IsVerified);
        Assert.Equal(RecruiterVerificationStatus.PendingReview, recruiter.VerificationStatus);
        Assert.Equal("HASH:001200012345", recruiter.CitizenIdHash);
        Assert.Equal("001*****2345", recruiter.CitizenIdMasked);
        Assert.Equal(1, notify.SubmittedCount);
    }

    [Fact]
    public async Task SubmitHouseholdStore_WithoutTaxCodeUrlOrDocs_ThrowsValidationException()
    {
        var recruiter = CreateRecruiter("rec-02");
        var handler = new SubmitRecruiterVerificationHandler(
            new FakeRecruiterRepository(recruiter),
            new FakeVerificationRepository(),
            new FakeUserRepository(),
            new FakeDocStorage(),
            new FakeCccdSecurity(),
            new FakeUnitOfWork(),
            new FakeCurrentUser("rec-02", "RECRUITER"),
            new FakeClock(DateTime.UtcNow));

        var cmd = new SubmitRecruiterVerificationCommand(
            EmployerType: RecruiterEmployerType.HouseholdStore,
            AgreePrivacyPolicy: true,
            ContactPersonName: "Trần Văn Minh",
            ContactPersonRole: "Chủ quán",
            ContactPhone: "0988776655",
            ContactEmail: "minh.cafe@gmail.com",
            WorkplaceAddress: "45 Xuân Thủy, Cầu Giấy, Hà Nội",
            StoreName: "Cà Phê Góc Phố",
            OwnerOrManagerName: "Trần Văn Minh");

        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(cmd));
        Assert.Contains("StorefrontPublicUrl", ex.Errors.Keys);
    }

    [Fact]
    public async Task SubmitEnterprise_FreeWebmailAndDifferentRepWithoutProofDocs_ThrowsValidationException()
    {
        var recruiter = CreateRecruiter("rec-03");
        var handler = new SubmitRecruiterVerificationHandler(
            new FakeRecruiterRepository(recruiter),
            new FakeVerificationRepository(),
            new FakeUserRepository(),
            new FakeDocStorage(),
            new FakeCccdSecurity(),
            new FakeUnitOfWork(),
            new FakeCurrentUser("rec-03", "RECRUITER"),
            new FakeClock(DateTime.UtcNow));

        var cmd = new SubmitRecruiterVerificationCommand(
            EmployerType: RecruiterEmployerType.Enterprise,
            AgreePrivacyPolicy: true,
            ContactPersonName: "Lê Văn Tùng",
            ContactPersonRole: "Chuyên viên HR",
            ContactPhone: "0909123456",
            ContactEmail: "tung.hr@gmail.com",
            WorkplaceAddress: "Tầng 5, 100 Hoàng Quốc Việt, Hà Nội",
            LegalCompanyName: "Công ty TNHH Công nghệ Campus",
            EnterpriseTaxCode: "0109998888",
            RegisteredHeadquartersAddress: "Số 100 Hoàng Quốc Việt, Cầu Giấy, Hà Nội",
            LegalRepresentativeName: "Phạm Minh Châu");

        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(cmd));
        Assert.Contains("Documents", ex.Errors.Keys);
    }

    [Fact]
    public async Task Submit_WhenPendingRequestAlreadyExists_ThrowsConflict()
    {
        var recruiter = CreateRecruiter("rec-04");
        var verifRepo = new FakeVerificationRepository();
        verifRepo.Seed(new RecruiterVerificationRequest
        {
            Id = 10,
            RecruiterId = "rec-04",
            Recruiter = recruiter,
            EmployerType = RecruiterEmployerType.Enterprise,
            Status = RecruiterVerificationStatus.PendingReview,
            SubmittedAtUtc = DateTime.UtcNow
        });

        var handler = new SubmitRecruiterVerificationHandler(
            new FakeRecruiterRepository(recruiter),
            verifRepo,
            new FakeUserRepository(),
            new FakeDocStorage(),
            new FakeCccdSecurity(),
            new FakeUnitOfWork(),
            new FakeCurrentUser("rec-04", "RECRUITER"),
            new FakeClock(DateTime.UtcNow));

        var cmd = new SubmitRecruiterVerificationCommand(
            EmployerType: RecruiterEmployerType.Enterprise,
            AgreePrivacyPolicy: true,
            ContactPersonName: "Phạm Minh Châu",
            ContactPersonRole: "Giám đốc",
            ContactPhone: "0909123456",
            ContactEmail: "chau@campuscorp.vn",
            WorkplaceAddress: "100 Hoàng Quốc Việt",
            LegalCompanyName: "Công ty TNHH Campus",
            EnterpriseTaxCode: "0109998888",
            RegisteredHeadquartersAddress: "100 Hoàng Quốc Việt",
            LegalRepresentativeName: "Phạm Minh Châu");

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(cmd));
        Assert.Equal(ErrorCode.RecruiterVerificationAlreadyPending, ex.ErrorCode);
    }

    [Fact]
    public async Task ReviewVerification_ApproveThenRevoke_UpdatesBadgeStatusAndOpenJobFeaturedScores()
    {
        var recruiter = CreateRecruiter("rec-05");
        var openJob = new Job
        {
            Id = 501,
            RecruiterId = "rec-05",
            Recruiter = recruiter,
            Title = "Thực tập sinh Kinh doanh",
            Status = JobStatus.Open,
            IsHidden = false,
            ManagerModerationStatus = JobManagerModerationStatus.Approved,
            AiModerationStatus = JobAiModerationStatus.Approved,
            CreatedAtUtc = new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            FeaturedScore = 0.25
        };

        var request = new RecruiterVerificationRequest
        {
            Id = 77,
            RecruiterId = "rec-05",
            Recruiter = recruiter,
            EmployerType = RecruiterEmployerType.Enterprise,
            Status = RecruiterVerificationStatus.PendingReview,
            LegalCompanyName = "Công ty CP Giải pháp Campus",
            EnterpriseTaxCode = "0101234567",
            RegisteredHeadquartersAddress = "Hà Nội",
            LegalRepresentativeName = "Nguyễn An",
            ContactPersonName = "Nguyễn An",
            ContactPersonRole = "Giám đốc",
            ContactPhone = "0901234567",
            ContactEmail = "an@campus.vn",
            WorkplaceAddress = "Hà Nội",
            SubmittedAtUtc = new DateTime(2026, 11, 18, 5, 0, 0, DateTimeKind.Utc),
            Version = Guid.NewGuid()
        };

        var verifRepo = new FakeVerificationRepository(openJobs: [openJob]);
        verifRepo.Seed(request);
        var notify = new FakeModerationNotificationService();

        var reviewHandler = new ReviewRecruiterVerificationHandler(
            verifRepo,
            new FakeRecruiterRepository(recruiter),
            new FakeUnitOfWork(),
            new FakeCurrentUser("mgr-01", "MANAGER"),
            new FakeClock(new DateTime(2026, 11, 18, 7, 0, 0, DateTimeKind.Utc)),
            notify);

        var approved = await reviewHandler.HandleAsync(
            new ReviewRecruiterVerificationCommand(77, "APPROVED", "Đã tra cứu dangkykinhdoanh.gov.vn hợp lệ", null, request.Version),
            isManagerOrAdmin: true);

        Assert.True(approved.IsSuccess);
        Assert.Equal("VERIFIED", approved.Value!.Status);
        Assert.Equal("Doanh nghiệp đã xác minh", approved.Value.BadgeLabel);
        Assert.True(recruiter.IsVerified);
        Assert.Equal(RecruiterVerificationStatus.Verified, recruiter.VerificationStatus);
        Assert.Equal(RecruiterEmployerType.Enterprise, recruiter.VerifiedEmployerType);
        Assert.Equal("0101234567", recruiter.VerifiedTaxCode);
        Assert.True(openJob.FeaturedScore > 0);
        var scoreWhenVerified = openJob.FeaturedScore;

        // Revoke requires reason & resets IsVerified back to false + lowers FeaturedScore (x0.6)
        await Assert.ThrowsAsync<AppException>(() => reviewHandler.HandleAsync(
            new ReviewRecruiterVerificationCommand(77, "REVOKED", null, "  "),
            isManagerOrAdmin: true));

        var revoked = await reviewHandler.HandleAsync(
            new ReviewRecruiterVerificationCommand(77, "REVOKED", null, "Doanh nghiệp đã tạm ngừng kinh doanh trên cổng thuế"),
            isManagerOrAdmin: true);

        Assert.Equal("REVOKED", revoked.Value!.Status);
        Assert.False(recruiter.IsVerified);
        Assert.Null(recruiter.VerifiedEmployerType);
        Assert.Null(recruiter.VerifiedTaxCode);
        Assert.True(openJob.FeaturedScore < scoreWhenVerified);
        Assert.Equal(2, notify.ReviewedCount);
    }

    [Fact]
    public async Task DocumentAccess_AllowsOwnerAndManager_ForbidsOtherRecruiter()
    {
        var recruiter = CreateRecruiter("rec-owner");
        var verifRepo = new FakeVerificationRepository();
        var req = new RecruiterVerificationRequest
        {
            Id = 88,
            RecruiterId = "rec-owner",
            Recruiter = recruiter,
            EmployerType = RecruiterEmployerType.HouseholdStore,
            Status = RecruiterVerificationStatus.PendingReview,
            Documents =
            [
                new RecruiterVerificationDocument
                {
                    Id = 901,
                    VerificationRequestId = 88,
                    DocumentType = RecruiterVerificationDocumentType.StorefrontPhoto,
                    StorageReference = "https://res.cloudinary.com/demo/image/authenticated/test.jpg",
                    OriginalFileName = "shop.jpg",
                    ContentType = "image/jpeg",
                    FileSizeBytes = 1024,
                    UploadedAtUtc = DateTime.UtcNow
                }
            ]
        };
        verifRepo.Seed(req);

        var storage = new FakeDocStorage();
        var ownerAccess = await new GetRecruiterVerificationDocumentAccessHandler(
            verifRepo, storage, new FakeCurrentUser("rec-owner", "RECRUITER"))
            .HandleAsync(new GetRecruiterVerificationDocumentAccessQuery(901), isManagerOrAdmin: false);
        Assert.Contains("signed=rec-owner", ownerAccess.Value!.Url);

        var mgrAccess = await new GetRecruiterVerificationDocumentAccessHandler(
            verifRepo, storage, new FakeCurrentUser("mgr-01", "MANAGER"))
            .HandleAsync(new GetRecruiterVerificationDocumentAccessQuery(901), isManagerOrAdmin: true);
        Assert.Contains("signed=rec-owner", mgrAccess.Value!.Url);

        var ex = await Assert.ThrowsAsync<AppException>(() => new GetRecruiterVerificationDocumentAccessHandler(
            verifRepo, storage, new FakeCurrentUser("rec-other", "RECRUITER"))
            .HandleAsync(new GetRecruiterVerificationDocumentAccessQuery(901), isManagerOrAdmin: false));
        Assert.Equal(ErrorCode.RecruiterVerificationDocumentForbidden, ex.ErrorCode);
    }

    private static Recruiter CreateRecruiter(string id) => new()
    {
        Id = id,
        CompanyName = "Test Recruiter",
        Location = new Point(105.8342, 21.0278) { SRID = 4326 },
        IsVerified = false,
        User = new User { Id = id, Email = $"{id}@test.local", Username = id, FullName = "Test" }
    };

    private sealed class FakeRecruiterRepository(Recruiter recruiter) : IRecruiterRepository
    {
        public Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Recruiter?>(recruiter.Id == id ? recruiter : null);
        public Task<Recruiter?> GetByIdWithUserAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Recruiter?>(recruiter.Id == id ? recruiter : null);
        public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult(recruiter.Id == id);
        public Task<RecruiterQuota?> GetQuotaByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult<RecruiterQuota?>(null);
        public Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PaymentEvent?>(null);
        public Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeVerificationRepository(List<Job>? openJobs = null) : IRecruiterVerificationRepository
    {
        private readonly List<RecruiterVerificationRequest> _requests = [];
        private long _nextId = 1;

        public void Seed(RecruiterVerificationRequest req)
        {
            foreach (var doc in req.Documents)
                doc.VerificationRequest = req;
            _requests.Add(req);
        }

        public Task<bool> HasPendingRequestAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_requests.Any(r => r.RecruiterId == recruiterId && r.Status == RecruiterVerificationStatus.PendingReview));

        public Task<RecruiterVerificationRequest?> GetLatestByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_requests.Where(r => r.RecruiterId == recruiterId).OrderByDescending(r => r.SubmittedAtUtc).FirstOrDefault());

        public Task<IReadOnlyList<RecruiterVerificationRequest>> GetHistoryByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RecruiterVerificationRequest>>(_requests.Where(r => r.RecruiterId == recruiterId).ToList());

        public Task<RecruiterVerificationRequest?> GetByIdWithDetailsAsync(long requestId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_requests.FirstOrDefault(r => r.Id == requestId));

        public Task<RecruiterVerificationDocument?> GetDocumentWithRequestAsync(long documentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_requests.SelectMany(r => r.Documents).FirstOrDefault(d => d.Id == documentId));

        public Task AddRequestAsync(RecruiterVerificationRequest request, CancellationToken cancellationToken = default)
        {
            if (request.Id == 0) request.Id = _nextId++;
            foreach (var doc in request.Documents)
                doc.VerificationRequest = request;
            _requests.Add(request);
            return Task.CompletedTask;
        }

        public Task<PaginatedResult<RecruiterVerificationRequest>> GetModerationQueueAsync(
            RecruiterVerificationStatus? status, RecruiterEmployerType? employerType, string? search, int page, int pageSize, CancellationToken cancellationToken = default)
        {
            var filtered = _requests.Where(r => (!status.HasValue || r.Status == status.Value) && (!employerType.HasValue || r.EmployerType == employerType.Value)).ToList();
            return Task.FromResult(new PaginatedResult<RecruiterVerificationRequest>(filtered, filtered.Count, page, pageSize));
        }

        public Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<Job>> GetOpenJobsByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>((openJobs ?? []).Where(j => j.RecruiterId == recruiterId).ToList());
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) => Task.FromResult<Role?>(null);
        public Task AddUserAsync(User user, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeDocStorage : IRecruiterVerificationDocumentStorage
    {
        public Task<string> UploadAsync(Stream content, string format, string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult($"https://res.cloudinary.com/demo/image/authenticated/{recruiterId}/{Guid.NewGuid():N}.{format}");

        public Task DeleteUncommittedAsync(string reference, string recruiterId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string reference, string recruiterId, bool download, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ProtectedDocumentAccess($"{reference}?signed={recruiterId}", DateTime.UtcNow.AddMinutes(10)));
    }

    private sealed class FakeCccdSecurity : ICccdSecurityService
    {
        public string ComputeHash(string rawCccd) => $"HASH:{rawCccd}";
        public string Mask(string rawCccd) => $"{rawCccd[..3]}*****{rawCccd[^4..]}";
        public string Encrypt(string rawCccd) => $"ENC:{rawCccd}";
        public string Decrypt(string encryptedBase64) => encryptedBase64.Replace("ENC:", "");
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeCurrentUser(string userId, string role) : ICurrentUser
    {
        public string? UserId => userId;
        public string? Email => $"{userId}@test.local";
        public string? Role => role;
        public bool IsAuthenticated => true;
    }

    private sealed class FakeClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow => utcNow;
    }

    private sealed class FakeModerationNotificationService : IModerationNotificationService
    {
        public int SubmittedCount { get; private set; }
        public int ReviewedCount { get; private set; }

        public Task NotifyManagersPendingJobAsync(long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobModeratedAsync(string recruiterId, long jobId, string jobTitle, string decision, string? note, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostModeratedAsync(string authorId, long postId, string contentSnippet, bool isHidden, string? reason, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifyManagersRecruiterVerificationSubmittedAsync(long requestId, string recruiterId, string displayName, RecruiterEmployerType employerType, CancellationToken cancellationToken = default)
        {
            SubmittedCount++;
            return Task.CompletedTask;
        }

        public Task NotifyRecruiterVerificationReviewedAsync(string recruiterId, long requestId, RecruiterVerificationStatus status, RecruiterEmployerType employerType, string? reason, string? managerId = null, CancellationToken cancellationToken = default)
        {
            ReviewedCount++;
            return Task.CompletedTask;
        }
    }
}
