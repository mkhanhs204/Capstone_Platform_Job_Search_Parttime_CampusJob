using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobLocationSourceAndAdminCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "area_resolved_by",
                table: "jobs",
                type: "enum('UNRESOLVED','POLYGON','REVERSE_GEOCODE','TEXT_MATCH','MANUAL')",
                nullable: false,
                defaultValue: "UNRESOLVED")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "legacy_district_code",
                table: "jobs",
                type: "varchar(8)",
                maxLength: 8,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "location_confirmed_at_utc",
                table: "jobs",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "location_source",
                table: "jobs",
                type: "enum('LEGACY_UNVERIFIED','RECRUITER_CONFIRMED_PIN','GEOCODED_ADDRESS','FALLBACK_COORDINATE')",
                nullable: false,
                defaultValue: "LEGACY_UNVERIFIED")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "province_code",
                table: "jobs",
                type: "varchar(4)",
                maxLength: 4,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ward_code",
                table: "jobs",
                type: "varchar(8)",
                maxLength: 8,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "admin_provinces",
                columns: table => new
                {
                    code = table.Column<string>(type: "varchar(4)", maxLength: 4, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    name = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    is_major = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admin_provinces", x => x.code);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "admin_wards",
                columns: table => new
                {
                    code = table.Column<string>(type: "varchar(8)", maxLength: 8, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    province_code = table.Column<string>(type: "varchar(4)", maxLength: 4, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    boundary_geojson = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    label_point = table.Column<Point>(type: "point", nullable: true)
                        .Annotation("MySql:SpatialReferenceSystemId", 4326)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admin_wards", x => x.code);
                    table.ForeignKey(
                        name: "fk_admin_wards_province",
                        column: x => x.province_code,
                        principalTable: "admin_provinces",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "campuses",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    code = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    university_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    campus_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    short_label = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    address = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    province_code = table.Column<string>(type: "varchar(4)", maxLength: 4, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ward_code = table.Column<string>(type: "varchar(8)", maxLength: 8, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    legacy_district_code = table.Column<string>(type: "varchar(8)", maxLength: 8, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    location = table.Column<Point>(type: "point", nullable: false)
                        .Annotation("MySql:SpatialReferenceSystemId", 4326),
                    is_active = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_campuses", x => x.id);
                    table.ForeignKey(
                        name: "fk_campuses_province",
                        column: x => x.province_code,
                        principalTable: "admin_provinces",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "legacy_districts",
                columns: table => new
                {
                    code = table.Column<string>(type: "varchar(8)", maxLength: 8, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    province_code = table.Column<string>(type: "varchar(4)", maxLength: 4, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    boundary_geojson = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    label_point = table.Column<Point>(type: "point", nullable: true)
                        .Annotation("MySql:SpatialReferenceSystemId", 4326)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_districts", x => x.code);
                    table.ForeignKey(
                        name: "fk_legacy_districts_province",
                        column: x => x.province_code,
                        principalTable: "admin_provinces",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ward_legacy_districts",
                columns: table => new
                {
                    ward_code = table.Column<string>(type: "varchar(8)", maxLength: 8, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    legacy_district_code = table.Column<string>(type: "varchar(8)", maxLength: 8, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    is_primary = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ward_legacy_districts", x => new { x.ward_code, x.legacy_district_code });
                    table.ForeignKey(
                        name: "fk_wld_legacy_district",
                        column: x => x.legacy_district_code,
                        principalTable: "legacy_districts",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_wld_ward",
                        column: x => x.ward_code,
                        principalTable: "admin_wards",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "idx_jobs_legacy_district_code",
                table: "jobs",
                column: "legacy_district_code");

            migrationBuilder.CreateIndex(
                name: "idx_jobs_location_source",
                table: "jobs",
                column: "location_source");

            migrationBuilder.CreateIndex(
                name: "idx_jobs_province_code",
                table: "jobs",
                column: "province_code");

            migrationBuilder.CreateIndex(
                name: "idx_jobs_ward_code",
                table: "jobs",
                column: "ward_code");

            migrationBuilder.CreateIndex(
                name: "idx_admin_wards_prov_name",
                table: "admin_wards",
                columns: new[] { "province_code", "name" });

            migrationBuilder.CreateIndex(
                name: "idx_campuses_location",
                table: "campuses",
                column: "location")
                .Annotation("MySql:SpatialIndex", true);

            migrationBuilder.CreateIndex(
                name: "idx_campuses_prov_active",
                table: "campuses",
                columns: new[] { "province_code", "is_active" });

            migrationBuilder.CreateIndex(
                name: "uq_campuses_code",
                table: "campuses",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_legacy_districts_prov_name",
                table: "legacy_districts",
                columns: new[] { "province_code", "name" });

            migrationBuilder.CreateIndex(
                name: "idx_wld_legacy_district",
                table: "ward_legacy_districts",
                column: "legacy_district_code");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "campuses");

            migrationBuilder.DropTable(
                name: "ward_legacy_districts");

            migrationBuilder.DropTable(
                name: "legacy_districts");

            migrationBuilder.DropTable(
                name: "admin_wards");

            migrationBuilder.DropTable(
                name: "admin_provinces");

            migrationBuilder.DropIndex(
                name: "idx_jobs_legacy_district_code",
                table: "jobs");

            migrationBuilder.DropIndex(
                name: "idx_jobs_location_source",
                table: "jobs");

            migrationBuilder.DropIndex(
                name: "idx_jobs_province_code",
                table: "jobs");

            migrationBuilder.DropIndex(
                name: "idx_jobs_ward_code",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "area_resolved_by",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "legacy_district_code",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "location_confirmed_at_utc",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "location_source",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "province_code",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "ward_code",
                table: "jobs");
        }
    }
}
