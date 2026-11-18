using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecruiterVerificationRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "employer_type",
                table: "recruiter",
                type: "enum('INDIVIDUAL','HOUSEHOLD_STORE','ENTERPRISE')",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "verification_status",
                table: "recruiter",
                type: "enum('UNVERIFIED','PENDING_REVIEW','VERIFIED','CHANGES_REQUESTED','REJECTED','REVOKED')",
                nullable: false,
                defaultValue: "UNVERIFIED")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "verified_employer_type",
                table: "recruiter",
                type: "enum('INDIVIDUAL','HOUSEHOLD_STORE','ENTERPRISE')",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "verified_tax_code",
                table: "recruiter",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "recruiter_verification_requests",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    recruiter_id = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    employer_type = table.Column<string>(type: "enum('INDIVIDUAL','HOUSEHOLD_STORE','ENTERPRISE')", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    status = table.Column<string>(type: "enum('UNVERIFIED','PENDING_REVIEW','VERIFIED','CHANGES_REQUESTED','REJECTED','REVOKED')", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    contact_person_name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    contact_person_role = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    contact_phone = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    contact_email = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    workplace_address = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    relation_to_job = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    recruitment_purpose = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    social_profile_url = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    backup_contact_phone = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    citizen_id_masked_snapshot = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    store_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    owner_or_manager_name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    household_tax_code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    storefront_public_url = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    legal_company_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    brand_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    enterprise_tax_code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    registered_hq_address = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    branch_address = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    legal_representative_name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    company_website_url = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    privacy_consent_at_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    submitted_at_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    reviewed_by_manager_id = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    reviewed_at_utc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    review_notes = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    rejection_reason = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    version = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recruiter_verification_requests", x => x.id);
                    table.ForeignKey(
                        name: "fk_rec_verif_manager",
                        column: x => x.reviewed_by_manager_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_rec_verif_recruiter",
                        column: x => x.recruiter_id,
                        principalTable: "recruiter",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "recruiter_verification_documents",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    verification_request_id = table.Column<long>(type: "bigint", nullable: false),
                    document_type = table.Column<string>(type: "enum('BUSINESS_LICENSE','STOREFRONT_PHOTO','AUTHORIZATION_LETTER','REPRESENTATIVE_ID_CARD','OTHER_PROOF')", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    storage_reference = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    original_file_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    content_type = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    file_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    uploaded_at_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recruiter_verification_documents", x => x.id);
                    table.ForeignKey(
                        name: "fk_rec_verif_doc_request",
                        column: x => x.verification_request_id,
                        principalTable: "recruiter_verification_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_recruiter_verification_documents_verification_request_id",
                table: "recruiter_verification_documents",
                column: "verification_request_id");

            migrationBuilder.CreateIndex(
                name: "idx_rec_verif_recruiter_time",
                table: "recruiter_verification_requests",
                columns: new[] { "recruiter_id", "submitted_at_utc" });

            migrationBuilder.CreateIndex(
                name: "idx_rec_verif_status_time",
                table: "recruiter_verification_requests",
                columns: new[] { "status", "submitted_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_recruiter_verification_requests_reviewed_by_manager_id",
                table: "recruiter_verification_requests",
                column: "reviewed_by_manager_id");

            migrationBuilder.Sql(
                "UPDATE recruiter SET verification_status = 'VERIFIED' WHERE is_verified = 1 AND verification_status = 'UNVERIFIED';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "recruiter_verification_documents");

            migrationBuilder.DropTable(
                name: "recruiter_verification_requests");

            migrationBuilder.DropColumn(
                name: "employer_type",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "verification_status",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "verified_employer_type",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "verified_tax_code",
                table: "recruiter");
        }
    }
}
