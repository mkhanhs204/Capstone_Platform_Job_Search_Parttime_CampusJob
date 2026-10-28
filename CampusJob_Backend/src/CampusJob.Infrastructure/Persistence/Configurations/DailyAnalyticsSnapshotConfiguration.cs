using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusJob.Infrastructure.Persistence.Configurations;

public sealed class DailyAnalyticsSnapshotConfiguration : IEntityTypeConfiguration<DailyAnalyticsSnapshot>
{
    public void Configure(EntityTypeBuilder<DailyAnalyticsSnapshot> builder)
    {
        builder.ToTable("daily_analytics_snapshots");
        builder.HasKey(row => row.StatsDate);
        builder.Property(row => row.StatsDate).HasColumnName("stats_date").HasColumnType("date").ValueGeneratedNever();
        builder.Property(row => row.JobsCreated).HasColumnName("jobs_created").HasColumnType("bigint").IsRequired();
        builder.Property(row => row.ReportsCreated).HasColumnName("reports_created").HasColumnType("bigint").IsRequired();
        builder.Property(row => row.CalculatedAtUtc).HasColumnName("calculated_at_utc").HasColumnType("datetime(6)").IsRequired();
    }
}
