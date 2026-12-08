using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.Report.DTOs;

public sealed class ReportDto
{
    public long Id { get; set; }
    public string ReporterId { get; set; } = string.Empty;
    public string? ReporterName { get; set; }
    public string? ReporterEmail { get; set; }
    public ReportTargetType TargetType { get; set; }
    public string TargetId { get; set; } = string.Empty;
    public string? TargetTitle { get; set; }
    public string Reason { get; set; } = string.Empty;
    public IReadOnlyList<string> EvidenceImageUrls { get; set; } = Array.Empty<string>();
    public ReportStatus Status { get; set; } = ReportStatus.Pending;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? ResolutionAction { get; set; }
    public string? ResolutionNote { get; set; }
    public string? ResolvedBy { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public ReportApplicationDetailDto? ApplicationDetail { get; set; }
    public ReportReviewDetailDto? ReviewDetail { get; set; }
}

public sealed class ReportReviewDetailDto
{
    public long ReviewId { get; set; }
    public long ApplicationId { get; set; }
    public long JobId { get; set; }
    public string JobTitle { get; set; } = string.Empty;
    public JobType JobType { get; set; }
    public bool IsRemote { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public bool IsHidden { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string RecruiterId { get; set; } = string.Empty;
    public string? RecruiterName { get; set; }
    public string? CompanyName { get; set; }
    public string JobSeekerId { get; set; } = string.Empty;
    public string? JobSeekerName { get; set; }
}

public sealed class ReportApplicationDetailDto
{
    public long ApplicationId { get; set; }
    public long JobId { get; set; }
    public string JobTitle { get; set; } = string.Empty;
    public string? JobAddress { get; set; }
    public string? RecruiterCompanyName { get; set; }
    public string ApplicationStatus { get; set; } = string.Empty;
    public string? StatusReason { get; set; }
    public DateTime AppliedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? ShiftSummary { get; set; }
    public string? CoverLetter { get; set; }
    public bool HasCv { get; set; }
    public string? CvAccessUrl { get; set; }
    public string? CvFileName { get; set; }

    [JsonIgnore]
    public string? CvStorageReference { get; set; }

    public string CandidateId { get; set; } = string.Empty;
    public string CandidateName { get; set; } = string.Empty;
    public string? CandidateEmail { get; set; }
    public string? CandidatePhone { get; set; }
    public string? CandidateAvatarUrl { get; set; }
    public string CandidateAccountStatus { get; set; } = string.Empty;
    public string? CandidateAddress { get; set; }
    public string? SelfIntroduction { get; set; }
    public IReadOnlyList<string> Skills { get; set; } = Array.Empty<string>();
    public int CompletedJobsCount { get; set; }
    public int NoShowCount { get; set; }
    public int RelatedReportsCount { get; set; }
    public IReadOnlyList<ReportApplicationHistoryDto> StatusHistories { get; set; } = Array.Empty<ReportApplicationHistoryDto>();
}

public sealed class ReportApplicationHistoryDto
{
    public string? OldStatus { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public string? ReasonCode { get; set; }
    public string? Details { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
