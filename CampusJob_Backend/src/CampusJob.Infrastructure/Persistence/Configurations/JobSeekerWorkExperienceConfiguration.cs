using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusJob.Infrastructure.Persistence.Configurations;

public sealed class JobSeekerWorkExperienceConfiguration : IEntityTypeConfiguration<JobSeekerWorkExperience>
{
    public void Configure(EntityTypeBuilder<JobSeekerWorkExperience> builder)
    {
        builder.ToTable("jobseeker_work_experiences", table => table.HasCheckConstraint("ck_work_experience_period",
            "(`is_current` = 1 AND `end_date` IS NULL) OR (`is_current` = 0 AND `end_date` IS NOT NULL AND `end_date` >= `start_date`)"));
        builder.HasKey(experience => experience.Id);
        builder.Ignore(experience => experience.DomainEvents);
        builder.Property(experience => experience.Id).HasColumnName("id").HasColumnType("bigint").ValueGeneratedOnAdd();
        builder.Property(experience => experience.JobSeekerId).HasColumnName("jobseeker_id").HasMaxLength(50).IsRequired();
        builder.Property(experience => experience.Role).HasColumnName("role").HasMaxLength(JobSeekerWorkExperience.RoleMaxLength).IsRequired();
        builder.Property(experience => experience.Organization).HasColumnName("organization").HasMaxLength(JobSeekerWorkExperience.OrganizationMaxLength).IsRequired();
        builder.Property(experience => experience.EmploymentType).HasColumnName("employment_type")
            .HasColumnType("enum('FULL_TIME','PART_TIME','INTERNSHIP','VOLUNTEER','OTHER')")
            .HasConversion(new DatabaseEnumConverter<EmploymentType>()).IsRequired();
        builder.Property(experience => experience.StartDate).HasColumnName("start_date").HasColumnType("date").IsRequired();
        builder.Property(experience => experience.EndDate).HasColumnName("end_date").HasColumnType("date");
        builder.Property(experience => experience.IsCurrent).HasColumnName("is_current").IsRequired();
        builder.Property(experience => experience.RecurringShift).HasColumnName("recurring_shift").HasMaxLength(JobSeekerWorkExperience.RecurringShiftMaxLength);
        builder.Property(experience => experience.Description).HasColumnName("description").HasMaxLength(JobSeekerWorkExperience.DescriptionMaxLength);
        builder.Property(experience => experience.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("datetime(6)")
            .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        builder.Property(experience => experience.UpdatedAtUtc).HasColumnName("updated_at_utc").HasColumnType("datetime(6)")
            .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        builder.Property(experience => experience.Version).HasColumnName("version").HasColumnType("char(36)").IsConcurrencyToken();
        builder.HasIndex(experience => new { experience.JobSeekerId, experience.IsCurrent, experience.StartDate, experience.Id })
            .HasDatabaseName("ix_work_experience_owner_order");
        builder.HasOne(experience => experience.JobSeeker).WithMany(seeker => seeker.WorkExperiences)
            .HasForeignKey(experience => experience.JobSeekerId).OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_work_experience_jobseeker");
    }
}
