using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusJob.Infrastructure.Persistence.Configurations;

public class JobTimeSlotConfiguration : IEntityTypeConfiguration<JobTimeSlot>
{
    public void Configure(EntityTypeBuilder<JobTimeSlot> builder)
    {
        builder.HasKey(s => s.Id);

        builder.OwnsOne(s => s.TimeRange, tr =>
        {
            tr.Property(t => t.StartTime).HasColumnName("StartTime");
            tr.Property(t => t.EndTime).HasColumnName("EndTime");
        });

        builder.HasOne(s => s.Job)
            .WithMany(j => j.TimeSlots)
            .HasForeignKey(s => s.JobId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
