using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Moderation.Commands.ModerationJobContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Application.Features.Moderation.Queries.GetHistoryJobs;
using CampusJob.Application.Features.Moderation.Queries.GetPendingJobs;
using CampusJob.Application.Features.Recruiters.Verification.Commands.ReviewRecruiterVerification;
using CampusJob.Application.Features.Recruiters.Verification.Queries.GetRecruiterVerificationDocumentAccess;
using CampusJob.Application.Features.Recruiters.Verification.Queries.GetRecruiterVerifications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using CampusJob.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.API.Controllers;

public sealed record ModerateJobDecisionRequest(
    string Decision,
    string? Note = null
);

public sealed record ReviewRecruiterVerificationRequest(
    string Decision,
    string? ReviewNotes = null,
    string? RejectionReason = null,
    Guid? ExpectedVersion = null
);

public sealed record ModerationJobTimeSlotDto(
    long Id,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    int Vacancies
);

public sealed class ModerationJobListItemDto
{
    public JobType JobType { get; init; }
    public bool IsRemote { get; init; }
    public DateTime? Deadline { get; init; }
    public int Vacancies { get; init; }
    public string? CoverImageUrl { get; init; }
    public IReadOnlyList<ModerationRecurringShiftDto> RecurringShifts { get; init; } = [];
    public IReadOnlyList<ModerationJobTimeSlotDto> TimeSlots { get; init; } = [];
    public long Id { get; init; }
    public string Key => $"job_{Id}";
    public string Title { get; init; } = string.Empty;
    public string RecruiterId { get; init; } = string.Empty;
    public string CompanyName { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public decimal? Salary { get; init; }
    public string SalaryType { get; init; } = "HOURLY";
    public string? SalaryDisplay { get; init; }
    public string Description { get; init; } = string.Empty;
    public string? Requirements { get; init; }
    public string Status { get; init; } = string.Empty;
    public bool IsHidden { get; init; }
    public string ManagerModerationStatus { get; init; } = string.Empty;
    public string AiModerationStatus { get; init; } = string.Empty;
    public decimal? AiConfidenceScore { get; init; }
    public string? AiModerationResultJson { get; init; }
    public string? ModerationReason { get; init; }
    public string? ViolationEvidence { get; init; }
    public Guid Version { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime? ExpiredAtUtc { get; init; }
    public string? ModNote { get; init; }
}

[ApiController]
[Authorize(Policy = "ManagerOrAdmin")]
[Route("api/moderation")]
public class ModerationController : ControllerBase
{
    private readonly ModerationJobContentHandler _moderationJobContentHandler;
    private readonly GetPendingJobsHandler _pendingJobsHandler;
    private readonly GetHistoryJobsHandler _historyJobsHandler;
    private readonly CampusJobDbContext _context;
    private readonly IModerationNotificationService? _moderationNotificationService;
    public ModerationController(
        ModerationJobContentHandler moderationJobContentHandler,
        GetPendingJobsHandler pendingJobsHandler,
        GetHistoryJobsHandler getHistoryJobsHandler,
        CampusJobDbContext context,
        IModerationNotificationService? moderationNotificationService = null)
    {
        _moderationJobContentHandler = moderationJobContentHandler;
        _pendingJobsHandler = pendingJobsHandler;
        _historyJobsHandler = getHistoryJobsHandler;
        _context = context;
        _moderationNotificationService = moderationNotificationService;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
      ?? User.FindFirstValue("sub")
      ?? User.FindFirstValue("userId")
      ?? User.FindFirstValue("id")
      ?? "usr-mgr-01";

    private bool CanManage => User.IsInRole("ADMIN") || User.IsInRole("MANAGER");

    /// <summary>
    /// Lấy danh sách tin tuyển dụng kiểm duyệt trực tiếp từ database với bộ lọc trạng thái và tìm kiếm.
    /// </summary>
    [HttpGet("jobs")]
    [Authorize]
    public async Task<IActionResult> GetJobs(
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var nonDraftJobs = _context.Jobs.Where(j => j.Status != JobStatus.Draft);

        var baseQuery = nonDraftJobs
            .AsNoTracking()
            .Include(j => j.Recruiter)
            .Include(j => j.Category)
            .Include(j => j.RecurringShifts)
            .Include(j => j.JobTimeSlots);

        // Tính toán thống kê số lượng theo từng trạng thái kiểm duyệt (loại bỏ bản nháp DRAFT)
        var pendingCount = await nonDraftJobs.CountAsync(j => j.ManagerModerationStatus == JobManagerModerationStatus.Pending, cancellationToken);
        var approvedCount = await nonDraftJobs.CountAsync(j => j.ManagerModerationStatus == JobManagerModerationStatus.Approved, cancellationToken);
        var changesCount = await nonDraftJobs.CountAsync(j => j.ManagerModerationStatus == JobManagerModerationStatus.ChangesRequested, cancellationToken);
        var rejectedCount = await nonDraftJobs.CountAsync(j => j.ManagerModerationStatus == JobManagerModerationStatus.Rejected, cancellationToken);
        var allCount = await nonDraftJobs.CountAsync(cancellationToken);

        IQueryable<Job> query = baseQuery;

        // Lọc theo trạng thái kiểm duyệt (Mặc định: PENDING nếu truyền PENDING)
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normStatus = status.Trim().ToUpperInvariant();
            if (normStatus == "PENDING")
            {
                query = query.Where(j => j.ManagerModerationStatus == JobManagerModerationStatus.Pending);
            }
            else if (normStatus == "APPROVED")
            {
                query = query.Where(j => j.ManagerModerationStatus == JobManagerModerationStatus.Approved);
            }
            else if (normStatus == "CHANGES_REQUESTED" || normStatus == "CHANGES")
            {
                query = query.Where(j => j.ManagerModerationStatus == JobManagerModerationStatus.ChangesRequested);
            }
            else if (normStatus == "REJECTED")
            {
                query = query.Where(j => j.ManagerModerationStatus == JobManagerModerationStatus.Rejected);
            }
        }

        // Tìm kiếm theo từ khóa
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(j =>
                j.Title.Contains(term) ||
                (j.Recruiter != null && j.Recruiter.CompanyName.Contains(term)) ||
                (j.Category != null && j.Category.Name.Contains(term)) ||
                j.Description.Contains(term) ||
                j.Address.Contains(term));
        }

        var effectiveLimit = Math.Clamp(limit, 1, 100);
        var isPendingQueue = !string.IsNullOrWhiteSpace(status)
            && status.Trim().Equals("PENDING", StringComparison.OrdinalIgnoreCase);

        var jobsQuery = isPendingQueue
            ? query.OrderBy(j => j.CreatedAtUtc).ThenBy(j => j.Id)
            : query.OrderByDescending(j => j.CreatedAtUtc).ThenByDescending(j => j.Id);

        var jobs = await jobsQuery
            .Take(effectiveLimit)
            .ToListAsync(cancellationToken);

        // Lấy lịch sử ghi chú kiểm duyệt gần nhất cho các job này
        var jobIdsStr = jobs.Select(j => j.Id.ToString(CultureInfo.InvariantCulture)).ToList();
        var latestActions = await _context.ModerationActions
            .AsNoTracking()
            .Where(a => a.ContentType == ModerationActionContentType.Job && jobIdsStr.Contains(a.TargetId))
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var actionNotes = latestActions
            .GroupBy(a => a.TargetId)
            .ToDictionary(g => g.Key, g => g.FirstOrDefault()?.Reason);

        var items = jobs.Select(j =>
        {
            string? reason = null;
            string? evidence = null;
            if (!string.IsNullOrWhiteSpace(j.AiModerationResultJson))
            {
                try
                {
                    using var doc = JsonDocument.Parse(j.AiModerationResultJson);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("reason", out var rEl)) reason = rEl.GetString();
                    else if (root.TryGetProperty("Reason", out var rEl2)) reason = rEl2.GetString();

                    if (root.TryGetProperty("flaggedKeywords", out var fkEl) && fkEl.ValueKind == JsonValueKind.Array)
                    {
                        var words = fkEl.EnumerateArray().Select(w => w.GetString()).Where(w => !string.IsNullOrEmpty(w));
                        evidence = string.Join(", ", words);
                    }
                    else if (root.TryGetProperty("FlaggedKeywords", out var fkEl2) && fkEl2.ValueKind == JsonValueKind.Array)
                    {
                        var words = fkEl2.EnumerateArray().Select(w => w.GetString()).Where(w => !string.IsNullOrEmpty(w));
                        evidence = string.Join(", ", words);
                    }
                }
                catch
                {
                    // Ignore JSON parsing errors
                }
            }

            var note = actionNotes.TryGetValue(j.Id.ToString(CultureInfo.InvariantCulture), out var n) ? n : null;

            // Định dạng mức lương thân thiện tiếng Việt
            string? salaryDisp = null;
            if (j.Salary.HasValue)
            {
                var sVal = j.Salary.Value;
                var sType = j.SalaryType.ToString().ToUpperInvariant();
                var unit = sType switch
                {
                    "DAILY" => "ngày",
                    "MONTHLY" => "tháng",
                    "PROJECT" => "dự án",
                    "SHIFT" => "ca",
                    _ => "giờ"
                };
                salaryDisp = $"{sVal:N0}đ/{unit}";
            }

            var vacancies = j.JobType == JobType.RecurringParttime
                ? j.RecurringShifts.Sum(r => r.Vacancies)
                : j.JobType == JobType.SpecificShift
                    ? j.JobTimeSlots.Sum(s => s.Vacancies)
                    : j.Vacancies;

            return new ModerationJobListItemDto
            {
                JobType = j.JobType,
                IsRemote = j.IsRemote,
                Deadline = j.Deadline.HasValue ? DateTime.SpecifyKind(j.Deadline.Value, DateTimeKind.Utc) : null,
                Vacancies = vacancies,
                CoverImageUrl = j.CoverImageUrl,
                RecurringShifts = j.RecurringShifts
                    .Select(r => new ModerationRecurringShiftDto(r.Id, r.ShiftName, r.DaysOfWeek, r.StartDate, r.EndDate, r.StartTime, r.EndTime, r.Vacancies))
                    .ToArray(),
                TimeSlots = j.JobTimeSlots
                    .OrderBy(s => s.WorkDate)
                    .ThenBy(s => s.StartTime)
                    .Select(s => new ModerationJobTimeSlotDto(s.Id, s.WorkDate, s.StartTime, s.EndTime, s.Vacancies))
                    .ToArray(),
                Id = j.Id,
                Title = j.Title,
                RecruiterId = j.RecruiterId,
                CompanyName = !string.IsNullOrWhiteSpace(j.Recruiter?.CompanyName) ? j.Recruiter.CompanyName : "Chưa cập nhật tên DN",
                CategoryId = j.CategoryId,
                CategoryName = !string.IsNullOrWhiteSpace(j.Category?.Name) ? j.Category.Name : "Việc làm",
                Address = j.Address,
                Salary = j.Salary,
                SalaryType = j.SalaryType.ToString(),
                SalaryDisplay = salaryDisp,
                Description = j.Description,
                Requirements = j.Requirements,
                Status = j.Status.ToString(),
                IsHidden = j.IsHidden,
                ManagerModerationStatus = j.ManagerModerationStatus.ToString(),
                AiModerationStatus = j.AiModerationStatus.ToString(),
                AiConfidenceScore = j.AiConfidenceScore,
                AiModerationResultJson = j.AiModerationResultJson,
                ModerationReason = reason,
                ViolationEvidence = evidence,
                Version = j.Version,
                CreatedAtUtc = j.CreatedAtUtc,
                ExpiredAtUtc = j.ExpiredAtUtc,
                ModNote = note
            };
        }).ToList();

        return Ok(new
        {
            items,
            counts = new
            {
                all = allCount,
                pending = pendingCount,
                approved = approvedCount,
                changes = changesCount,
                rejected = rejectedCount
            }
        });
    }

