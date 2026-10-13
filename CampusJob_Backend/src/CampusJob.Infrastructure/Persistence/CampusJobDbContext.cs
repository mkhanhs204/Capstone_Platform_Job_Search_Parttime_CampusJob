using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence;

public class CampusJobDbContext : DbContext
{
    public CampusJobDbContext(DbContextOptions<CampusJobDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<JobSeeker> JobSeekers => Set<JobSeeker>();
    public DbSet<Recruiter> Recruiters => Set<Recruiter>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<JobTimeSlot> JobTimeSlots => Set<JobTimeSlot>();
    public DbSet<Domain.Entities.Application> Applications => Set<Domain.Entities.Application>();
    public DbSet<JobSeekerSchedule> JobSeekerSchedules => Set<JobSeekerSchedule>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PostingQuota> PostingQuotas => Set<PostingQuota>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampusJobDbContext).Assembly);
    }
}
