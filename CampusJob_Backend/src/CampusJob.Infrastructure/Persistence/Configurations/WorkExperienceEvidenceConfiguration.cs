using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusJob.Infrastructure.Persistence.Configurations;

public sealed class WorkExperienceEvidenceConfiguration : IEntityTypeConfiguration<JobSeekerWorkExperienceEvidence>, IEntityTypeConfiguration<WorkExperienceEvidenceCleanup>
{
    public void Configure(EntityTypeBuilder<JobSeekerWorkExperienceEvidence> builder)
    {
        builder.ToTable("jobseeker_work_experience_evidence");
        builder.HasKey(e => e.Id); builder.Ignore(e => e.DomainEvents);
        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
        builder.Property(e => e.WorkExperienceId).HasColumnName("work_experience_id");
        builder.Property(e => e.StorageReference).HasColumnName("storage_reference").HasMaxLength(500).IsRequired();
        builder.Property(e => e.OriginalFileName).HasColumnName("original_file_name").HasMaxLength(255).IsRequired();
        builder.Property(e => e.ContentType).HasColumnName("content_type").HasMaxLength(50).IsRequired();
        builder.Property(e => e.UploadedAtUtc).HasColumnName("uploaded_at_utc").HasColumnType("datetime(6)")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.HasOne(e => e.WorkExperience).WithMany(e => e.Evidence).HasForeignKey(e => e.WorkExperienceId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_experience_evidence_experience");
    }

    public void Configure(EntityTypeBuilder<WorkExperienceEvidenceCleanup> builder)
    {
        builder.ToTable("work_experience_evidence_cleanup");
        builder.HasKey(e => e.Id); builder.Ignore(e => e.DomainEvents);
        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
        builder.Property(e => e.OwnerId).HasColumnName("owner_id").HasMaxLength(50).IsRequired();
        builder.Property(e => e.WorkExperienceId).HasColumnName("work_experience_id");
        builder.Property(e => e.StorageReference).HasColumnName("storage_reference").HasMaxLength(500).IsRequired();
        builder.Property(e => e.Attempts).HasColumnName("attempts");
        builder.Property(e => e.NextAttemptAtUtc).HasColumnName("next_attempt_at_utc").HasColumnType("datetime(6)")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.HasIndex(e => e.NextAttemptAtUtc).HasDatabaseName("ix_experience_cleanup_due");
    }
}
