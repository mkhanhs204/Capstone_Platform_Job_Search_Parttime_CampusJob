using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = CampusJob.Domain.Entities.Application;
using CampusJob.Application.Abstractions.Common;

namespace CampusJob.Infrastructure.Persistence;

public partial class CampusJobDbContext : DbContext
{
    private readonly ISystemAudit? _audit;
    public CampusJobDbContext(DbContextOptions<CampusJobDbContext> options, ISystemAudit? audit = null) : base(options) { _audit = audit; }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<JobSeeker> JobSeekers => Set<JobSeeker>();
    public DbSet<Recruiter> Recruiters => Set<Recruiter>();
    public DbSet<RecruiterVerificationRequest> RecruiterVerificationRequests => Set<RecruiterVerificationRequest>();
    public DbSet<RecruiterVerificationDocument> RecruiterVerificationDocuments => Set<RecruiterVerificationDocument>();
    public DbSet<JobSeekerSkill> JobSeekerSkills => Set<JobSeekerSkill>();
    public DbSet<JobSeekerCv> JobSeekerCvs => Set<JobSeekerCv>();
    public DbSet<JobSeekerWorkExperience> JobSeekerWorkExperiences => Set<JobSeekerWorkExperience>();
    public DbSet<JobSeekerWorkExperienceEvidence> WorkExperienceEvidence => Set<JobSeekerWorkExperienceEvidence>();
    public DbSet<WorkExperienceEvidenceCleanup> WorkExperienceEvidenceCleanups => Set<WorkExperienceEvidenceCleanup>();
    public DbSet<JobSeekerPortfolioMedia> JobSeekerPortfolioMedia => Set<JobSeekerPortfolioMedia>();
    public DbSet<JobSeekerPortfolioIdempotencyRecord> JobSeekerPortfolioIdempotencyRecords => Set<JobSeekerPortfolioIdempotencyRecord>();
    public DbSet<JobSeekerPreference> JobSeekerPreferences => Set<JobSeekerPreference>();
    public DbSet<JobSeekerPreferredCategory> JobSeekerPreferredCategories => Set<JobSeekerPreferredCategory>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<JobSeekerSchedule> JobSeekerSchedules => Set<JobSeekerSchedule>();
    public DbSet<JobSeekerBusySlot> JobSeekerBusySlots => Set<JobSeekerBusySlot>();
    public DbSet<JobSeekerSpecificBusyDate> JobSeekerSpecificBusyDates => Set<JobSeekerSpecificBusyDate>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<JobTimeSlot> JobTimeSlots => Set<JobTimeSlot>();
    public DbSet<JobRecurringShift> JobRecurringShifts => Set<JobRecurringShift>();
    public DbSet<JobCandidateCriterion> JobCandidateCriteria => Set<JobCandidateCriterion>();
    public DbSet<ApplicationEntity> Applications => Set<ApplicationEntity>();
    public DbSet<ApplicationStatusHistory> ApplicationStatusHistories => Set<ApplicationStatusHistory>();
    public DbSet<SavedJob> SavedJobs => Set<SavedJob>();
    public DbSet<ShiftPair> ShiftPairs => Set<ShiftPair>();
    public DbSet<AiScreeningTask> AiScreeningTasks => Set<AiScreeningTask>();
    public DbSet<ApplicationCriteriaResult> ApplicationCriteriaResults => Set<ApplicationCriteriaResult>();
    public DbSet<CandidateScoringSettings> CandidateScoringSettings => Set<CandidateScoringSettings>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Package> Packages => Set<Package>();
    public DbSet<RecruiterPackagePurchase> RecruiterPackagePurchases => Set<RecruiterPackagePurchase>();
    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();
    public DbSet<RecruiterQuota> RecruiterQuotas => Set<RecruiterQuota>();
    public DbSet<RecruiterQuotaLedger> RecruiterQuotaLedgers => Set<RecruiterQuotaLedger>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostComment> PostComments => Set<PostComment>();
    public DbSet<PostLike> PostLikes => Set<PostLike>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<DailyAnalyticsSnapshot> DailyAnalyticsSnapshots => Set<DailyAnalyticsSnapshot>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationOutbox> NotificationOutboxes => Set<NotificationOutbox>();
    public DbSet<UserDeviceToken> UserDeviceTokens => Set<UserDeviceToken>();
    public DbSet<HighMatchAlertDelivery> HighMatchAlertDeliveries => Set<HighMatchAlertDelivery>();
    public DbSet<ModerationRule> ModerationRules => Set<ModerationRule>();
    public DbSet<ModerationAction> ModerationActions => Set<ModerationAction>();
    public DbSet<SystemLog> SystemLogs => Set<SystemLog>();
    public DbSet<BackupRecord> BackupRecords => Set<BackupRecord>();
    public DbSet<RestoreHistory> RestoreHistories => Set<RestoreHistory>();
    public DbSet<AdminProvince> AdminProvinces => Set<AdminProvince>();
    public DbSet<AdminWard> AdminWards => Set<AdminWard>();
    public DbSet<LegacyDistrict> LegacyDistricts => Set<LegacyDistrict>();
    public DbSet<WardLegacyDistrict> WardLegacyDistricts => Set<WardLegacyDistrict>();
    public DbSet<Campus> Campuses => Set<Campus>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        SchemaModelConfiguration.Configure(modelBuilder);
        modelBuilder.ApplyConfiguration(new DailyAnalyticsSnapshotConfiguration());
        modelBuilder.ApplyConfiguration(new JobSeekerWorkExperienceConfiguration());
        modelBuilder.ApplyConfiguration<JobSeekerWorkExperienceEvidence>(new WorkExperienceEvidenceConfiguration());
        modelBuilder.ApplyConfiguration<WorkExperienceEvidenceCleanup>(new WorkExperienceEvidenceConfiguration());
        modelBuilder.ApplyConfiguration<RecruiterVerificationRequest>(new RecruiterVerificationConfiguration());
        modelBuilder.ApplyConfiguration<RecruiterVerificationDocument>(new RecruiterVerificationConfiguration());
        var adminCatalogConfig = new AdministrativeCatalogConfiguration();
        modelBuilder.ApplyConfiguration<AdminProvince>(adminCatalogConfig);
        modelBuilder.ApplyConfiguration<AdminWard>(adminCatalogConfig);
        modelBuilder.ApplyConfiguration<LegacyDistrict>(adminCatalogConfig);
        modelBuilder.ApplyConfiguration<WardLegacyDistrict>(adminCatalogConfig);
        modelBuilder.ApplyConfiguration<Campus>(adminCatalogConfig);
    }
}
