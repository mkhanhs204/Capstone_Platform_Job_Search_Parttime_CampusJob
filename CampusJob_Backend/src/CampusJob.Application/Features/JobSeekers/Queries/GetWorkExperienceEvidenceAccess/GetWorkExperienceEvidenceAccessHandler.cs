using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetWorkExperienceEvidenceAccess;

public sealed record GetWorkExperienceEvidenceAccessQuery(long WorkExperienceId, long EvidenceId);
public sealed record GetCandidateWorkExperienceEvidenceAccessQuery(long JobId, long ApplicationId, long WorkExperienceId, long EvidenceId);
public sealed record WorkExperienceEvidenceAccessDto(string AccessUrl, DateTime ExpiresAtUtc);

public sealed class GetWorkExperienceEvidenceAccessHandler(ICurrentUser currentUser, IJobSeekerWorkExperienceRepository experiences,
    IWorkExperienceEvidenceStorage storage, IJobRepository jobs, IApplicationRepository applications)
{
    public Task<Result<WorkExperienceEvidenceAccessDto>> HandleAsync(GetWorkExperienceEvidenceAccessQuery query, CancellationToken token = default) =>
        AccessAsync(RequireIdentity(), query.WorkExperienceId, query.EvidenceId, token);

    public async Task<Result<WorkExperienceEvidenceAccessDto>> HandleRecruiterAsync(GetCandidateWorkExperienceEvidenceAccessQuery query, CancellationToken token = default)
    {
        var actor = RequireIdentity();
        var job = await jobs.GetByIdAsync(query.JobId, token) ?? throw new AppException(ErrorCode.JobNotFound);
        if (!string.Equals(job.RecruiterId, actor, StringComparison.Ordinal)) throw new AppException(ErrorCode.JobForbidden);
        var application = await applications.GetCandidateApplicationDetailAsync(query.JobId, query.ApplicationId, token);
        if (application is null || application.Id != query.ApplicationId || application.JobId != query.JobId)
            throw new AppException(ErrorCode.ApplicationNotFound);
        // Application-related access is allowed for its owning recruiter even when the profile is hidden.
        return await AccessAsync(application.JobSeekerId, query.WorkExperienceId, query.EvidenceId, token);
    }
    private async Task<Result<WorkExperienceEvidenceAccessDto>> AccessAsync(string owner, long experienceId, long evidenceId, CancellationToken token)
    {
        var experience = await experiences.GetOwnedAsync(owner, experienceId, false, token)
            ?? throw new AppException(ErrorCode.WorkExperienceNotFound);
        var item = experience.Evidence.SingleOrDefault(e => e.Id == evidenceId)
            ?? throw new AppException(ErrorCode.WorkExperienceEvidenceNotFound);
        if (TryResolveSeedDemoAccess(item.StorageReference) is { } demoUrl)
        {
            return Result<WorkExperienceEvidenceAccessDto>.Success(new(demoUrl, DateTime.UtcNow.AddHours(1)));
        }
        var access = await storage.CreateReadAccessAsync(item.StorageReference, owner, experienceId, token);
        return Result<WorkExperienceEvidenceAccessDto>.Success(new(access.Url, access.ExpiresAtUtc));
    }

    private static string? TryResolveSeedDemoAccess(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference)) return null;
        if (reference.StartsWith("https://images.unsplash.com/", StringComparison.Ordinal))
            return reference;
        if (!reference.StartsWith("campusjob/evidence/", StringComparison.Ordinal))
            return null;
        return reference switch
        {
            "campusjob/evidence/evidence_exp1_cert.jpg" => "https://images.unsplash.com/photo-1501339847302-ac426a4a7cbb?auto=format&fit=crop&w=1000&q=80",
            "campusjob/evidence/evidence_exp2_contract.pdf" or "campusjob/evidence/evidence_exp2_contract.jpg" => "https://images.unsplash.com/photo-1554118811-1e0d58224f24?auto=format&fit=crop&w=1000&q=80",
            "campusjob/evidence/evidence_exp3_feedback.png" => "https://images.unsplash.com/photo-1434030216411-0b793f4b4173?auto=format&fit=crop&w=1000&q=80",
            "campusjob/evidence/evidence_exp4_internship.pdf" or "campusjob/evidence/evidence_exp4_internship.jpg" => "https://images.unsplash.com/photo-1454165804606-c3d57bc86b40?auto=format&fit=crop&w=1000&q=80",
            "campusjob/evidence/evidence_exp5_circlek.jpg" => "https://images.unsplash.com/photo-1556740758-90de374c12ad?auto=format&fit=crop&w=1000&q=80",
            _ => "https://images.unsplash.com/photo-1521737604893-d14cc237f11d?auto=format&fit=crop&w=1000&q=80"
        };
    }
    private string RequireIdentity() => currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(currentUser.UserId)
        ? currentUser.UserId : throw new AppException(ErrorCode.AuthenticationRequired);
}
