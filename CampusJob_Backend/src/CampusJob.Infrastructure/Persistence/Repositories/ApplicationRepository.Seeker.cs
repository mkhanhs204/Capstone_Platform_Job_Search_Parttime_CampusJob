using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using Microsoft.EntityFrameworkCore.Storage;

namespace CampusJob.Infrastructure.Persistence.Repositories;

// Queries reserved for seeker application and offer commands. Legacy callers keep their existing entrypoints.
public partial class ApplicationRepository
{
    public async Task<OfferMutationSnapshot> GetSeekerOfferMutationSnapshotAsync(string owner, long selectedId,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel != System.Data.IsolationLevel.ReadCommitted)
            throw new InvalidOperationException("Offer mutation reads require a READ COMMITTED transaction.");
        try
        {
            var parents = await _dbContext.JobSeekers.FromSqlInterpolated($"SELECT * FROM jobseeker WHERE id = {owner} FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken);
            if (parents.Count == 0) return new([], [], []);
            // All compliant writers lock the owner first. Lock parent jobs in a global order
            // before their child schedules: this also serializes project seats across seekers.
            var targets = await _dbContext.Applications.AsNoTracking().Where(item => item.JobSeekerId == owner &&
                (item.Id == selectedId || item.Status == ApplicationStatus.Pending || item.Status == ApplicationStatus.Offered || item.Status == ApplicationStatus.Confirmed))
                .Select(item => new { item.JobId, item.JobTimeSlotId, item.JobRecurringShiftId }).ToArrayAsync(cancellationToken);
            var jobs = new Dictionary<long, Job>();
            foreach (var id in targets.Select(item => item.JobId).Distinct().OrderBy(id => id))
            {
                var rows = await _dbContext.Jobs.FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {id} FOR UPDATE")
                    .AsNoTracking().ToListAsync(cancellationToken);
                if (rows.Count == 0) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.OfferTermsInvalid);
                var job = Refresh(rows[0]);
                await _dbContext.Entry(job).Reference(item => item.Recruiter).LoadAsync(cancellationToken);
                jobs.Add(id, job);
            }
            var slotIds = targets.Where(item => item.JobTimeSlotId.HasValue).Select(item => item.JobTimeSlotId!.Value)
                .Distinct().OrderBy(id => id).ToArray();
            var recurringIds = targets.Where(item => item.JobRecurringShiftId.HasValue).Select(item => item.JobRecurringShiftId!.Value)
                .Distinct().OrderBy(id => id).ToArray();
            var projectIds = targets.Where(item => !item.JobTimeSlotId.HasValue && !item.JobRecurringShiftId.HasValue)
                .Select(item => item.JobId).Distinct().ToArray();
            var shifts = new List<JobTimeSlot>();
            foreach (var id in slotIds)
            {
                var rows = await _dbContext.JobTimeSlots.FromSqlInterpolated($"SELECT * FROM job_time_slots WHERE id = {id} FOR UPDATE")
                    .AsNoTracking().ToListAsync(cancellationToken);
                if (rows.Count > 0) shifts.Add(Refresh(rows[0]));
            }
            var recurring = new List<JobRecurringShift>();
            foreach (var id in recurringIds)
            {
                var rows = await _dbContext.JobRecurringShifts.FromSqlInterpolated($"SELECT * FROM job_recurring_shifts WHERE id = {id} FOR UPDATE")
                    .AsNoTracking().ToListAsync(cancellationToken);
                if (rows.Count > 0) recurring.Add(Refresh(rows[0]));
            }
            var ownRows = await _dbContext.Applications.FromSqlInterpolated($"SELECT * FROM applications WHERE jobseeker_id = {owner} AND (id = {selectedId} OR status IN ('PENDING','OFFERED','CONFIRMED')) ORDER BY id FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken);
            var own = ownRows.Select(Refresh).ToArray();
            void BindTarget(Domain.Entities.Application item)
            {
                if (!jobs.TryGetValue(item.JobId, out var job) ||
                    !CampusJob.Domain.Rules.ApplicationTargetRules.IsValid(job.JobType, item.JobId, item.JobTimeSlotId, item.JobRecurringShiftId))
                    throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.OfferTermsInvalid);
                item.Job = job;
                item.JobTimeSlot = item.JobTimeSlotId.HasValue ? shifts.SingleOrDefault(shift => shift.Id == item.JobTimeSlotId && shift.JobId == item.JobId) : null;
                item.JobRecurringShift = item.JobRecurringShiftId.HasValue ? recurring.SingleOrDefault(shift => shift.Id == item.JobRecurringShiftId && shift.JobId == item.JobId) : null;
                if (item.JobTimeSlotId.HasValue && item.JobTimeSlot is null || item.JobRecurringShiftId.HasValue && item.JobRecurringShift is null)
                    throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.OfferTermsInvalid);
            }
            foreach (var item in own) BindTarget(item);
            var reservations = await _dbContext.Applications.AsNoTracking().Where(item =>
                (item.JobTimeSlotId.HasValue && slotIds.Contains(item.JobTimeSlotId.Value) ||
                 item.JobRecurringShiftId.HasValue && recurringIds.Contains(item.JobRecurringShiftId.Value) ||
                 projectIds.Contains(item.JobId) && !item.JobTimeSlotId.HasValue && !item.JobRecurringShiftId.HasValue) &&
                (item.Status == ApplicationStatus.Offered || item.Status == ApplicationStatus.Confirmed || item.Status == ApplicationStatus.Completed))
                .ToListAsync(cancellationToken);
            foreach (var item in reservations) BindTarget(item);
            return new(own, shifts, reservations, recurring, jobs.Values.ToArray());
        }
        catch (Exception error) when (MySqlErrors.GetNumber(error) is MySqlErrors.LockWaitTimeout or MySqlErrors.Deadlock)
        { throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.ApplicationConcurrencyConflict); }
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetSeekerApplicationsAsync(string seekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications.AsNoTracking()
            .Include(a => a.Job).ThenInclude(j => j.Recruiter)
            .Include(a => a.JobRecurringShift)
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Job)
                    .ThenInclude(j => j.Recruiter)
            .Where(a => a.JobSeekerId == seekerId)
            .OrderByDescending(a => a.AppliedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<Job?> GetForApplicationUpdateAsync(long id, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null) throw new InvalidOperationException("Application target reads require a transaction.");
        var rows = await _dbContext.Jobs.FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {id} FOR UPDATE").AsTracking().ToListAsync(cancellationToken);
        var job = rows.SingleOrDefault();
        if (job is null) return null;
        await _dbContext.Entry(job).ReloadAsync(cancellationToken);
        await _dbContext.Entry(job).Collection(j => j.JobTimeSlots).Query().Include(s => s.Applications).LoadAsync(cancellationToken);
        // The shift may have been tracked before waiting for the job lock. Refresh its scalars.
        foreach (var shift in job.JobTimeSlots)
            await _dbContext.Entry(shift).ReloadAsync(cancellationToken);
        await _dbContext.Entry(job).Collection(j => j.RecurringShifts).Query().Include(s => s.Applications).LoadAsync(cancellationToken);
        await _dbContext.Entry(job).Collection(j => j.Applications).LoadAsync(cancellationToken);
        await _dbContext.Entry(job).Collection(j => j.JobCandidateCriteria).LoadAsync(cancellationToken);
        return job;
    }
}
