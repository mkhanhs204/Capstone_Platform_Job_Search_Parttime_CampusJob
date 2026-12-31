using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Infrastructure.Persistence.Configurations;

/// <summary>Relational mapping of the business tables in the supplied MySQL schema.</summary>
public static class SchemaModelConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Role>(builder =>
        {
            builder.ToTable("roles");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.HasIndex(e => e.Name).IsUnique();
        });

        modelBuilder.Entity<User>(builder =>
        {
            builder.ToTable("users");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50).ValueGeneratedNever();
            builder.Property(e => e.Username).HasColumnName("username").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.Email).HasColumnName("email").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
            builder.Property(e => e.GoogleSubject).HasColumnName("google_subject").HasColumnType("varchar(255)").HasMaxLength(255);
            builder.Property(e => e.PasswordHash).HasColumnName("password_hash").HasColumnType("varchar(255)").HasMaxLength(255).IsRequired(false);
            builder.Property(e => e.FullName).HasColumnName("full_name").HasColumnType("varchar(100)").HasMaxLength(100);
            builder.Property(e => e.DateOfBirth).HasColumnName("date_of_birth").HasColumnType("date");
            builder.Property(e => e.PhoneNumber).HasColumnName("phone_number").HasColumnType("varchar(20)").HasMaxLength(20);
            builder.Property(e => e.Gender).HasColumnName("gender").HasColumnType("enum('MALE','FEMALE','OTHER')").HasConversion(new DatabaseEnumConverter<Gender>());
            builder.Property(e => e.AvatarUrl).HasColumnName("avatar_url").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.AccountStatus).HasColumnName("account_status").HasColumnType("enum('PENDING_VERIFICATION','ACTIVE','SUSPENDED','BLOCKED','DEACTIVATED')").IsRequired().HasConversion(new DatabaseEnumConverter<AccountStatus>()).HasDefaultValue(AccountStatus.PendingVerification);
            builder.Property(e => e.WarningCount).HasColumnName("warning_count").HasColumnType("int").IsRequired().HasDefaultValue(0).IsConcurrencyToken();
            builder.Property(e => e.NextWarningDecayAtUtc).HasColumnName("next_warning_decay_at").HasColumnType("datetime(6)").IsConcurrencyToken();
            builder.HasIndex(e => e.NextWarningDecayAtUtc).HasDatabaseName("idx_users_warning_decay");
            builder.Property(e => e.EmailVerifiedAtUtc).HasColumnName("email_verified_at").HasColumnType("datetime");
            builder.Property(e => e.RoleId).HasColumnName("role_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("timestamp").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.Property(e => e.UpdatedAtUtc).HasColumnName("updated_at").HasColumnType("timestamp").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();
            builder.HasIndex(e => e.Username).IsUnique();
            builder.HasIndex(e => e.Email).IsUnique();
            builder.HasIndex(e => e.GoogleSubject).IsUnique();
            builder.HasOne(e => e.Role).WithMany(e => e.Users)
                .HasForeignKey(e => e.RoleId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_users_role");
        });

        modelBuilder.Entity<Category>(builder =>
        {
            builder.ToTable("categories");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
            builder.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
            builder.HasIndex(e => e.Name).IsUnique();
        });

        modelBuilder.Entity<Skill>(builder =>
        {
            builder.ToTable("skills");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
            builder.Property(e => e.Description).HasColumnName("description").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.HasIndex(e => e.Name).IsUnique();
        });

        modelBuilder.Entity<JobSeeker>(builder =>
        {
            builder.ToTable("jobseeker");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50).ValueGeneratedNever();
            builder.Property(e => e.Address).HasColumnName("address").HasColumnType("varchar(255)").HasMaxLength(255);
            builder.Property(e => e.Location).HasColumnName("location").HasColumnType("point").IsRequired().HasSpatialReferenceSystem(4326);
            builder.HasIndex(e => e.Location).IsSpatial();
            builder.Property(e => e.SelfIntroduction).HasColumnName("self_introduction").HasColumnType("text");
            builder.Property(e => e.ProfileVisibility).HasColumnName("profile_visibility").HasColumnType("enum('PUBLIC','HIDDEN')").IsRequired().HasConversion(new DatabaseEnumConverter<ProfileVisibility>()).HasDefaultValue(ProfileVisibility.Hidden);
            builder.Property(e => e.PublishedAtUtc).HasColumnName("published_at").HasColumnType("datetime");
            builder.HasIndex(e => e.Location).HasDatabaseName("idx_jobseeker_location");
            builder.HasOne(e => e.User).WithOne(e => e.JobSeeker)
                .HasForeignKey<JobSeeker>(e => e.Id).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_jobseeker_user");
        });

        modelBuilder.Entity<Recruiter>(builder =>
        {
            builder.ToTable("recruiter");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50).ValueGeneratedNever();
            builder.Property(e => e.CompanyName).HasColumnName("company_name").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
            builder.Property(e => e.CompanyAddress).HasColumnName("company_address").HasColumnType("varchar(255)").HasMaxLength(255);
            builder.Property(e => e.Location).HasColumnName("location").HasColumnType("point").IsRequired().HasSpatialReferenceSystem(4326);
            builder.HasIndex(e => e.Location).IsSpatial();
            builder.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
            builder.Property(e => e.LogoUrl).HasColumnName("logo_url").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.WebsiteUrl).HasColumnName("website_url").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.ContactPhone).HasColumnName("contact_phone").HasColumnType("varchar(30)").HasMaxLength(30);
            builder.Property(e => e.ContactEmail).HasColumnName("contact_email").HasColumnType("varchar(150)").HasMaxLength(150);
            builder.Property(e => e.IsVerified).HasColumnName("is_verified").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.EmployerType)
                .HasColumnName("employer_type")
                .HasColumnType("enum('INDIVIDUAL','HOUSEHOLD_STORE','ENTERPRISE')")
                .HasConversion(new DatabaseEnumConverter<RecruiterEmployerType>());
            builder.Property(e => e.VerificationStatus)
                .HasColumnName("verification_status")
                .HasColumnType("enum('UNVERIFIED','PENDING_REVIEW','VERIFIED','CHANGES_REQUESTED','REJECTED','REVOKED')")
                .IsRequired()
                .HasDefaultValue(RecruiterVerificationStatus.Unverified)
                .HasConversion(new DatabaseEnumConverter<RecruiterVerificationStatus>());
            builder.Property(e => e.VerifiedEmployerType)
                .HasColumnName("verified_employer_type")
                .HasColumnType("enum('INDIVIDUAL','HOUSEHOLD_STORE','ENTERPRISE')")
                .HasConversion(new DatabaseEnumConverter<RecruiterEmployerType>());
            builder.Property(e => e.VerifiedTaxCode).HasColumnName("verified_tax_code").HasColumnType("varchar(20)").HasMaxLength(20);
            builder.Property(e => e.CitizenIdHash).HasColumnName("citizen_id_hash").HasColumnType("varchar(64)").HasMaxLength(64);
            builder.Property(e => e.CitizenIdMasked).HasColumnName("citizen_id_masked").HasColumnType("varchar(20)").HasMaxLength(20);
            builder.Property(e => e.CitizenIdEncrypted).HasColumnName("citizen_id_encrypted").HasColumnType("varchar(255)").HasMaxLength(255);
            builder.Property(e => e.VerifiedFullName).HasColumnName("verified_full_name").HasColumnType("varchar(100)").HasMaxLength(100);
            builder.Property(e => e.CccdExpiryDate).HasColumnName("cccd_expiry_date").HasColumnType("date");
            builder.Property(e => e.VerifiedAtUtc).HasColumnName("verified_at").HasColumnType("datetime")
                .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : null);
            builder.Property(e => e.PrivacyConsentAtUtc).HasColumnName("privacy_consent_at").HasColumnType("datetime")
                .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : null);
            builder.HasIndex(e => e.CitizenIdHash).IsUnique().HasDatabaseName("uq_recruiter_citizen_id_hash");
            builder.HasIndex(e => e.Location).HasDatabaseName("idx_recruiter_location");
            builder.HasOne(e => e.User).WithOne(e => e.Recruiter)
                .HasForeignKey<Recruiter>(e => e.Id).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_recruiter_user");
        });

        modelBuilder.Entity<JobSeekerSkill>(builder =>
        {
            builder.ToTable("jobseeker_skills");
            builder.HasKey(e => new { e.JobSeekerId, e.SkillId });
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50).ValueGeneratedNever();
            builder.Property(e => e.SkillId).HasColumnName("skill_id").HasColumnType("bigint").IsRequired().ValueGeneratedNever();
            builder.Property(e => e.ProficiencyLevel).HasColumnName("proficiency_level").HasColumnType("enum('BEGINNER','INTERMEDIATE','ADVANCED')").HasConversion(new DatabaseEnumConverter<ProficiencyLevel>());
            builder.HasOne(e => e.JobSeeker).WithMany(e => e.JobSeekerSkills)
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_js_skill_js");
            builder.HasOne(e => e.Skill).WithMany(e => e.JobSeekerSkills)
                .HasForeignKey(e => e.SkillId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_js_skill_skill");
        });

        modelBuilder.Entity<JobSeekerCv>(builder =>
        {
            builder.ToTable("jobseeker_cv");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.FileUrl).HasColumnName("file_url").HasColumnType("varchar(500)").IsRequired().HasMaxLength(500);
            builder.Property(e => e.OriginalFileName).HasColumnName("original_file_name").HasColumnType("varchar(255)").HasMaxLength(255);
            builder.Property(e => e.UploadedAtUtc).HasColumnName("uploaded_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
            builder.HasIndex(e => e.JobSeekerId).IsUnique();
            builder.HasOne(e => e.JobSeeker).WithOne(e => e.JobSeekerCv)
                .HasForeignKey<JobSeekerCv>(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_cv_jobseeker");
        });

        modelBuilder.Entity<JobSeekerPortfolioMedia>(builder =>
        {
            builder.ToTable("jobseeker_portfolio_media");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.MediaType).HasColumnName("media_type").HasColumnType("enum('IMAGE','VIDEO','LINK')").IsRequired().HasConversion(new DatabaseEnumConverter<PortfolioMediaType>());
            builder.Property(e => e.MediaUrl).HasColumnName("media_url").HasColumnType("varchar(500)").IsRequired().HasMaxLength(500);
            builder.Property(e => e.Caption).HasColumnName("caption").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.DisplayOrder).HasColumnName("display_order").HasColumnType("int").IsRequired().HasDefaultValue(0);
            builder.HasOne(e => e.JobSeeker).WithMany(e => e.JobSeekerPortfolioMedia)
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_portfolio_media_js");
        });

        modelBuilder.Entity<JobSeekerPortfolioIdempotencyRecord>(builder =>
        {
            builder.ToTable("jobseeker_portfolio_idempotency");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.OperationType).HasColumnName("operation_type").HasColumnType("enum('LINK','FILE')").IsRequired()
                .HasConversion(new DatabaseEnumConverter<PortfolioCreationOperationType>());
            builder.Property(e => e.IdempotencyKey).HasColumnName("idempotency_key").HasColumnType("varchar(128)").IsRequired().HasMaxLength(128);
            builder.Property(e => e.RequestFingerprint).HasColumnName("request_fingerprint").HasColumnType("char(64)").IsRequired().HasMaxLength(64);
            builder.Property(e => e.MediaId).HasColumnName("media_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.ResponseMediaType).HasColumnName("response_media_type").HasColumnType("enum('IMAGE','VIDEO','LINK')").IsRequired()
                .HasConversion(new DatabaseEnumConverter<PortfolioMediaType>());
            builder.Property(e => e.ResponseMediaUrl).HasColumnName("response_media_url").HasColumnType("varchar(500)").IsRequired().HasMaxLength(500);
            builder.Property(e => e.ResponseCaption).HasColumnName("response_caption").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.ResponseDisplayOrder).HasColumnName("response_display_order").HasColumnType("int").IsRequired();
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime(6)").IsRequired()
                .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
            builder.HasIndex(e => new { e.JobSeekerId, e.OperationType, e.IdempotencyKey })
                .IsUnique()
                .HasDatabaseName("uq_portfolio_idempotency_owner_op_key");
            builder.HasOne(e => e.JobSeeker).WithMany()
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_portfolio_idempotency_js");
        });

        modelBuilder.Entity<JobSeekerPreference>(builder =>
        {
            builder.ToTable("jobseeker_preferences");
            builder.HasKey(e => e.JobSeekerId);
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50).ValueGeneratedNever();
            builder.Property(e => e.ExpectedSalaryMin).HasColumnName("expected_salary_min").HasColumnType("decimal(12,2)");
            builder.Property(e => e.MaxDistanceKm).HasColumnName("max_distance_km").HasColumnType("decimal(6,2)").IsRequired().HasDefaultValue(10.00m);
            builder.Property(e => e.WeightDistance).HasColumnName("weight_distance").HasColumnType("decimal(4,2)").IsRequired().HasDefaultValue(1.00m);
            builder.Property(e => e.WeightSalary).HasColumnName("weight_salary").HasColumnType("decimal(4,2)").IsRequired().HasDefaultValue(1.00m);
            builder.Property(e => e.WeightCategory).HasColumnName("weight_category").HasColumnType("decimal(4,2)").IsRequired().HasDefaultValue(1.00m);
            builder.Property(e => e.WeightSchedule).HasColumnName("weight_schedule").HasColumnType("decimal(4,2)").IsRequired().HasDefaultValue(1.00m);
            builder.Property(e => e.HighMatchAlertEnabled).HasColumnName("high_match_alert_enabled").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.HighMatchAlertThreshold).HasColumnName("high_match_alert_threshold").HasColumnType("int").IsRequired().HasDefaultValue(80);
            builder.HasOne(e => e.JobSeeker).WithOne(e => e.JobSeekerPreference)
                .HasForeignKey<JobSeekerPreference>(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_pref_jobseeker");
        });

        modelBuilder.Entity<JobSeekerPreferredCategory>(builder =>
        {
            builder.ToTable("jobseeker_preferred_categories");
            builder.HasKey(e => new { e.JobSeekerId, e.CategoryId });
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50).ValueGeneratedNever();
            builder.Property(e => e.CategoryId).HasColumnName("category_id").HasColumnType("int").IsRequired().ValueGeneratedNever();
            builder.HasOne(e => e.JobSeeker).WithMany(e => e.JobSeekerPreferredCategories)
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_pref_cat_js");
            builder.HasOne(e => e.Category).WithMany(e => e.JobSeekerPreferredCategories)
                .HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_pref_cat_cat");
        });

        modelBuilder.Entity<TimeSlot>(builder =>
        {
            builder.ToTable("time_slots");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.StartTime).HasColumnName("start_time").HasColumnType("time").IsRequired();
            builder.Property(e => e.EndTime).HasColumnName("end_time").HasColumnType("time").IsRequired();
            builder.HasIndex(e => new { e.StartTime, e.EndTime }).IsUnique().HasDatabaseName("uq_time_slot");
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("chk_time_slots_0", "start_time < end_time");
            });
        });

        modelBuilder.Entity<JobSeekerSchedule>(builder =>
        {
            builder.ToTable("jobseeker_schedules");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.DayOfWeek).HasColumnName("day_of_week").HasColumnType("enum('MONDAY','TUESDAY','WEDNESDAY','THURSDAY','FRIDAY','SATURDAY','SUNDAY')").IsRequired().HasConversion(new DatabaseEnumConverter<ScheduleDay>());
            builder.HasIndex(e => new { e.JobSeekerId, e.DayOfWeek }).IsUnique().HasDatabaseName("uq_js_schedule_day");
            builder.HasOne(e => e.JobSeeker).WithMany(e => e.JobSeekerSchedules)
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_sched_js");
        });

        modelBuilder.Entity<JobSeekerBusySlot>(builder =>
        {
            builder.ToTable("jobseeker_busy_slots");
            builder.HasKey(e => new { e.ScheduleId, e.TimeSlotId });
            builder.Property(e => e.ScheduleId).HasColumnName("schedule_id").HasColumnType("bigint").IsRequired().ValueGeneratedNever();
            builder.Property(e => e.TimeSlotId).HasColumnName("time_slot_id").HasColumnType("bigint").IsRequired().ValueGeneratedNever();
            builder.HasOne(e => e.Schedule).WithMany(e => e.JobSeekerBusySlots)
                .HasForeignKey(e => e.ScheduleId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_busy_sched");
            builder.HasOne(e => e.TimeSlot).WithMany(e => e.JobSeekerBusySlots)
                .HasForeignKey(e => e.TimeSlotId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_busy_slot");
        });

        modelBuilder.Entity<JobSeekerSpecificBusyDate>(builder =>
        {
            builder.ToTable("jobseeker_specific_busy_dates");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.BusyDate).HasColumnName("busy_date").HasColumnType("date").IsRequired();
            builder.Property(e => e.TimeSlotId).HasColumnName("time_slot_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.Note).HasColumnName("note").HasColumnType("varchar(255)").HasMaxLength(255);
            builder.HasOne(e => e.JobSeeker).WithMany(e => e.JobSeekerSpecificBusyDates)
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_spec_busy_js");
            builder.HasOne(e => e.TimeSlot).WithMany(e => e.JobSeekerSpecificBusyDates)
                .HasForeignKey(e => e.TimeSlotId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_spec_busy_ts");
        });

        modelBuilder.Entity<Job>(builder =>
        {
            builder.ToTable("jobs");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.RecruiterId).HasColumnName("recruiter_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.CategoryId).HasColumnName("category_id").HasColumnType("int").IsRequired();
            builder.Property(e => e.Title).HasColumnName("title").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
            builder.Property(e => e.Description).HasColumnName("description").HasColumnType("text").IsRequired();
            builder.Property(e => e.Requirements).HasColumnName("requirements").HasColumnType("text");
            builder.Property(e => e.CoverImageUrl).HasColumnName("cover_image_url").HasColumnType("varchar(2048)").HasMaxLength(2048);
            builder.Property(e => e.Urgent).HasColumnName("urgent").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.Address).HasColumnName("address").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
            builder.Property(e => e.Location).HasColumnName("location").HasColumnType("point").IsRequired().HasSpatialReferenceSystem(4326);
            builder.HasIndex(e => e.Location).IsSpatial();
            builder.Property(e => e.ProvinceCode).HasColumnName("province_code").HasColumnType("varchar(4)").HasMaxLength(4);
            builder.Property(e => e.WardCode).HasColumnName("ward_code").HasColumnType("varchar(8)").HasMaxLength(8);
            builder.Property(e => e.LegacyDistrictCode).HasColumnName("legacy_district_code").HasColumnType("varchar(8)").HasMaxLength(8);
            builder.Property(e => e.AreaResolvedBy).HasColumnName("area_resolved_by").HasColumnType("enum('UNRESOLVED','POLYGON','REVERSE_GEOCODE','TEXT_MATCH','MANUAL')").IsRequired().HasConversion(new DatabaseEnumConverter<JobAreaResolutionSource>()).HasDefaultValue(JobAreaResolutionSource.Unresolved);
            builder.Property(e => e.LocationSource).HasColumnName("location_source").HasColumnType("enum('LEGACY_UNVERIFIED','RECRUITER_CONFIRMED_PIN','GEOCODED_ADDRESS','FALLBACK_COORDINATE')").IsRequired().HasConversion(new DatabaseEnumConverter<JobLocationSource>()).HasDefaultValue(JobLocationSource.LegacyUnverified);
            builder.Property(e => e.LocationConfirmedAtUtc).HasColumnName("location_confirmed_at_utc").HasColumnType("datetime");
            builder.Property(e => e.JobType).HasColumnName("job_type").HasColumnType("varchar(30)").IsRequired().HasConversion(new DatabaseEnumConverter<JobType>()).HasDefaultValue(JobType.SpecificShift);
            builder.Property(e => e.Vacancies).HasColumnName("vacancies").HasColumnType("int").IsRequired().HasDefaultValue(1);
            builder.Property(e => e.Deadline).HasColumnName("deadline").HasColumnType("datetime");
            builder.Property(e => e.IsRemote).HasColumnName("is_remote").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.Salary).HasColumnName("salary").HasColumnType("decimal(12,2)").IsRequired();
            builder.Property(e => e.SalaryType).HasColumnName("salary_type").HasColumnType("varchar(20)").IsRequired().HasConversion(new DatabaseEnumConverter<SalaryType>()).HasDefaultValue(SalaryType.Hourly);
            builder.Property(e => e.Status).HasColumnName("job_status").HasColumnType("enum('DRAFT','OPEN','CLOSED','EXPIRED')").IsRequired().HasConversion(new DatabaseEnumConverter<JobStatus>()).HasDefaultValue(JobStatus.Draft);
            builder.Property(e => e.IsHidden).HasColumnName("is_hidden").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.AiModerationStatus).HasColumnName("ai_moderation_status").HasColumnType("enum('PENDING','APPROVED','FLAGGED','REJECTED')").IsRequired().HasConversion(new DatabaseEnumConverter<JobAiModerationStatus>()).HasDefaultValue(JobAiModerationStatus.Pending);
            builder.Property(e => e.AiConfidenceScore).HasColumnName("ai_confidence_score").HasColumnType("decimal(5,2)");
            builder.Property(e => e.AiModerationResultJson).HasColumnName("ai_moderation_result_json").HasColumnType("json");
            builder.Property(e => e.ManagerModerationStatus).HasColumnName("manager_moderation_status").HasColumnType("enum('NOT_REQUIRED','PENDING','APPROVED','REJECTED','CHANGES_REQUESTED')").IsRequired().HasConversion(new DatabaseEnumConverter<JobManagerModerationStatus>()).HasDefaultValue(JobManagerModerationStatus.NotRequired);
            builder.Property(e => e.Version).HasColumnName("version").HasColumnType("char(36)").IsConcurrencyToken();
            builder.Property(e => e.ViewCount).HasColumnName("view_count").HasColumnType("int").IsRequired().HasDefaultValue(0);
            builder.Property(e => e.FeaturedScore).HasColumnName("featured_score").HasColumnType("double").IsRequired().HasDefaultValue(0d);
            builder.Property(e => e.FeaturedScoreUpdatedAtUtc).HasColumnName("featured_score_updated_at").HasColumnType("datetime");
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("timestamp").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.Property(e => e.ExpiredAtUtc).HasColumnName("expired_at").HasColumnType("datetime");
            builder.HasIndex(e => e.Location).HasDatabaseName("idx_jobs_location");
            builder.HasIndex(e => e.ProvinceCode).HasDatabaseName("idx_jobs_province_code");
            builder.HasIndex(e => e.WardCode).HasDatabaseName("idx_jobs_ward_code");
            builder.HasIndex(e => e.LegacyDistrictCode).HasDatabaseName("idx_jobs_legacy_district_code");
            builder.HasIndex(e => e.LocationSource).HasDatabaseName("idx_jobs_location_source");
            builder.HasIndex(e => e.CreatedAtUtc).HasDatabaseName("idx_jobs_created_at");
            builder.HasIndex(e => e.FeaturedScore).HasDatabaseName("idx_jobs_featured_score");
            builder.HasIndex(e => new { e.Status, e.ExpiredAtUtc }).HasDatabaseName("idx_jobs_status_expired");
            builder.HasOne(e => e.Recruiter).WithMany(e => e.Jobs)
                .HasForeignKey(e => e.RecruiterId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_jobs_recruiter");
            builder.HasOne(e => e.Category).WithMany(e => e.Jobs)
                .HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_jobs_category");
        });

        modelBuilder.Entity<JobTimeSlot>(builder =>
        {
            builder.ToTable("job_time_slots");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobId).HasColumnName("job_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.WorkDate).HasColumnName("work_date").HasColumnType("date").IsRequired();
            builder.Property(e => e.StartTime).HasColumnName("start_time").HasColumnType("time").IsRequired();
            builder.Property(e => e.EndTime).HasColumnName("end_time").HasColumnType("time").IsRequired();
            builder.Property(e => e.Vacancies).HasColumnName("vacancies").HasColumnType("int").IsRequired();
            builder.HasAlternateKey(e => new { e.Id, e.JobId }).HasName("uq_shift_id_job");
            builder.HasIndex(e => new { e.JobId, e.WorkDate, e.StartTime }).HasDatabaseName("idx_shift_job_date");
            builder.HasOne(e => e.Job).WithMany(e => e.JobTimeSlots)
                .HasForeignKey(e => e.JobId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_jts_job");
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("chk_shift_time", "start_time <> end_time");
                table.HasCheckConstraint("chk_shift_vacancies", "vacancies > 0");
            });
        });

        modelBuilder.Entity<JobRecurringShift>(builder =>
        {
            builder.ToTable("job_recurring_shifts");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobId).HasColumnName("job_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.ShiftName).HasColumnName("shift_name").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
            builder.Property(e => e.DaysOfWeek).HasColumnName("days_of_week").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.StartTime).HasColumnName("start_time").HasColumnType("time").IsRequired();
            builder.Property(e => e.EndTime).HasColumnName("end_time").HasColumnType("time").IsRequired();
            builder.Property(e => e.StartDate).HasColumnName("start_date").HasColumnType("date").IsRequired();
            builder.Property(e => e.EndDate).HasColumnName("end_date").HasColumnType("date").IsRequired();
            builder.Property(e => e.Vacancies).HasColumnName("vacancies").HasColumnType("int").IsRequired().HasDefaultValue(1);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => e.JobId).HasDatabaseName("idx_recurring_shifts_job_id");
            builder.HasOne(e => e.Job).WithMany(e => e.RecurringShifts)
                .HasForeignKey(e => e.JobId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_recurring_shifts_job");
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("chk_recurring_shift_time", "start_time <> end_time");
                table.HasCheckConstraint("chk_recurring_shift_dates", "start_date <= end_date");
                table.HasCheckConstraint("chk_recurring_shift_vacancies", "vacancies > 0");
            });
        });

        modelBuilder.Entity<JobCandidateCriterion>(builder =>
        {
            builder.ToTable("job_candidate_criteria");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobId).HasColumnName("job_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.CriterionName).HasColumnName("criterion_name").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
            builder.Property(e => e.CriterionValue).HasColumnName("criterion_value").HasColumnType("varchar(500)").IsRequired().HasMaxLength(500);
            builder.Property(e => e.IsRequired).HasColumnName("is_required").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.HasOne(e => e.Job).WithMany(e => e.JobCandidateCriteria)
                .HasForeignKey(e => e.JobId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_job_criteria_job");
        });

        modelBuilder.Entity<ApplicationEntity>(builder =>
        {
            builder.ToTable("applications");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.JobId).HasColumnName("job_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.JobTimeSlotId).HasColumnName("job_time_slot_id").HasColumnType("bigint");
            builder.Property(e => e.JobRecurringShiftId).HasColumnName("job_recurring_shift_id").HasColumnType("bigint");
            builder.Property(e => e.Status).HasColumnName("status").HasColumnType("enum('PENDING','OFFERED','CONFIRMED','DECLINED','OFFER_EXPIRED','CANCELLED_CONFLICT','REJECTED','WITHDRAWN','COMPLETED','NO_SHOW')").IsRequired().HasConversion(new DatabaseEnumConverter<ApplicationStatus>()).HasDefaultValue(ApplicationStatus.Pending).IsConcurrencyToken();
            builder.Property(e => e.CoverLetter).HasColumnName("cover_letter").HasColumnType("text");
            builder.Property(e => e.CvSnapshotUrl).HasColumnName("cv_snapshot_url").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.AiConsentAtUtc).HasColumnName("ai_consent_at").HasColumnType("datetime");
            builder.Property(e => e.AiConsentVersion).HasColumnName("ai_consent_version").HasColumnType("varchar(20)").HasMaxLength(20);
            builder.Property(e => e.AppliedAtUtc).HasColumnName("applied_at").HasColumnType("timestamp").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.Property(e => e.OfferedAtUtc).HasColumnName("offered_at").HasColumnType("datetime");
            builder.Property(e => e.OfferExpiresAtUtc).HasColumnName("offer_expires_at").HasColumnType("datetime");
            builder.Property(e => e.RespondedAtUtc).HasColumnName("responded_at").HasColumnType("datetime");
            builder.Property(e => e.ConfirmedAtUtc).HasColumnName("confirmed_at").HasColumnType("datetime");
            builder.Property(e => e.CompletedAtUtc).HasColumnName("completed_at").HasColumnType("datetime");
            builder.Property(e => e.StatusReason).HasColumnName("status_reason").HasColumnType("varchar(100)").HasMaxLength(100);
            var updatedAt = builder.Property(e => e.UpdatedAtUtc).HasColumnName("updated_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();
            // Preserve the handler's event time on updates; retain the existing DB-generated fallback/schema.
            updatedAt.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Save);
            builder.HasIndex(e => new { e.JobSeekerId, e.JobTimeSlotId }).IsUnique().HasDatabaseName("uq_app_jobseeker_shift");
            builder.HasIndex(e => new { e.JobTimeSlotId, e.Status, e.OfferExpiresAtUtc }).HasDatabaseName("idx_app_shift_status_expires");
            builder.HasIndex(e => new { e.JobId, e.Status }).HasDatabaseName("idx_app_job_status");
            builder.HasIndex(e => new { e.JobSeekerId, e.Status }).HasDatabaseName("idx_app_seeker_status");
            builder.HasIndex(e => new { e.Status, e.OfferExpiresAtUtc }).HasDatabaseName("idx_app_offer_expiry");
            builder.HasOne(e => e.JobSeeker).WithMany(e => e.Applications)
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_app_js");
            builder.HasOne(e => e.Job).WithMany(e => e.Applications)
                .HasForeignKey(e => e.JobId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_app_job");
            builder.HasOne(e => e.JobTimeSlot).WithMany(e => e.Applications)
                .HasForeignKey(e => new { e.JobTimeSlotId, e.JobId }).HasPrincipalKey(e => new { e.Id, e.JobId }).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_app_shift_job");
            builder.HasIndex(e => e.JobRecurringShiftId).HasDatabaseName("idx_app_recurring_shift_id");
            builder.HasOne(e => e.JobRecurringShift).WithMany(e => e.Applications)
                .HasForeignKey(e => e.JobRecurringShiftId).OnDelete(DeleteBehavior.SetNull).HasConstraintName("fk_app_recurring_shift");
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("chk_application_offer_timing", "offer_expires_at IS NULL OR offered_at IS NULL OR offer_expires_at > offered_at");
            });
        });

        modelBuilder.Entity<ApplicationStatusHistory>(builder =>
        {
            builder.ToTable("application_status_history");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.ApplicationId).HasColumnName("application_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.ActorUserId).HasColumnName("actor_user_id").HasColumnType("varchar(50)").HasMaxLength(50);
            builder.Property(e => e.OldStatus).HasColumnName("old_status").HasColumnType("varchar(32)").HasMaxLength(32);
            builder.Property(e => e.NewStatus).HasColumnName("new_status").HasColumnType("varchar(32)").IsRequired().HasMaxLength(32);
            builder.Property(e => e.ReasonCode).HasColumnName("reason_code").HasColumnType("varchar(100)").HasMaxLength(100);
            builder.Property(e => e.Details).HasColumnName("details").HasColumnType("varchar(1000)").HasMaxLength(1000);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => new { e.ApplicationId, e.CreatedAtUtc }).HasDatabaseName("idx_app_history_app_time");
            builder.HasOne(e => e.Application).WithMany(e => e.ApplicationStatusHistories)
                .HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_app_history_application");
            builder.HasOne(e => e.ActorUser).WithMany(e => e.ApplicationStatusHistories)
                .HasForeignKey(e => e.ActorUserId).OnDelete(DeleteBehavior.SetNull).HasConstraintName("fk_app_history_actor");
        });

        modelBuilder.Entity<ShiftPair>(builder =>
        {
            builder.ToTable("shift_pairs", table =>
                table.HasCheckConstraint("chk_shift_pair_rest", "rest_minutes IN (0, 15, 30, 60)"));
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.PrimaryApplicationId).HasColumnName("primary_application_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.SecondaryApplicationId).HasColumnName("secondary_application_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.RestMinutes).HasColumnName("rest_minutes").HasColumnType("int").IsRequired().HasDefaultValue(15).ValueGeneratedNever();
            builder.Property(e => e.SecondaryReminderEnabled).HasColumnName("secondary_reminder_enabled").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.PrimaryLeaveAtUtc).HasColumnName("primary_leave_at").HasColumnType("datetime");
            builder.Property(e => e.SecondaryLeaveAtUtc).HasColumnName("secondary_leave_at").HasColumnType("datetime");
            builder.Property(e => e.PrimaryOutcomeNotifiedAtUtc).HasColumnName("primary_outcome_notified_at").HasColumnType("datetime");
            builder.Property(e => e.SecondaryOutcomeNotifiedAtUtc).HasColumnName("secondary_outcome_notified_at").HasColumnType("datetime");
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.Property(e => e.UpdatedAtUtc).HasColumnName("updated_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => e.SecondaryApplicationId).IsUnique().HasDatabaseName("uq_shift_pair_secondary");
            builder.HasIndex(e => e.PrimaryApplicationId).HasDatabaseName("idx_shift_pair_primary");
            builder.HasIndex(e => e.JobSeekerId).HasDatabaseName("idx_shift_pair_seeker");
            builder.HasOne(e => e.JobSeeker).WithMany()
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_shift_pair_seeker");
            builder.HasOne(e => e.PrimaryApplication).WithMany()
                .HasForeignKey(e => e.PrimaryApplicationId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_shift_pair_primary");
            builder.HasOne(e => e.SecondaryApplication).WithMany()
                .HasForeignKey(e => e.SecondaryApplicationId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_shift_pair_secondary");
        });

        modelBuilder.Entity<SavedJob>(builder =>
        {
            builder.ToTable("saved_job");
            builder.HasKey(e => new { e.JobSeekerId, e.JobId });
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50).ValueGeneratedNever();
            builder.Property(e => e.JobId).HasColumnName("job_id").HasColumnType("bigint").IsRequired().ValueGeneratedNever();
            builder.Property(e => e.SavedAtUtc).HasColumnName("saved_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasOne(e => e.JobSeeker).WithMany(e => e.SavedJobs)
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_saved_js");
            builder.HasOne(e => e.Job).WithMany(e => e.SavedJobs)
                .HasForeignKey(e => e.JobId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_saved_job");
        });

        modelBuilder.Entity<AiScreeningTask>(builder =>
        {
            builder.ToTable("ai_screening_tasks");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.ApplicationId).HasColumnName("application_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.Status).HasColumnName("status").HasColumnType("enum('PENDING','PROCESSING','COMPLETED','FAILED','MANUAL_REVIEW')").IsRequired().HasConversion(new DatabaseEnumConverter<AiScreeningTaskStatus>()).HasDefaultValue(AiScreeningTaskStatus.Pending);
            builder.Property(e => e.RetryCount).HasColumnName("retry_count").HasColumnType("int").IsRequired().HasDefaultValue(0);
            builder.Property(e => e.NextRetryAtUtc).HasColumnName("next_retry_at").HasColumnType("datetime");
            builder.Property(e => e.WorkerId).HasColumnName("worker_id").HasColumnType("varchar(100)").HasMaxLength(100);
            builder.Property(e => e.LockedUntil).HasColumnName("locked_until").HasColumnType("datetime");
            builder.Property(e => e.LastError).HasColumnName("last_error").HasColumnType("varchar(1000)").HasMaxLength(1000);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.Property(e => e.StartedAtUtc).HasColumnName("started_at").HasColumnType("datetime");
            builder.Property(e => e.CompletedAtUtc).HasColumnName("completed_at").HasColumnType("datetime");
            builder.Property(e => e.UpdatedAtUtc).HasColumnName("updated_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();
            builder.HasIndex(e => e.ApplicationId).IsUnique().HasDatabaseName("uq_ai_task_application");
            builder.HasIndex(e => new { e.Status, e.NextRetryAtUtc, e.LockedUntil }).HasDatabaseName("idx_ai_task_pickup");
            builder.HasOne(e => e.Application).WithOne(e => e.AiScreeningTask)
                .HasForeignKey<AiScreeningTask>(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_ai_task_application");
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("chk_ai_task_retry", "retry_count >= 0");
            });
        });

        modelBuilder.Entity<CandidateScoringSettings>(builder =>
        {
            builder.ToTable("candidate_scoring_settings", table =>
                table.HasCheckConstraint("chk_candidate_scoring_singleton", "id = 1"));
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(e => e.RequiredWeight).HasColumnName("required_weight");
            builder.Property(e => e.PreferredWeight).HasColumnName("preferred_weight");
            builder.Property(e => e.PriorityReviewThreshold).HasColumnName("priority_review_threshold");
            builder.Property(e => e.EnforceRequiredCriteria).HasColumnName("enforce_required_criteria");
            builder.Property(e => e.GeneralCriterionPassThreshold)
                .HasColumnName("general_criterion_pass_threshold")
                .HasDefaultValue(CandidateScoringSettings.DefaultGeneralCriterionPassThreshold);
            builder.HasData(CandidateScoringSettings.Default);
        });

        modelBuilder.Entity<ApplicationCriteriaResult>(builder =>
        {
            builder.ToTable("application_criteria_results");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.ApplicationId).HasColumnName("application_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.CriterionId).HasColumnName("criterion_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.MatchStatus).HasColumnName("match_status").HasColumnType("enum('MATCH', 'NO_MATCH', 'UNKNOWN')").IsRequired().HasConversion(new DatabaseEnumConverter<CriteriaMatchStatus>());
            builder.Property(e => e.MatchPercentage).HasColumnName("match_percentage").HasColumnType("decimal(5,2)");
            builder.Property(e => e.AiReason).HasColumnName("ai_reason").HasColumnType("varchar(1000)").HasMaxLength(1000);
            builder.Property(e => e.EvaluatedAtUtc).HasColumnName("evaluated_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => new { e.ApplicationId, e.CriterionId }).IsUnique().HasDatabaseName("uq_app_criteria");
            builder.HasOne(e => e.Application).WithMany(e => e.ApplicationCriteriaResults)
                .HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_ai_res_app");
            builder.HasOne(e => e.Criterion).WithMany(e => e.ApplicationCriteriaResults)
                .HasForeignKey(e => e.CriterionId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_ai_res_criteria");
        });

        modelBuilder.Entity<Review>(builder =>
        {
            builder.ToTable("review");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.ApplicationId).HasColumnName("application_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.RecruiterId).HasColumnName("recruiter_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.Rating).HasColumnName("rating").HasColumnType("tinyint").IsRequired();
            builder.Property(e => e.Comment).HasColumnName("comment").HasColumnType("text");
            builder.Property(e => e.IsHidden).HasColumnName("is_hidden").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => e.ApplicationId).IsUnique().HasDatabaseName("uq_rev_app");
            builder.HasOne(e => e.Application).WithOne(e => e.Review)
                .HasForeignKey<Review>(e => e.ApplicationId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_rev_app");
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("chk_review_0", "rating BETWEEN 1 AND 5");
            });
        });

        modelBuilder.Entity<Package>(builder =>
        {
            builder.ToTable("package");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
            builder.Property(e => e.Price).HasColumnName("price").HasColumnType("decimal(12,2)").IsRequired();
            builder.Property(e => e.NormalPostLimit).HasColumnName("normal_post_limit").HasColumnType("int");
            builder.Property(e => e.UrgentPostLimit).HasColumnName("urgent_post_limit").HasColumnType("int");
            builder.Property(e => e.Description).HasColumnName("description").HasColumnType("varchar(500)").HasMaxLength(500);

            builder.Property(e => e.IsActive).HasColumnName("is_active").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(true);
        });

        modelBuilder.Entity<RecruiterPackagePurchase>(builder =>
        {
            builder.ToTable("recruiter_package_purchase");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.RecruiterId).HasColumnName("recruiter_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.PackageId).HasColumnName("package_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.OrderCode).HasColumnName("order_code").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.Status).HasColumnName("payment_status").HasColumnType("enum('PENDING','PAID','CANCELLED','FAILED')").IsRequired().HasConversion(new DatabaseEnumConverter<PaymentStatus>()).HasDefaultValue(PaymentStatus.Pending);
            builder.Property(e => e.PricePaid).HasColumnName("price_paid").HasColumnType("decimal(12,2)").IsRequired();
            builder.Property(e => e.PurchasedAtUtc).HasColumnName("purchased_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => e.OrderCode).IsUnique();
            builder.HasOne(e => e.Recruiter).WithMany(e => e.RecruiterPackagePurchases)
                .HasForeignKey(e => e.RecruiterId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_purch_recruiter");
            builder.HasOne(e => e.Package).WithMany(e => e.RecruiterPackagePurchases)
                .HasForeignKey(e => e.PackageId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_purch_pkg");
        });

        modelBuilder.Entity<PaymentEvent>(builder =>
        {
            builder.ToTable("payment_events");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.PurchaseId).HasColumnName("purchase_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.ProviderEventId).HasColumnName("provider_event_id").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
            builder.Property(e => e.Payload).HasColumnName("payload").HasColumnType("json").IsRequired();
            builder.Property(e => e.Processed).HasColumnName("processed").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => e.ProviderEventId).IsUnique();
            builder.HasOne(e => e.Purchase).WithMany(e => e.PaymentEvents)
                .HasForeignKey(e => e.PurchaseId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_pe_purchase");
        });

        modelBuilder.Entity<RecruiterQuota>(builder =>
        {
            builder.ToTable("recruiter_quotas");
            builder.HasKey(e => e.RecruiterId);
            builder.Property(e => e.RecruiterId).HasColumnName("recruiter_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50).ValueGeneratedNever();
            builder.Property(e => e.NormalPostsRemaining).HasColumnName("normal_posts_remaining").HasColumnType("int").IsRequired().HasDefaultValue(0);
            builder.Property(e => e.UrgentPostsRemaining).HasColumnName("urgent_posts_remaining").HasColumnType("int").IsRequired().HasDefaultValue(0);
            builder.HasOne(e => e.Recruiter).WithOne(e => e.RecruiterQuota)
                .HasForeignKey<RecruiterQuota>(e => e.RecruiterId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_quota_recruiter");
        });

        modelBuilder.Entity<RecruiterQuotaLedger>(builder =>
        {
            builder.ToTable("recruiter_quota_ledger");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.RecruiterId).HasColumnName("recruiter_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.PurchaseId).HasColumnName("purchase_id").HasColumnType("bigint");
            builder.Property(e => e.JobId).HasColumnName("job_id").HasColumnType("bigint");
            builder.Property(e => e.QuotaType).HasColumnName("quota_type").HasColumnType("enum('NORMAL','URGENT')").IsRequired().HasConversion(new DatabaseEnumConverter<RecruiterQuotaLedgerQuotaType>());
            builder.Property(e => e.QuantityChange).HasColumnName("quantity_change").HasColumnType("int").IsRequired();
            builder.Property(e => e.Reason).HasColumnName("reason").HasColumnType("enum('PACKAGE_PURCHASE','JOB_POSTED','JOB_REJECTED_REFUND')").IsRequired().HasConversion(new DatabaseEnumConverter<RecruiterQuotaLedgerReason>());
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasOne(e => e.Recruiter).WithMany(e => e.RecruiterQuotaLedgers)
                .HasForeignKey(e => e.RecruiterId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_ql_recruiter");
            builder.HasOne(e => e.Purchase).WithMany(e => e.RecruiterQuotaLedgers)
                .HasForeignKey(e => e.PurchaseId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_ql_purchase");
        });

        modelBuilder.Entity<Post>(builder =>
        {
            builder.ToTable("posts");
            builder.Property(e => e.ModerationStatus).HasColumnName("moderation_status").HasColumnType("enum('NOT_ANALYZED','PASSED','FLAGGED','PENDING_REVIEW','HIDDEN')").HasConversion(new DatabaseEnumConverter<PostModerationStatus>()).HasDefaultValue(PostModerationStatus.NotAnalyzed);
            builder.Property(e => e.AiConfidenceScore).HasColumnName("ai_confidence_score").HasColumnType("decimal(5,2)");
            builder.Property(e => e.AiModerationResultJson).HasColumnName("ai_moderation_result_json").HasColumnType("json");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.Content).HasColumnName("content").HasColumnType("text").IsRequired();
            builder.Property(e => e.Type).HasColumnName("type").HasColumnType("enum('EXPERIENCE','TIP','WARNING')").IsRequired().HasConversion(new DatabaseEnumConverter<PostType>());
            builder.Property(e => e.IsHidden).HasColumnName("is_hidden").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("timestamp").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasOne(e => e.User).WithMany(e => e.Posts)
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_posts_user");
        });

        modelBuilder.Entity<PostComment>(builder =>
        {
            builder.ToTable("post_comments");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.Content).HasColumnName("content").HasColumnType("text").IsRequired();
            builder.Property(e => e.IsDeleted).HasColumnName("is_deleted").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("timestamp").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasOne(e => e.Post).WithMany(e => e.PostComments)
                .HasForeignKey(e => e.PostId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_comment_post");
            builder.HasOne(e => e.User).WithMany(e => e.PostComments)
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_comment_user");
        });

        modelBuilder.Entity<PostLike>(builder =>
        {
            builder.ToTable("post_likes");
            builder.HasKey(e => new { e.PostId, e.UserId });
            builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("bigint").IsRequired().ValueGeneratedNever();
            builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50).ValueGeneratedNever();
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasOne(e => e.Post).WithMany(e => e.PostLikes)
                .HasForeignKey(e => e.PostId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_like_post");
            builder.HasOne(e => e.User).WithMany(e => e.PostLikes)
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_like_user");
        });

        modelBuilder.Entity<Report>(builder =>
        {
            builder.ToTable("report");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.ReporterId).HasColumnName("reporter_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.TargetType).HasColumnName("target_type").HasColumnType("enum('USER','JOB','APPLICATION','REVIEW','POST','COMMENT')").IsRequired().HasConversion(new DatabaseEnumConverter<ReportTargetType>());
            builder.Property(e => e.TargetId).HasColumnName("target_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.Reason).HasColumnName("reason").HasColumnType("text").IsRequired();
            builder.Property(e => e.EvidenceImagesJson).HasColumnName("evidence_images_json").HasColumnType("json");
            builder.Property(e => e.Status).HasColumnName("status").HasColumnType("enum('PENDING','IN_REVIEW','ACCEPTED','REJECTED','RESOLVED')").IsRequired().HasConversion(new DatabaseEnumConverter<ReportStatus>()).HasDefaultValue(ReportStatus.Pending);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => new { e.TargetType, e.TargetId }).HasDatabaseName("idx_report_target");
            builder.HasIndex(e => new { e.TargetType, e.TargetId, e.Status }).HasDatabaseName("idx_report_target_status");
            builder.HasIndex(e => new { e.Status, e.CreatedAtUtc }).HasDatabaseName("idx_report_status");
            builder.HasIndex(e => e.CreatedAtUtc).HasDatabaseName("idx_report_created_at");
            builder.HasOne(e => e.Reporter).WithMany(e => e.Reports)
                .HasForeignKey(e => e.ReporterId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_report_reporter");
        });

        modelBuilder.Entity<Notification>(builder =>
        {
            builder.ToTable("notification");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.NotificationType).HasColumnName("notification_type").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.SourceEventKey).HasColumnName("source_event_key").HasColumnType("varchar(160)").HasMaxLength(160).UseCollation("utf8mb4_bin");
            builder.Property(e => e.SourceEventType).HasColumnName("source_event_type").HasColumnType("varchar(80)").HasMaxLength(80);
            builder.Property(e => e.SourceApplicationId).HasColumnName("source_application_id").HasColumnType("bigint");
            builder.HasIndex(e => e.SourceEventKey).IsUnique().HasDatabaseName("uq_notification_source_event");
            builder.Property(e => e.Title).HasColumnName("title").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
            builder.Property(e => e.Content).HasColumnName("content").HasColumnType("text").IsRequired();
            builder.Property(e => e.Payload).HasColumnName("payload").HasColumnType("json");
            builder.Property(e => e.IsRead).HasColumnName("is_read").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasOne(e => e.User).WithMany(e => e.Notifications)
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_notification_user");
        });

        modelBuilder.Entity<NotificationOutbox>(builder =>
        {
            builder.ToTable("notification_outbox");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.EventKey).HasColumnName("event_key").HasColumnType("varchar(160)").IsRequired().HasMaxLength(160).UseCollation("utf8mb4_bin");
            builder.Property(e => e.EventType).HasColumnName("event_type").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
            builder.Property(e => e.RecipientUserId).HasColumnName("recipient_user_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.ApplicationId).HasColumnName("application_id").HasColumnType("bigint");
            builder.Property(e => e.NotificationId).HasColumnName("notification_id").HasColumnType("bigint");
            builder.Property(e => e.PayloadVersion).HasColumnName("payload_version").HasColumnType("int").HasDefaultValue(0);
            builder.Property(e => e.NotificationType).HasColumnName("notification_type").HasColumnType("varchar(50)").HasMaxLength(50);
            builder.Property(e => e.Title).HasColumnName("title").HasColumnType("varchar(255)").HasMaxLength(255);
            builder.Property(e => e.Content).HasColumnName("content").HasColumnType("text");
            builder.Property(e => e.ClaimToken).HasColumnName("claim_token").HasColumnType("varchar(64)").HasMaxLength(64).IsConcurrencyToken();
            builder.Property(e => e.ClaimedUntilUtc).HasColumnName("claimed_until").HasColumnType("datetime");
            builder.Property(e => e.RealtimeDeliveredAtUtc).HasColumnName("realtime_delivered_at").HasColumnType("datetime");
            builder.Property(e => e.EmailDeliveredAtUtc).HasColumnName("email_delivered_at").HasColumnType("datetime");
            builder.Property(e => e.PushDeliveredAtUtc).HasColumnName("push_delivered_at").HasColumnType("datetime");
            builder.Property(e => e.Payload).HasColumnName("payload").HasColumnType("json").IsRequired();
            builder.Property(e => e.DeliveryStatus).HasColumnName("delivery_status").HasColumnType("enum('PENDING','PROCESSING','SENT','FAILED')").IsRequired().HasConversion(new DatabaseEnumConverter<NotificationOutboxDeliveryStatus>()).HasDefaultValue(NotificationOutboxDeliveryStatus.Pending);
            builder.Property(e => e.AttemptCount).HasColumnName("attempt_count").HasColumnType("int").IsRequired().HasDefaultValue(0);
            builder.Property(e => e.NextAttemptAtUtc).HasColumnName("next_attempt_at").HasColumnType("datetime");
            builder.Property(e => e.DeliveredAtUtc).HasColumnName("delivered_at").HasColumnType("datetime");
            builder.Property(e => e.LastError).HasColumnName("last_error").HasColumnType("varchar(1000)").HasMaxLength(1000);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => e.EventKey).IsUnique();
            builder.HasIndex(e => new { e.DeliveryStatus, e.NextAttemptAtUtc }).HasDatabaseName("idx_outbox_dispatch");
            builder.HasIndex(e => new { e.DeliveryStatus, e.ClaimedUntilUtc }).HasDatabaseName("idx_outbox_lease");
            builder.HasOne(e => e.Notification).WithMany().HasForeignKey(e => e.NotificationId)
                .OnDelete(DeleteBehavior.SetNull).HasConstraintName("fk_outbox_notification");
            builder.HasOne(e => e.RecipientUser).WithMany(e => e.NotificationOutboxes)
                .HasForeignKey(e => e.RecipientUserId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_outbox_user");
            builder.HasOne(e => e.Application).WithMany(e => e.NotificationOutboxes)
                .HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.SetNull).HasConstraintName("fk_outbox_application");
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("chk_outbox_attempt", "attempt_count >= 0");
            });
        });

        modelBuilder.Entity<ModerationRule>(builder =>
        {
            builder.ToTable("moderation_rules");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.RuleName).HasColumnName("rule_name").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
            builder.Property(e => e.RuleScope).HasColumnName("rule_scope").HasColumnType("enum('JOB','POST','COMMENT','REVIEW','ALL')").IsRequired().HasConversion(new DatabaseEnumConverter<ModerationRuleRuleScope>()).HasDefaultValue(ModerationRuleRuleScope.All).ValueGeneratedNever();
            builder.Property(e => e.Pattern).HasColumnName("pattern").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.ConfidenceThreshold).HasColumnName("confidence_threshold").HasColumnType("decimal(5,2)").IsRequired().HasDefaultValue(80.00m).ValueGeneratedNever();
            builder.Property(e => e.ModerationAction).HasColumnName("moderation_action").HasColumnType("enum('FLAG','HIDE','PENDING_REVIEW')").IsRequired().HasConversion(new DatabaseEnumConverter<ModerationRuleModerationAction>()).HasDefaultValue(ModerationRuleModerationAction.PendingReview).ValueGeneratedNever();
            builder.Property(e => e.IsActive).HasColumnName("is_active").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(true);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.Property(e => e.UpdatedAtUtc).HasColumnName("updated_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();
            builder.HasIndex(e => new { e.IsActive, e.RuleScope }).HasDatabaseName("idx_rule_active_scope");
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("chk_rule_confidence", "confidence_threshold BETWEEN 0 AND 100");
            });
        });

        modelBuilder.Entity<ModerationAction>(builder =>
        {
            builder.ToTable("moderation_actions");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.ModeratorId).HasColumnName("moderator_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.ReportId).HasColumnName("report_id").HasColumnType("bigint");
            builder.Property(e => e.ContentType).HasColumnName("content_type").HasColumnType("enum('JOB','POST','COMMENT','REVIEW','USER')").IsRequired().HasConversion(new DatabaseEnumConverter<ModerationActionContentType>());
            builder.Property(e => e.TargetId).HasColumnName("target_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.Action).HasColumnName("action").HasColumnType("enum('APPROVE','REJECT','HIDE','SHOW','BLOCK','UNBLOCK','CHANGE_ACCOUNT_STATUS')").IsRequired().HasConversion(new DatabaseEnumConverter<ModerationActionAction>());
            builder.Property(e => e.Reason).HasColumnName("reason").HasColumnType("text");
            builder.Property(e => e.PreviousStatus).HasColumnName("previous_status").HasColumnType("varchar(50)").HasMaxLength(50);
            builder.Property(e => e.NewStatus).HasColumnName("new_status").HasColumnType("varchar(50)").HasMaxLength(50);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => new { e.ContentType, e.TargetId }).HasDatabaseName("idx_moderation_target");
            builder.HasIndex(e => new { e.ModeratorId, e.CreatedAtUtc }).HasDatabaseName("idx_moderation_actor_time");
            builder.HasOne(e => e.Moderator).WithMany(e => e.ModerationActions)
                .HasForeignKey(e => e.ModeratorId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_mod_action_user");
        });

        modelBuilder.Entity<SystemLog>(builder =>
        {
            builder.ToTable("system_logs");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.ActorUserId).HasColumnName("actor_user_id").HasColumnType("varchar(50)").HasMaxLength(50);
            builder.Property(e => e.ActorDisplayName).HasColumnName("actor_display_name").HasColumnType("varchar(255)").HasMaxLength(255);
            builder.Property(e => e.EventType).HasColumnName("event_type").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
            builder.Property(e => e.Category).HasColumnName("category").HasColumnType("enum('AUTHENTICATION','DATA_CHANGE','SYSTEM','SECURITY')").IsRequired().HasConversion(new DatabaseEnumConverter<SystemLogCategory>()).HasDefaultValue(SystemLogCategory.System);
            builder.Property(e => e.Level).HasColumnName("level").HasColumnType("enum('INFORMATION','WARNING','ERROR','CRITICAL')").IsRequired().HasConversion(new DatabaseEnumConverter<SystemLogLevel>()).HasDefaultValue(SystemLogLevel.Information);
            builder.Property(e => e.Message).HasColumnName("message").HasColumnType("varchar(1000)").IsRequired().HasMaxLength(1000).HasDefaultValue(string.Empty);
            builder.Property(e => e.Source).HasColumnName("source").HasColumnType("varchar(150)").HasMaxLength(150);
            builder.Property(e => e.TraceId).HasColumnName("trace_id").HasColumnType("varchar(100)").HasMaxLength(100);
            builder.Property(e => e.RequestMethod).HasColumnName("request_method").HasColumnType("varchar(10)").HasMaxLength(10);
            builder.Property(e => e.RequestPath).HasColumnName("request_path").HasColumnType("varchar(2048)").HasMaxLength(2048);
            builder.Property(e => e.StatusCode).HasColumnName("status_code").HasColumnType("int");
            builder.Property(e => e.DurationMilliseconds).HasColumnName("duration_milliseconds").HasColumnType("bigint");
            builder.Property(e => e.DetailsJson).HasColumnName("details_json").HasColumnType("json");
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime(3)").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP(3)");
            builder.HasIndex(e => new { e.CreatedAtUtc, e.Id }).HasDatabaseName("idx_system_log_created_id");
            builder.HasIndex(e => new { e.Level, e.CreatedAtUtc }).HasDatabaseName("idx_system_log_level_created");
            builder.HasIndex(e => new { e.Category, e.CreatedAtUtc }).HasDatabaseName("idx_system_log_category_created");
            builder.HasIndex(e => new { e.EventType, e.CreatedAtUtc }).HasDatabaseName("idx_system_log_event_created");
            builder.HasIndex(e => new { e.ActorUserId, e.CreatedAtUtc }).HasDatabaseName("idx_system_log_actor_created");
            builder.HasIndex(e => e.TraceId).HasDatabaseName("idx_system_log_trace");
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("chk_system_log_status_code", "status_code IS NULL OR status_code BETWEEN 100 AND 599");
                table.HasCheckConstraint("chk_system_log_duration", "duration_milliseconds IS NULL OR duration_milliseconds >= 0");
            });
        });

        modelBuilder.Entity<BackupRecord>(builder =>
        {
            builder.ToTable("backup_records");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.BackupName).HasColumnName("backup_name").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
            builder.Property(e => e.Status).HasColumnName("status").HasColumnType("enum('CREATING','COMPLETED','FAILED','DELETED','QUEUED')").IsRequired().HasConversion(new DatabaseEnumConverter<BackupRecordStatus>()).HasDefaultValue(BackupRecordStatus.Creating);
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.Property(e => e.RequestedByUserId).HasColumnName("requested_by_user_id").HasColumnType("varchar(50)").HasMaxLength(50);
            builder.Property(e => e.Reason).HasColumnName("reason").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.StartedAtUtc).HasColumnName("started_at").HasColumnType("datetime(6)");
            builder.Property(e => e.CompletedAtUtc).HasColumnName("completed_at").HasColumnType("datetime(6)");
            builder.Property(e => e.StorageKey).HasColumnName("storage_key").HasColumnType("varchar(255)").HasMaxLength(255);
            builder.Property(e => e.SizeBytes).HasColumnName("size_bytes").HasColumnType("bigint");
            builder.Property(e => e.Sha256).HasColumnName("sha256").HasColumnType("varchar(64)").HasMaxLength(64);
            builder.Property(e => e.ErrorMessage).HasColumnName("error_message").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.ExecutionToken).HasColumnName("execution_token").HasColumnType("varchar(32)").HasMaxLength(32);
            builder.Property(e => e.LeaseUntilUtc).HasColumnName("lease_until").HasColumnType("datetime(6)");
            builder.Property(e => e.AttemptCount).HasColumnName("attempt_count").HasColumnType("int").IsRequired().HasDefaultValue(0);
            builder.HasIndex(e => e.BackupName).IsUnique().HasDatabaseName("ux_backup_name");
            builder.HasIndex(e => new { e.Status, e.Id }).HasDatabaseName("idx_backup_status_id");
        });

        modelBuilder.Entity<RestoreHistory>(builder =>
        {
            builder.ToTable("restore_history");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.BackupId).HasColumnName("backup_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.Status).HasColumnName("status").HasColumnType("enum('RUNNING','COMPLETED','FAILED','QUEUED')").IsRequired().HasConversion(new DatabaseEnumConverter<RestoreHistoryStatus>()).HasDefaultValue(RestoreHistoryStatus.Queued).HasSentinel(RestoreHistoryStatus.Queued);
            builder.Property(e => e.RequestedByUserId).HasColumnName("requested_by_user_id").HasColumnType("varchar(50)").HasMaxLength(50);
            builder.Property(e => e.Reason).HasColumnName("reason").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.Property(e => e.RequestedAtUtc).HasColumnName("requested_at").HasColumnType("datetime(6)").IsRequired();
            builder.Property(e => e.StartedAtUtc).HasColumnName("started_at").HasColumnType("datetime(6)");
            builder.Property(e => e.CompletedAtUtc).HasColumnName("completed_at").HasColumnType("datetime(6)");
            builder.Property(e => e.TargetDatabase).HasColumnName("target_database").HasColumnType("varchar(64)").HasMaxLength(64);
            builder.Property(e => e.ErrorMessage).HasColumnName("error_message").HasColumnType("varchar(500)").HasMaxLength(500);
            builder.HasIndex(e => new { e.Status, e.Id }).HasDatabaseName("idx_restore_status_id");
            builder.HasOne(e => e.Backup).WithMany(e => e.RestoreHistorys)
                .HasForeignKey(e => e.BackupId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_restore_backup");
        });

        modelBuilder.Entity<UserDeviceToken>(builder =>
        {
            builder.ToTable("user_device_tokens");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.DeviceToken).HasColumnName("device_token").HasColumnType("varchar(512)").IsRequired().HasMaxLength(512);
            builder.Property(e => e.Platform).HasColumnName("platform").HasColumnType("varchar(20)").IsRequired().HasMaxLength(20).HasDefaultValue("android");
            builder.Property(e => e.DeviceId).HasColumnName("device_id").HasColumnType("varchar(128)").HasMaxLength(128);
            builder.Property(e => e.IsActive).HasColumnName("is_active").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(true);
            builder.Property(e => e.LastSeenAtUtc).HasColumnName("last_seen_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => e.DeviceToken).IsUnique().HasDatabaseName("uq_user_device_tokens_token");
            builder.HasIndex(e => new { e.UserId, e.IsActive }).HasDatabaseName("idx_user_device_tokens_user_active");
            builder.HasOne(e => e.User).WithMany()
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_user_device_tokens_user");
        });

        modelBuilder.Entity<HighMatchAlertDelivery>(builder =>
        {
            builder.ToTable("high_match_alert_deliveries");
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.DomainEvents);
            builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            builder.Property(e => e.JobSeekerId).HasColumnName("jobseeker_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
            builder.Property(e => e.JobId).HasColumnName("job_id").HasColumnType("bigint").IsRequired();
            builder.Property(e => e.MatchScore).HasColumnName("match_score").HasColumnType("decimal(5,2)").IsRequired();
            builder.Property(e => e.NotificationId).HasColumnName("notification_id").HasColumnType("bigint");
            builder.Property(e => e.AlertedAtUtc).HasColumnName("alerted_at").HasColumnType("datetime").IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP");
            builder.HasIndex(e => new { e.JobSeekerId, e.JobId }).IsUnique().HasDatabaseName("uq_high_match_alert_seeker_job");
            builder.HasOne(e => e.JobSeeker).WithMany()
                .HasForeignKey(e => e.JobSeekerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_high_match_alert_js");
            builder.HasOne(e => e.Job).WithMany()
                .HasForeignKey(e => e.JobId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_high_match_alert_job");
            builder.HasOne(e => e.Notification).WithMany()
                .HasForeignKey(e => e.NotificationId).OnDelete(DeleteBehavior.SetNull).HasConstraintName("fk_high_match_alert_notif");
        });

    }
}