    /// <summary>
    /// Xử lý quyết định kiểm duyệt tin tuyển dụng: Phê duyệt, Từ chối hoặc Yêu cầu chỉnh sửa.
    /// Cập nhật trực tiếp trạng thái trong database và lưu vết ModerationAction.
    /// </summary>
    [HttpPatch("jobs/{id:long}/decision")]
    [Authorize]
    public async Task<IActionResult> DecideJob(
        long id,
        [FromBody] ModerateJobDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var job = await _context.Jobs
            .Include(j => j.Recruiter)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications)
            .Include(j => j.RecurringShifts)
                .ThenInclude(r => r.Applications)
            .Include(j => j.Applications)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);

        if (job is null)
        {
            return NotFound(new { message = $"Không tìm thấy tin tuyển dụng #{id}." });
        }

        var dec = (request.Decision ?? "").Trim().ToUpperInvariant();
        var prevStatus = job.ManagerModerationStatus;
        var nowUtc = DateTime.UtcNow;
        var isExpired = job.Status == JobStatus.Expired
            || (job.ExpiredAtUtc.HasValue && job.ExpiredAtUtc.Value <= nowUtc);

        if (job.Status == JobStatus.Draft)
        {
            return BadRequest(new { message = "Không thể kiểm duyệt tin đang ở trạng thái Bản nháp (DRAFT)." });
        }

        ModerationActionAction actionEnum;
        JobManagerModerationStatus newStatus;

        if (dec == "APPROVED" || dec == "APPROVE")
        {
            if (job.Status == JobStatus.Closed)
            {
                return BadRequest(new { message = "Không thể duyệt lại tin tuyển dụng đã đóng (CLOSED)." });
            }

            if (isExpired)
            {
                return BadRequest(new { message = "Không thể duyệt lại tin tuyển dụng đã hết hạn (EXPIRED)." });
            }

            actionEnum = ModerationActionAction.Approve;
            newStatus = JobManagerModerationStatus.Approved;
            job.ManagerModerationStatus = newStatus;

            // Chỉ tự động mở hiển thị nếu tin trước đó bị ẩn do Manager từ chối (REJECTED),
            // giữ nguyên trạng thái ẩn nếu Nhà tuyển dụng chủ động tạm ẩn tin.
            if (prevStatus == JobManagerModerationStatus.Rejected)
            {
                job.IsHidden = false;
            }

            if (job.FeaturedScore <= 0 && JobPublicationRules.IsPublic(job, nowUtc))
            {
                job.FeaturedScore = FeaturedJobScoring.Compute(
                    new FeaturedJobScoringInput(
                        job.Urgent,
                        job.CreatedAtUtc,
                        ValidApplicationCount: 0,
                        SaveCount: 0,
                        ViewCount: job.ViewCount,
                        HasAvailableShift: JobAvailability.Count(job, nowUtc) > 0,
                        RecruiterIsVerified: job.Recruiter?.IsVerified ?? true,
                        ConfirmedReportCount: 0,
                        PendingReportCount: 0),
                    nowUtc,
                    new FeaturedJobScoringWeights());
                job.FeaturedScoreUpdatedAtUtc = nowUtc;
            }
        }
        else if (dec == "REJECTED" || dec == "REJECT")
        {
            actionEnum = ModerationActionAction.Reject;
            newStatus = JobManagerModerationStatus.Rejected;
            job.ManagerModerationStatus = newStatus;
            job.IsHidden = true;
        }
        else if (dec == "CHANGES_REQUESTED" || dec == "CHANGES")
        {
            if (job.Status == JobStatus.Closed || isExpired)
            {
                return BadRequest(new { message = "Không thể yêu cầu chỉnh sửa đối với tin đã đóng hoặc đã hết hạn." });
            }

            actionEnum = ModerationActionAction.Reject; // ghi vết phản hồi yêu cầu sửa
            newStatus = JobManagerModerationStatus.ChangesRequested;
            job.ManagerModerationStatus = newStatus;
        }
        else
        {
            return BadRequest(new { message = $"Quyết định '{request.Decision}' không hợp lệ. Hỗ trợ: APPROVED, REJECTED, CHANGES_REQUESTED." });
        }

        job.Version = Guid.NewGuid();

        var modAction = new ModerationAction
        {
            ModeratorId = CurrentUserId,
            ReportId = null,
            ContentType = ModerationActionContentType.Job,
            TargetId = job.Id.ToString(CultureInfo.InvariantCulture),
            Action = actionEnum,
            Reason = request.Note?.Trim(),
            PreviousStatus = prevStatus.ToString(),
            NewStatus = newStatus.ToString(),
            CreatedAtUtc = nowUtc
        };

        _context.ModerationActions.Add(modAction);
        await _context.SaveChangesAsync(cancellationToken);

        // Gửi thông báo đến Nhà tuyển dụng và Quản lý về kết quả kiểm duyệt tin
        if (_moderationNotificationService is not null)
        {
            await _moderationNotificationService.NotifyRecruiterJobModeratedAsync(
                job.RecruiterId,
                job.Id,
                job.Title,
                dec,
                request.Note,
                managerId: CurrentUserId,
                cancellationToken: cancellationToken);
        }

        return Ok(new
        {
            id = job.Id,
            managerModerationStatus = job.ManagerModerationStatus.ToString(),
            status = job.Status.ToString(),
            isHidden = job.IsHidden,
            message = newStatus == JobManagerModerationStatus.Approved
                ? $"Đã phê duyệt tin tuyển dụng #{job.Id} thành công."
                : newStatus == JobManagerModerationStatus.Rejected
                ? $"Đã từ chối tin tuyển dụng #{job.Id}."
                : $"Đã yêu cầu nhà tuyển dụng chỉnh sửa tin #{job.Id}."
        });
    }

    [HttpGet("pending-jobs")]
    [Authorize]
    public async Task<IActionResult> GetPendingJobs(
        [FromQuery] GetModerationJobsQuery query, CancellationToken cancellationToken)
    {
        var result = await _pendingJobsHandler.HandleAsync(query, CurrentUserId, CanManage, cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("history-jobs")]
    [Authorize]
    public async Task<IActionResult> GetHistoryJobs(
        [FromQuery] GetModerationJobsQuery query, CancellationToken cancellationToken)
    {
        var result = await _historyJobsHandler.HandleAsync(query, CurrentUserId, CanManage, cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost("jobs/{id:long}")]
    [Authorize]
    public async Task<IActionResult> ModerateJob(long id, [FromBody] ModerationJobContentCommand command, CancellationToken cancellationToken)
    {
        var result = await _moderationJobContentHandler.HandleAsync(id, command, CurrentUserId, CanManage, cancellationToken);
        return Ok(new { Id = result.Value });
    }

    /// <summary>Hàng đợi xác minh hồ sơ Nhà tuyển dụng dành cho Manager/Admin.</summary>
    [HttpGet("recruiter-verifications")]
    public async Task<IActionResult> GetRecruiterVerifications(
        [FromServices] GetRecruiterVerificationsHandler getRecruiterVerificationsHandler,
        [FromQuery] string? status = null,
        [FromQuery] string? employerType = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await getRecruiterVerificationsHandler.HandleAsync(
            new GetRecruiterVerificationsQuery(status, employerType, search, page, pageSize),
            CanManage,
            cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Manager phê duyệt, yêu cầu bổ sung, từ chối hoặc thu hồi xác minh Nhà tuyển dụng.</summary>
    [HttpPost("recruiter-verifications/{requestId:long}/review")]
    public async Task<IActionResult> ReviewRecruiterVerification(
        long requestId,
        [FromBody] ReviewRecruiterVerificationRequest request,
        [FromServices] ReviewRecruiterVerificationHandler reviewRecruiterVerificationHandler,
        CancellationToken cancellationToken = default)
    {
        var result = await reviewRecruiterVerificationHandler.HandleAsync(
            new ReviewRecruiterVerificationCommand(
                requestId,
                request.Decision,
                request.ReviewNotes,
                request.RejectionReason,
                request.ExpectedVersion),
            CanManage,
            cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Tạo signed URL tạm thời cho Manager xem chứng từ xác minh Nhà tuyển dụng.</summary>
    [HttpGet("recruiter-verifications/documents/{documentId:long}/access")]
    public async Task<IActionResult> GetRecruiterVerificationDocumentAccess(
        long documentId,
        [FromServices] GetRecruiterVerificationDocumentAccessHandler getRecruiterVerificationDocAccessHandler,
        [FromQuery] bool download = false,
        CancellationToken cancellationToken = default)
    {
        var result = await getRecruiterVerificationDocAccessHandler.HandleAsync(
            new GetRecruiterVerificationDocumentAccessQuery(documentId, download),
            CanManage,
            cancellationToken);
        return Ok(result.Value);
    }
}
