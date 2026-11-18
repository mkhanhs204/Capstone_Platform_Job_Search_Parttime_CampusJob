using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class RecruiterVerificationRepository(CampusJobDbContext dbContext) : IRecruiterVerificationRepository
{
    public async Task<bool> HasPendingRequestAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await dbContext.RecruiterVerificationRequests
            .AsNoTracking()
            .AnyAsync(r => r.RecruiterId == recruiterId && r.Status == RecruiterVerificationStatus.PendingReview, cancellationToken);
    }

    public async Task<RecruiterVerificationRequest?> GetLatestByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await dbContext.RecruiterVerificationRequests
            .AsNoTracking()
            .Include(r => r.Recruiter).ThenInclude(rec => rec.User)
            .Include(r => r.Documents)
            .Where(r => r.RecruiterId == recruiterId)
            .OrderByDescending(r => r.SubmittedAtUtc)
            .ThenByDescending(r => r.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RecruiterVerificationRequest>> GetHistoryByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await dbContext.RecruiterVerificationRequests
            .AsNoTracking()
            .Include(r => r.Recruiter).ThenInclude(rec => rec.User)
            .Include(r => r.Documents)
            .Where(r => r.RecruiterId == recruiterId)
            .OrderByDescending(r => r.SubmittedAtUtc)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<RecruiterVerificationRequest?> GetByIdWithDetailsAsync(long requestId, CancellationToken cancellationToken = default)
    {
        return await dbContext.RecruiterVerificationRequests
            .Include(r => r.Recruiter).ThenInclude(rec => rec.User)
            .Include(r => r.Documents)
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);
    }

    public async Task<RecruiterVerificationDocument?> GetDocumentWithRequestAsync(long documentId, CancellationToken cancellationToken = default)
    {
        return await dbContext.RecruiterVerificationDocuments
            .AsNoTracking()
            .Include(d => d.VerificationRequest)
            .FirstOrDefaultAsync(d => d.Id == documentId, cancellationToken);
    }

    public async Task AddRequestAsync(RecruiterVerificationRequest request, CancellationToken cancellationToken = default)
    {
        await dbContext.RecruiterVerificationRequests.AddAsync(request, cancellationToken);
    }

    public async Task<PaginatedResult<RecruiterVerificationRequest>> GetModerationQueueAsync(
        RecruiterVerificationStatus? status,
        RecruiterEmployerType? employerType,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.RecruiterVerificationRequests
            .AsNoTracking()
            .Include(r => r.Recruiter).ThenInclude(rec => rec.User)
            .Include(r => r.Documents)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        if (employerType.HasValue)
            query = query.Where(r => r.EmployerType == employerType.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r =>
                r.ContactPersonName.Contains(term) ||
                r.ContactPhone.Contains(term) ||
                r.ContactEmail.Contains(term) ||
                (r.Recruiter != null && r.Recruiter.CompanyName.Contains(term)) ||
                (r.StoreName != null && r.StoreName.Contains(term)) ||
                (r.LegalCompanyName != null && r.LegalCompanyName.Contains(term)) ||
                (r.EnterpriseTaxCode != null && r.EnterpriseTaxCode.Contains(term)) ||
                (r.HouseholdTaxCode != null && r.HouseholdTaxCode.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(r => r.Status == RecruiterVerificationStatus.PendingReview ? 0 : 1)
            .ThenByDescending(r => r.SubmittedAtUtc)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PaginatedResult<RecruiterVerificationRequest>(items, total, page, pageSize);
    }

    public async Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default)
    {
        await dbContext.ModerationActions.AddAsync(action, cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetOpenJobsByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await dbContext.Jobs
            .Where(j => j.RecruiterId == recruiterId && j.Status == JobStatus.Open && !j.IsHidden)
            .ToListAsync(cancellationToken);
    }
}
