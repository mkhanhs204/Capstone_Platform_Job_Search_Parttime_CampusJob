using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusJob.Infrastructure.Persistence.Configurations;

public sealed class RecruiterVerificationConfiguration :
    IEntityTypeConfiguration<RecruiterVerificationRequest>,
    IEntityTypeConfiguration<RecruiterVerificationDocument>
{
    public void Configure(EntityTypeBuilder<RecruiterVerificationRequest> builder)
    {
        builder.ToTable("recruiter_verification_requests");
        builder.HasKey(e => e.Id);
        builder.Ignore(e => e.DomainEvents);

        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").ValueGeneratedOnAdd();
        builder.Property(e => e.RecruiterId).HasColumnName("recruiter_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
        builder.Property(e => e.EmployerType)
            .HasColumnName("employer_type")
            .HasColumnType("enum('INDIVIDUAL','HOUSEHOLD_STORE','ENTERPRISE')")
            .IsRequired()
            .HasConversion(new DatabaseEnumConverter<RecruiterEmployerType>());
        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasColumnType("enum('UNVERIFIED','PENDING_REVIEW','VERIFIED','CHANGES_REQUESTED','REJECTED','REVOKED')")
            .IsRequired()
            .HasConversion(new DatabaseEnumConverter<RecruiterVerificationStatus>());

        builder.Property(e => e.ContactPersonName).HasColumnName("contact_person_name").HasMaxLength(150).IsRequired();
        builder.Property(e => e.ContactPersonRole).HasColumnName("contact_person_role").HasMaxLength(100).IsRequired();
        builder.Property(e => e.ContactPhone).HasColumnName("contact_phone").HasMaxLength(30).IsRequired();
        builder.Property(e => e.ContactEmail).HasColumnName("contact_email").HasMaxLength(150).IsRequired();
        builder.Property(e => e.WorkplaceAddress).HasColumnName("workplace_address").HasMaxLength(255).IsRequired();

        builder.Property(e => e.RelationToJob).HasColumnName("relation_to_job").HasMaxLength(150);
        builder.Property(e => e.RecruitmentPurpose).HasColumnName("recruitment_purpose").HasColumnType("text");
        builder.Property(e => e.SocialProfileUrl).HasColumnName("social_profile_url").HasMaxLength(500);
        builder.Property(e => e.BackupContactPhone).HasColumnName("backup_contact_phone").HasMaxLength(30);
        builder.Property(e => e.CitizenIdMaskedSnapshot).HasColumnName("citizen_id_masked_snapshot").HasMaxLength(20);

        builder.Property(e => e.StoreName).HasColumnName("store_name").HasMaxLength(255);
        builder.Property(e => e.OwnerOrManagerName).HasColumnName("owner_or_manager_name").HasMaxLength(150);
        builder.Property(e => e.HouseholdTaxCode).HasColumnName("household_tax_code").HasMaxLength(20);
        builder.Property(e => e.StorefrontPublicUrl).HasColumnName("storefront_public_url").HasMaxLength(500);

        builder.Property(e => e.LegalCompanyName).HasColumnName("legal_company_name").HasMaxLength(255);
        builder.Property(e => e.BrandName).HasColumnName("brand_name").HasMaxLength(255);
        builder.Property(e => e.EnterpriseTaxCode).HasColumnName("enterprise_tax_code").HasMaxLength(20);
        builder.Property(e => e.RegisteredHeadquartersAddress).HasColumnName("registered_hq_address").HasMaxLength(255);
        builder.Property(e => e.BranchAddress).HasColumnName("branch_address").HasMaxLength(255);
        builder.Property(e => e.LegalRepresentativeName).HasColumnName("legal_representative_name").HasMaxLength(150);
        builder.Property(e => e.CompanyWebsiteUrl).HasColumnName("company_website_url").HasMaxLength(500);

        builder.Property(e => e.PrivacyConsentAtUtc).HasColumnName("privacy_consent_at_utc").HasColumnType("datetime(6)")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(e => e.SubmittedAtUtc).HasColumnName("submitted_at_utc").HasColumnType("datetime(6)")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(e => e.ReviewedByManagerId).HasColumnName("reviewed_by_manager_id").HasColumnType("varchar(50)").HasMaxLength(50);
        builder.Property(e => e.ReviewedAtUtc).HasColumnName("reviewed_at_utc").HasColumnType("datetime(6)")
            .HasConversion(
                v => v,
                v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : null);
        builder.Property(e => e.ReviewNotes).HasColumnName("review_notes").HasColumnType("text");
        builder.Property(e => e.RejectionReason).HasColumnName("rejection_reason").HasColumnType("text");
        builder.Property(e => e.Version).HasColumnName("version").IsConcurrencyToken();

        builder.HasIndex(e => new { e.RecruiterId, e.SubmittedAtUtc }).HasDatabaseName("idx_rec_verif_recruiter_time");
        builder.HasIndex(e => new { e.Status, e.SubmittedAtUtc }).HasDatabaseName("idx_rec_verif_status_time");

        builder.HasOne(e => e.Recruiter)
            .WithMany(r => r.VerificationRequests)
            .HasForeignKey(e => e.RecruiterId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_rec_verif_recruiter");

        builder.HasOne(e => e.ReviewedByManager)
            .WithMany()
            .HasForeignKey(e => e.ReviewedByManagerId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("fk_rec_verif_manager");
    }

    public void Configure(EntityTypeBuilder<RecruiterVerificationDocument> builder)
    {
        builder.ToTable("recruiter_verification_documents");
        builder.HasKey(e => e.Id);
        builder.Ignore(e => e.DomainEvents);

        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("bigint").ValueGeneratedOnAdd();
        builder.Property(e => e.VerificationRequestId).HasColumnName("verification_request_id").HasColumnType("bigint").IsRequired();
        builder.Property(e => e.DocumentType)
            .HasColumnName("document_type")
            .HasColumnType("enum('BUSINESS_LICENSE','STOREFRONT_PHOTO','AUTHORIZATION_LETTER','REPRESENTATIVE_ID_CARD','OTHER_PROOF')")
            .IsRequired()
            .HasConversion(new DatabaseEnumConverter<RecruiterVerificationDocumentType>());
        builder.Property(e => e.StorageReference).HasColumnName("storage_reference").HasMaxLength(500).IsRequired();
        builder.Property(e => e.OriginalFileName).HasColumnName("original_file_name").HasMaxLength(255).IsRequired();
        builder.Property(e => e.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        builder.Property(e => e.FileSizeBytes).HasColumnName("file_size_bytes").IsRequired();
        builder.Property(e => e.UploadedAtUtc).HasColumnName("uploaded_at_utc").HasColumnType("datetime(6)")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        builder.HasOne(e => e.VerificationRequest)
            .WithMany(r => r.Documents)
            .HasForeignKey(e => e.VerificationRequestId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_rec_verif_doc_request");
    }
}
