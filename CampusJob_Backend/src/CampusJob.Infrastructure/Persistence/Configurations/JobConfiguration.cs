using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusJob.Infrastructure.Persistence.Configurations;

public class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.HasKey(j => j.Id);

        builder.Property(j => j.Title)
            .IsRequired()
            .HasMaxLength(250);

        builder.Property(j => j.Category)
            .IsRequired()
            .HasMaxLength(100);

        builder.OwnsOne(j => j.Location, loc =>
        {
            loc.Property(l => l.Latitude).HasColumnName("Latitude");
            loc.Property(l => l.Longitude).HasColumnName("Longitude");
        });

        builder.OwnsOne(j => j.SalaryPerHour, sal =>
        {
            sal.Property(s => s.Amount).HasColumnName("SalaryPerHour").HasPrecision(18, 2);
            sal.Property(s => s.Currency).HasColumnName("Currency").HasMaxLength(10);
        });

        builder.HasOne(j => j.Recruiter)
            .WithMany(r => r.Jobs)
            .HasForeignKey(j => j.RecruiterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
