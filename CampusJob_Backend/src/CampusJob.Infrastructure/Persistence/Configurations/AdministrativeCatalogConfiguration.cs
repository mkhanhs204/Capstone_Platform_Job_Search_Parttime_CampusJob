using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusJob.Infrastructure.Persistence.Configurations;

public sealed class AdministrativeCatalogConfiguration :
    IEntityTypeConfiguration<AdminProvince>,
    IEntityTypeConfiguration<AdminWard>,
    IEntityTypeConfiguration<LegacyDistrict>,
    IEntityTypeConfiguration<WardLegacyDistrict>,
    IEntityTypeConfiguration<Campus>
{
    public void Configure(EntityTypeBuilder<AdminProvince> builder)
    {
        builder.ToTable("admin_provinces");
        builder.HasKey(e => e.Code);
        builder.Property(e => e.Code).HasColumnName("code").HasColumnType("varchar(4)").IsRequired().HasMaxLength(4).ValueGeneratedNever();
        builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(120)").IsRequired().HasMaxLength(120);
        builder.Property(e => e.IsMajor).HasColumnName("is_major").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
    }

    public void Configure(EntityTypeBuilder<AdminWard> builder)
    {
        builder.ToTable("admin_wards");
        builder.HasKey(e => e.Code);
        builder.Property(e => e.Code).HasColumnName("code").HasColumnType("varchar(8)").IsRequired().HasMaxLength(8).ValueGeneratedNever();
        builder.Property(e => e.ProvinceCode).HasColumnName("province_code").HasColumnType("varchar(4)").IsRequired().HasMaxLength(4);
        builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
        builder.Property(e => e.BoundaryGeoJson).HasColumnName("boundary_geojson").HasColumnType("json");
        builder.Property(e => e.LabelPoint).HasColumnName("label_point").HasColumnType("point").HasSpatialReferenceSystem(4326);
        builder.HasIndex(e => new { e.ProvinceCode, e.Name }).HasDatabaseName("idx_admin_wards_prov_name");
        builder.HasOne(e => e.Province)
            .WithMany(p => p.Wards)
            .HasForeignKey(e => e.ProvinceCode)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_admin_wards_province");
    }

    public void Configure(EntityTypeBuilder<LegacyDistrict> builder)
    {
        builder.ToTable("legacy_districts");
        builder.HasKey(e => e.Code);
        builder.Property(e => e.Code).HasColumnName("code").HasColumnType("varchar(8)").IsRequired().HasMaxLength(8).ValueGeneratedNever();
        builder.Property(e => e.ProvinceCode).HasColumnName("province_code").HasColumnType("varchar(4)").IsRequired().HasMaxLength(4);
        builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
        builder.Property(e => e.BoundaryGeoJson).HasColumnName("boundary_geojson").HasColumnType("json");
        builder.Property(e => e.LabelPoint).HasColumnName("label_point").HasColumnType("point").HasSpatialReferenceSystem(4326);
        builder.HasIndex(e => new { e.ProvinceCode, e.Name }).HasDatabaseName("idx_legacy_districts_prov_name");
        builder.HasOne(e => e.Province)
            .WithMany(p => p.LegacyDistricts)
            .HasForeignKey(e => e.ProvinceCode)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_legacy_districts_province");
    }

    public void Configure(EntityTypeBuilder<WardLegacyDistrict> builder)
    {
        builder.ToTable("ward_legacy_districts");
        builder.HasKey(e => new { e.WardCode, e.LegacyDistrictCode });
        builder.Property(e => e.WardCode).HasColumnName("ward_code").HasColumnType("varchar(8)").IsRequired().HasMaxLength(8).ValueGeneratedNever();
        builder.Property(e => e.LegacyDistrictCode).HasColumnName("legacy_district_code").HasColumnType("varchar(8)").IsRequired().HasMaxLength(8).ValueGeneratedNever();
        builder.Property(e => e.IsPrimary).HasColumnName("is_primary").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(false);
        builder.HasIndex(e => e.LegacyDistrictCode).HasDatabaseName("idx_wld_legacy_district");
        builder.HasOne(e => e.Ward)
            .WithMany(w => w.LegacyDistrictMappings)
            .HasForeignKey(e => e.WardCode)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_wld_ward");
        builder.HasOne(e => e.LegacyDistrict)
            .WithMany(d => d.WardMappings)
            .HasForeignKey(e => e.LegacyDistrictCode)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_wld_legacy_district");
    }

    public void Configure(EntityTypeBuilder<Campus> builder)
    {
        builder.ToTable("campuses");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        builder.Property(e => e.Code).HasColumnName("code").HasColumnType("varchar(40)").IsRequired().HasMaxLength(40);
        builder.Property(e => e.UniversityName).HasColumnName("university_name").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(e => e.CampusName).HasColumnName("campus_name").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(e => e.ShortLabel).HasColumnName("short_label").HasColumnType("varchar(120)").IsRequired().HasMaxLength(120);
        builder.Property(e => e.Address).HasColumnName("address").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
        builder.Property(e => e.ProvinceCode).HasColumnName("province_code").HasColumnType("varchar(4)").IsRequired().HasMaxLength(4);
        builder.Property(e => e.WardCode).HasColumnName("ward_code").HasColumnType("varchar(8)").HasMaxLength(8);
        builder.Property(e => e.LegacyDistrictCode).HasColumnName("legacy_district_code").HasColumnType("varchar(8)").HasMaxLength(8);
        builder.Property(e => e.Location).HasColumnName("location").HasColumnType("point").IsRequired().HasSpatialReferenceSystem(4326);
        builder.Property(e => e.IsActive).HasColumnName("is_active").HasColumnType("tinyint(1)").IsRequired().HasDefaultValue(true);
        builder.HasIndex(e => e.Code).IsUnique().HasDatabaseName("uq_campuses_code");
        builder.HasIndex(e => e.Location).IsSpatial().HasDatabaseName("idx_campuses_location");
        builder.HasIndex(e => new { e.ProvinceCode, e.IsActive }).HasDatabaseName("idx_campuses_prov_active");
        builder.HasOne(e => e.Province)
            .WithMany(p => p.Campuses)
            .HasForeignKey(e => e.ProvinceCode)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_campuses_province");
    }
}
