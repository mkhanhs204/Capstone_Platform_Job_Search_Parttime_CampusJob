using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Report.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Persistence.Repositories
{
    public class ReportRepository : IReportRepository
    {
        private readonly CampusJobDbContext _context;
        private readonly List<Notification> _realtimeNotifications = new();
        public IReadOnlyList<Notification> GetNotificationsForRealtime() => _realtimeNotifications;
        public ReportRepository(CampusJobDbContext context)
        {
            _context = context;
        }

        public async Task CreateReportAsync(Report report, CancellationToken cancellationToken = default)
        {
           await _context.Reports.AddAsync(report, cancellationToken);
        }

        public async Task<IReadOnlyList<string>> NotifyManagersNewReportAsync(Report report, CancellationToken cancellationToken = default)
        {
            var managerIds = await _context.Users
                .AsNoTracking()
                .Where(u => u.Role.Name == "MANAGER"
                    && u.AccountStatus == AccountStatus.Active
                    && u.Id != report.ReporterId)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (managerIds.Count == 0) return Array.Empty<string>();

            var targetName = report.TargetType switch
            {
                ReportTargetType.Post => "bài viết",
                ReportTargetType.Comment => "bình luận",
                ReportTargetType.Job => "tin tuyển dụng",
                ReportTargetType.User => "người dùng",
                ReportTargetType.Review => "đánh giá",
                ReportTargetType.Application => "đơn ứng tuyển",
                _ => "nội dung"
            };

            var title = "Báo cáo vi phạm mới";
            var content = $"Có báo cáo vi phạm mới về {targetName}: \"{report.Reason}\". Vui lòng kiểm tra và xử lý.";
            var now = DateTime.UtcNow;

            var notifications = managerIds.Select(uid => new Notification
            {
                UserId = uid,
                NotificationType = "REPORT",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now
            }).ToList();

            await _context.Notifications.AddRangeAsync(notifications, cancellationToken);
            _realtimeNotifications.AddRange(notifications);
            return managerIds;
        }

        public async Task<IReadOnlyList<string>> NotifyReportResolvedAsync(
            Report report, ReportStatus newStatus, string? managerId, string? managerNote = null, string? actionNote = null, CancellationToken cancellationToken = default)
        {
            var targetName = report.TargetType switch
            {
                ReportTargetType.Post => "bài viết",
                ReportTargetType.Comment => "bình luận",
                ReportTargetType.Job => "tin tuyển dụng",
                ReportTargetType.User => "người dùng",
                ReportTargetType.Review => "đánh giá",
                ReportTargetType.Application => "đơn ứng tuyển",
                _ => "nội dung"
            };

            string? targetOwnerId = null;
            string? targetSnippet = null;

            if (report.TargetType == ReportTargetType.User)
            {
                targetOwnerId = report.TargetId;
                var u = await _context.Users
                    .AsNoTracking()
                    .Where(x => x.Id == report.TargetId)
                    .Select(x => x.FullName ?? x.Username)
                    .FirstOrDefaultAsync(cancellationToken);
                if (!string.IsNullOrWhiteSpace(u))
                    targetSnippet = u;
            }
            else if (long.TryParse(report.TargetId, NumberStyles.None, CultureInfo.InvariantCulture, out var targetNumericId))
            {
                switch (report.TargetType)
                {
                    case ReportTargetType.Post:
                        var post = await _context.Posts
                            .AsNoTracking()
                            .Where(p => p.Id == targetNumericId)
                            .Select(p => new { p.UserId, p.Content })
                            .FirstOrDefaultAsync(cancellationToken);
                        if (post != null)
                        {
                            targetOwnerId = post.UserId;
                            targetSnippet = post.Content;
                        }
                        break;
                    case ReportTargetType.Comment:
                        var comment = await _context.PostComments
                            .AsNoTracking()
                            .Where(c => c.Id == targetNumericId)
                            .Select(c => new { c.UserId, c.Content })
                            .FirstOrDefaultAsync(cancellationToken);
                        if (comment != null)
                        {
                            targetOwnerId = comment.UserId;
                            targetSnippet = comment.Content;
                        }
                        break;
                    case ReportTargetType.Job:
                        var job = await _context.Jobs
                            .AsNoTracking()
                            .Where(j => j.Id == targetNumericId)
                            .Select(j => new { j.RecruiterId, j.Title })
                            .FirstOrDefaultAsync(cancellationToken);
                        if (job != null)
                        {
                            targetOwnerId = job.RecruiterId;
                            targetSnippet = job.Title;
                        }
                        break;
                    case ReportTargetType.Review:
                        var review = await _context.Reviews
                            .AsNoTracking()
                            .Where(r => r.Id == targetNumericId)
                            .Select(r => new { r.RecruiterId, r.Comment })
                            .FirstOrDefaultAsync(cancellationToken);
                        if (review != null)
                        {
                            targetOwnerId = review.RecruiterId;
                            targetSnippet = review.Comment;
                        }
                        break;
                    case ReportTargetType.Application:
                        var application = await _context.Applications
                            .AsNoTracking()
                            .Where(a => a.Id == targetNumericId)
                            .Select(a => new
                            {
                                a.JobSeekerId,
                                JobTitle = a.Job.Title,
                                CandidateName = a.JobSeeker.User.FullName != null && a.JobSeeker.User.FullName != ""
                                    ? a.JobSeeker.User.FullName
                                    : a.JobSeeker.User.Username
                            })
                            .FirstOrDefaultAsync(cancellationToken);
                        if (application != null)
                        {
                            targetOwnerId = application.JobSeekerId;
                            targetSnippet = !string.IsNullOrWhiteSpace(application.JobTitle)
                                ? $"{application.CandidateName} — {application.JobTitle}"
                                : application.CandidateName;
                        }
                        break;
                }
            }

            string FormatSnippet(string? text, int maxLen = 80)
            {
                if (string.IsNullOrWhiteSpace(text)) return string.Empty;
                var clean = System.Text.RegularExpressions.Regex.Replace(text.Trim(), @"\s+", " ");
                return clean.Length <= maxLen ? clean : clean[..maxLen] + "…";
            }

            var snippet = FormatSnippet(targetSnippet);
            var snippetLabel = report.TargetType switch
            {
                ReportTargetType.Job => "tiêu đề",
                ReportTargetType.User => "tài khoản",
                ReportTargetType.Application => "hồ sơ ứng tuyển",
                _ => "nội dung"
            };
            var snippetDetail = !string.IsNullOrWhiteSpace(snippet)
                ? $" ({snippetLabel}: \"{snippet}\")"
                : "";

            var notifiedUserIds = new HashSet<string>();
            var notifications = new List<Notification>();
            var now = DateTime.UtcNow;

            // 1. Gửi thông báo cho người gửi báo cáo (Reporter) với đầy đủ lý do vì sao vi phạm hoặc không vi phạm
            // (không tự gửi nếu trùng manager thao tác)
            if (!string.IsNullOrWhiteSpace(report.ReporterId)
                && !string.Equals(report.ReporterId, managerId, StringComparison.OrdinalIgnoreCase))
            {
                notifiedUserIds.Add(report.ReporterId);
                var isRejected = newStatus == ReportStatus.Rejected;
                var reporterTitle = isRejected ? "Kết quả xử lý báo cáo vi phạm" : "Báo cáo vi phạm đã được xử lý";

                var reporterContent = isRejected
                    ? $"Báo cáo vi phạm của bạn về {targetName}{snippetDetail} (lý do: \"{report.Reason}\") đã được ban quản lý xem xét và kết luận không vi phạm quy định." +
                      (!string.IsNullOrWhiteSpace(managerNote) ? $" Căn cứ từ chối: \"{managerNote}\"." : " Nội dung được xác định phù hợp tiêu chuẩn cộng đồng.")
                    : $"Báo cáo vi phạm của bạn về {targetName}{snippetDetail} (lý do: \"{report.Reason}\") đã được ban quản lý tiếp nhận và xử lý vi phạm thành công." +
                      (!string.IsNullOrWhiteSpace(actionNote) ? $" Biện pháp xử lý: {actionNote}." : "") +
                      (!string.IsNullOrWhiteSpace(managerNote) ? $" Căn cứ vi phạm: \"{managerNote}\"." : "") +
                      " Cảm ơn bạn đã đóng góp xây dựng môi trường an toàn trên CampusJob.";

                notifications.Add(new Notification
                {
                    UserId = report.ReporterId,
                    NotificationType = "REPORT",
                    Title = reporterTitle,
                    Content = reporterContent,
                    IsRead = false,
                    CreatedAtUtc = now
                });
            }

            // Ghi chú: Manager là người trực tiếp thao tác xử lý nên KHÔNG gửi thông báo ngược lại cho chính Manager

            // 2. Gửi thông báo cho Người sở hữu nội dung vi phạm (Target Owner) CHỈ khi báo cáo được chấp nhận xử lý (Resolved)
            if (newStatus == ReportStatus.Resolved
                && !string.IsNullOrWhiteSpace(targetOwnerId)
                && !string.Equals(targetOwnerId, managerId, StringComparison.OrdinalIgnoreCase)
                && !notifiedUserIds.Contains(targetOwnerId))
            {
                notifiedUserIds.Add(targetOwnerId);
                var actStr = !string.IsNullOrWhiteSpace(actionNote) ? actionNote : "Gỡ/ẩn nội dung";
                var viopart = !string.IsNullOrWhiteSpace(managerNote)
                    ? $" Căn cứ vi phạm: \"{managerNote}\"."
                    : $" Lý do bị phản ánh: \"{report.Reason}\".";
                var ownerContent = $"{char.ToUpper(targetName[0]) + targetName[1..]} của bạn{snippetDetail} đã bị áp dụng biện pháp chế tài: {actStr}.{viopart} Vui lòng tuân thủ quy chế và tiêu chuẩn cộng đồng.";

                notifications.Add(new Notification
                {
                    UserId = targetOwnerId,
                    NotificationType = "REPORT",
                    Title = "Thông báo xử lý vi phạm nội dung",
                    Content = ownerContent,
                    IsRead = false,
                    CreatedAtUtc = now
                });
            }

            if (notifications.Count > 0)
            {
                await _context.Notifications.AddRangeAsync(notifications, cancellationToken);
                _realtimeNotifications.AddRange(notifications);
            }

            // Lưu vết hình thức xử lý & kết luận vào moderation_actions nếu chưa có bản ghi gắn với reportId này
            if (!string.IsNullOrWhiteSpace(managerId))
            {
                var existingMod = await _context.ModerationActions
                    .Where(m => m.ReportId == report.Id)
                    .OrderByDescending(m => m.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (existingMod != null)
                {
                    if (!string.IsNullOrWhiteSpace(managerNote))
                    {
                        existingMod.Reason = managerNote;
                    }
                    if (!string.IsNullOrWhiteSpace(actionNote) && string.IsNullOrWhiteSpace(existingMod.NewStatus))
                    {
                        existingMod.NewStatus = actionNote;
                    }
                }
                else
                {
                    var contentType = report.TargetType switch
                    {
                        ReportTargetType.Job => ModerationActionContentType.Job,
                        ReportTargetType.Post => ModerationActionContentType.Post,
                        ReportTargetType.Comment => ModerationActionContentType.Comment,
                        ReportTargetType.Review => ModerationActionContentType.Review,
                        ReportTargetType.User => ModerationActionContentType.User,
                        ReportTargetType.Application => ModerationActionContentType.User,
                        _ => ModerationActionContentType.Post
                    };

                    var moderationTargetId = report.TargetType == ReportTargetType.Application && !string.IsNullOrWhiteSpace(targetOwnerId)
                        ? targetOwnerId
                        : report.TargetId;

                    var isRej = newStatus == ReportStatus.Rejected;
                    await _context.ModerationActions.AddAsync(new ModerationAction
                    {
                        ModeratorId = managerId,
                        ReportId = report.Id,
                        ContentType = contentType,
                        TargetId = moderationTargetId,
                        Action = isRej ? ModerationActionAction.Reject : ModerationActionAction.Approve,
                        Reason = managerNote,
                        PreviousStatus = "PENDING",
                        NewStatus = isRej
                            ? "Không áp dụng chế tài (Từ chối báo cáo)"
                            : (!string.IsNullOrWhiteSpace(actionNote) ? actionNote : "Cảnh cáo đối tượng"),
                        CreatedAtUtc = now
                    }, cancellationToken);
                }
            }

            return notifiedUserIds.ToList();
        }

        public Task<Report?> GetByIdAsync(long reportId, CancellationToken cancellationToken = default)
        {
            return _context.Reports
                           .Include(r => r.Reporter)
                           .AsTracking()
                           .FirstOrDefaultAsync(r => r.Id == reportId, cancellationToken);
        }

        public async Task<ReportApplicationDetailDto?> GetApplicationDetailAsync(long applicationId, CancellationToken cancellationToken = default)
        {
            var app = await _context.Applications
                .AsNoTracking()
                .Where(a => a.Id == applicationId)
                .Select(a => new
                {
                    a.Id,
                    a.JobId,
                    JobTitle = a.Job.Title,
                    JobAddress = a.Job.Address,
                    RecruiterCompanyName = a.Job.Recruiter.CompanyName,
                    a.Status,
                    a.StatusReason,
                    a.AppliedAtUtc,
                    a.ConfirmedAtUtc,
                    a.CompletedAtUtc,
                    a.CoverLetter,
                    a.CvSnapshotUrl,
                    CurrentCvUrl = a.JobSeeker.JobSeekerCv != null ? a.JobSeeker.JobSeekerCv.FileUrl : null,
                    CurrentCvFileName = a.JobSeeker.JobSeekerCv != null ? a.JobSeeker.JobSeekerCv.OriginalFileName : null,
                    ShiftWorkDate = a.JobTimeSlot != null ? (DateOnly?)a.JobTimeSlot.WorkDate : null,
                    ShiftStartTime = a.JobTimeSlot != null ? (TimeSpan?)a.JobTimeSlot.StartTime : null,
                    ShiftEndTime = a.JobTimeSlot != null ? (TimeSpan?)a.JobTimeSlot.EndTime : null,
                    RecurringShiftName = a.JobRecurringShift != null ? a.JobRecurringShift.ShiftName : null,
                    RecurringStartTime = a.JobRecurringShift != null ? (TimeSpan?)a.JobRecurringShift.StartTime : null,
                    RecurringEndTime = a.JobRecurringShift != null ? (TimeSpan?)a.JobRecurringShift.EndTime : null,
                    CandidateId = a.JobSeekerId,
                    CandidateName = a.JobSeeker.User.FullName != null && a.JobSeeker.User.FullName != ""
                        ? a.JobSeeker.User.FullName
                        : a.JobSeeker.User.Username,
                    CandidateEmail = a.JobSeeker.User.Email,
                    CandidatePhone = a.JobSeeker.User.PhoneNumber,
                    CandidateAvatarUrl = a.JobSeeker.User.AvatarUrl,
                    CandidateAccountStatus = a.JobSeeker.User.AccountStatus,
                    CandidateAddress = a.JobSeeker.Address,
                    SelfIntroduction = a.JobSeeker.SelfIntroduction,
                    Skills = a.JobSeeker.JobSeekerSkills.Select(s => s.Skill.Name).ToList(),
                    Histories = a.ApplicationStatusHistories
                        .OrderByDescending(h => h.CreatedAtUtc)
                        .ThenByDescending(h => h.Id)
                        .Take(10)
                        .Select(h => new ReportApplicationHistoryDto
                        {
                            OldStatus = h.OldStatus,
                            NewStatus = h.NewStatus,
                            ReasonCode = h.ReasonCode,
                            Details = h.Details,
                            CreatedAtUtc = h.CreatedAtUtc
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (app is null) return null;

            var candidateAppStats = await _context.Applications
                .AsNoTracking()
                .Where(a => a.JobSeekerId == app.CandidateId)
                .Select(a => new { a.Id, a.Status })
                .ToListAsync(cancellationToken);

            var completedJobsCount = candidateAppStats.Count(a => a.Status == ApplicationStatus.Completed);
            var noShowCount = candidateAppStats.Count(a => a.Status == ApplicationStatus.NoShow);
            var candidateAppIdStrings = candidateAppStats
                .Select(a => a.Id.ToString(CultureInfo.InvariantCulture))
                .ToList();

            var relatedReportsCount = await _context.Reports
                .AsNoTracking()
                .CountAsync(r =>
                    (r.TargetType == ReportTargetType.User && r.TargetId == app.CandidateId) ||
                    (r.TargetType == ReportTargetType.Application && candidateAppIdStrings.Contains(r.TargetId)),
                    cancellationToken);

            string? shiftSummary = null;
            if (app.ShiftWorkDate.HasValue && app.ShiftStartTime.HasValue && app.ShiftEndTime.HasValue)
            {
                shiftSummary = $"{app.ShiftWorkDate.Value:dd/MM/yyyy} • {app.ShiftStartTime.Value:hh\\:mm}–{app.ShiftEndTime.Value:hh\\:mm}";
            }
            else if (!string.IsNullOrWhiteSpace(app.RecurringShiftName) && app.RecurringStartTime.HasValue && app.RecurringEndTime.HasValue)
            {
                shiftSummary = $"{app.RecurringShiftName} ({app.RecurringStartTime.Value:hh\\:mm}–{app.RecurringEndTime.Value:hh\\:mm})";
            }

            var cvRef = !string.IsNullOrWhiteSpace(app.CvSnapshotUrl) ? app.CvSnapshotUrl : app.CurrentCvUrl;

            return new ReportApplicationDetailDto
            {
                ApplicationId = app.Id,
                JobId = app.JobId,
                JobTitle = app.JobTitle,
                JobAddress = app.JobAddress,
                RecruiterCompanyName = app.RecruiterCompanyName,
                ApplicationStatus = app.Status.ToString(),
                StatusReason = app.StatusReason,
                AppliedAtUtc = app.AppliedAtUtc,
                ConfirmedAtUtc = app.ConfirmedAtUtc,
                CompletedAtUtc = app.CompletedAtUtc,
                ShiftSummary = shiftSummary,
                CoverLetter = app.CoverLetter,
                HasCv = !string.IsNullOrWhiteSpace(cvRef),
                CvStorageReference = cvRef,
                CvFileName = app.CurrentCvFileName,
                CandidateId = app.CandidateId,
                CandidateName = app.CandidateName,
                CandidateEmail = app.CandidateEmail,
                CandidatePhone = app.CandidatePhone,
                CandidateAvatarUrl = app.CandidateAvatarUrl,
                CandidateAccountStatus = app.CandidateAccountStatus.ToString(),
                CandidateAddress = app.CandidateAddress,
                SelfIntroduction = app.SelfIntroduction,
                Skills = app.Skills,
                CompletedJobsCount = completedJobsCount,
                NoShowCount = noShowCount,
                RelatedReportsCount = relatedReportsCount,
                StatusHistories = app.Histories
            };
        }

        public async Task<IReadOnlyList<ReportDto>> GetReportsAsync(long? afterId, int take,
            ReportFilters filters, string? reporterId, CancellationToken cancellationToken = default)
        {
            IQueryable<Report> query = _context.Reports.AsNoTracking().Include(r => r.Reporter);
            var isUserMine = !string.IsNullOrWhiteSpace(reporterId);

            if (afterId is long cursorId)
            {
                // The manager queue is ordered by creation time, with ID breaking ties.
                // Look up the cursor outside the filters in case its status changed between pages.
                query = isUserMine
                    ? query.Where(r => r.Id < cursorId)
                    : query.Where(r => _context.Reports.Any(cursor => cursor.Id == cursorId &&
                        (r.CreatedAtUtc > cursor.CreatedAtUtc ||
                         (r.CreatedAtUtc == cursor.CreatedAtUtc && r.Id > cursor.Id))));
            }

            if (filters.Status.HasValue)
                query = query.Where(r => r.Status == filters.Status.Value);
            if (reporterId != null)
                query = query.Where(r => r.ReporterId == reporterId);
            if (filters.TargetType.HasValue)
                query = query.Where(r => r.TargetType == filters.TargetType.Value);
            if (filters.TargetId is not null)
            {
                var targetId = filters.TargetId.Trim();
                query = query.Where(r => r.TargetId == targetId);
            }
            if (!string.IsNullOrWhiteSpace(filters.Search))
            {
                var search = filters.Search.Trim();
                query = query.Where(r => r.Reason.Contains(search));
            }
            if (filters.FromDateUtc.HasValue)
                query = query.Where(r => r.CreatedAtUtc >= filters.FromDateUtc.Value);
            if (filters.ToDateUtc.HasValue)
                query = query.Where(r => r.CreatedAtUtc <= filters.ToDateUtc.Value);

            // Thứ tự hiển thị:
            // - Với Manager/Admin: hàng đợi xử lý vi phạm tuân theo nguyên tắc FIFO (báo cáo đầu gửi sớm nhất xử lý đầu tiên, báo cáo cuối gửi sau cùng xử lý cuối cùng).
            // - Với người dùng xem danh sách của mình (mine): hiển thị báo cáo mới nhất lên trước.
            IOrderedQueryable<Report> orderedQuery = isUserMine
                ? query.OrderByDescending(r => r.Id)
                : query.OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id);

            var rawItems = await orderedQuery
                .Take(take)
                .Select(r => new
                {
                    r.Id,
                    r.ReporterId,
                    ReporterName = r.Reporter != null && r.Reporter.FullName != null && r.Reporter.FullName != ""
                        ? r.Reporter.FullName
                        : (r.Reporter != null ? r.Reporter.Username : r.ReporterId),
                    ReporterEmail = r.Reporter != null ? r.Reporter.Email : null,
                    r.TargetType,
                    r.TargetId,
                    r.Reason,
                    r.EvidenceImagesJson,
                    r.Status,
                    r.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);

            var items = rawItems.Select(r => new ReportDto
            {
                Id = r.Id,
                ReporterId = r.ReporterId,
                ReporterName = r.ReporterName,
                ReporterEmail = r.ReporterEmail,
                TargetType = r.TargetType,
                TargetId = r.TargetId,
                Reason = r.Reason,
                EvidenceImageUrls = CampusJob.Application.Features.Report.ReportEvidenceSerializer.Deserialize(r.EvidenceImagesJson),
                Status = r.Status,
                CreatedAtUtc = r.CreatedAtUtc
            }).ToList();

            await EnrichTargetTitlesAsync(items, cancellationToken);

            return items;
        }

        public async Task<bool> TargetExistsAsync(ReportTargetType targetType, string targetId,
            CancellationToken cancellationToken = default)
        {
            if (targetType == ReportTargetType.User)
                return await _context.Users.AnyAsync(u => u.Id == targetId, cancellationToken);
            if (!long.TryParse(targetId, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return false;
            return targetType switch
            {
                ReportTargetType.Job => await _context.Jobs.AnyAsync(x => x.Id == id, cancellationToken),
                ReportTargetType.Application => await _context.Applications.AnyAsync(x => x.Id == id, cancellationToken),
                ReportTargetType.Review => await _context.Reviews.AnyAsync(x => x.Id == id, cancellationToken),
                ReportTargetType.Post => await _context.Posts.AnyAsync(x => x.Id == id, cancellationToken),
                ReportTargetType.Comment => await _context.PostComments.AnyAsync(x => x.Id == id && !x.IsDeleted, cancellationToken),
                _ => false
            };
        }

        public async Task<bool> IsTargetOwnedByUserAsync(ReportTargetType targetType, string targetId, string userId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(targetId))
                return false;

            if (targetType == ReportTargetType.User)
                return string.Equals(targetId, userId, StringComparison.OrdinalIgnoreCase);

            if (!long.TryParse(targetId, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return false;

            return targetType switch
            {
                ReportTargetType.Post => await _context.Posts.AnyAsync(x => x.Id == id && x.UserId == userId, cancellationToken),
                ReportTargetType.Comment => await _context.PostComments.AnyAsync(x => x.Id == id && x.UserId == userId, cancellationToken),
                ReportTargetType.Job => await _context.Jobs.AnyAsync(x => x.Id == id && x.RecruiterId == userId, cancellationToken),
                ReportTargetType.Review => await _context.Reviews.AnyAsync(x => x.Id == id && x.RecruiterId == userId, cancellationToken),
                ReportTargetType.Application => await _context.Applications.AnyAsync(x => x.Id == id && x.JobSeekerId == userId, cancellationToken),
                _ => false
            };
        }

        public async Task<bool> IsReviewSubjectAsync(long reviewId, string userId, CancellationToken cancellationToken = default)
        {
            if (reviewId <= 0 || string.IsNullOrWhiteSpace(userId))
                return false;

            return await _context.Reviews
                .AsNoTracking()
                .AnyAsync(r => r.Id == reviewId && r.JobSeekerId == userId, cancellationToken);
        }

        public async Task<bool> HasUserReportedTargetAsync(ReportTargetType targetType, string targetId, string reporterId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(targetId) || string.IsNullOrWhiteSpace(reporterId))
                return false;

            return await _context.Reports
                .AsNoTracking()
                .AnyAsync(r => r.TargetType == targetType && r.TargetId == targetId && r.ReporterId == reporterId, cancellationToken);
        }

        public async Task<ReportReviewDetailDto?> GetReviewDetailAsync(long reviewId, CancellationToken cancellationToken = default)
        {
            if (reviewId <= 0)
                return null;

            return await (
                from review in _context.Reviews.AsNoTracking().Where(r => r.Id == reviewId)
                join recruiter in _context.Recruiters on review.RecruiterId equals recruiter.Id into recruiters
                from recruiter in recruiters.DefaultIfEmpty()
                join author in _context.Users on review.RecruiterId equals author.Id into authors
                from author in authors.DefaultIfEmpty()
                join candidate in _context.Users on review.JobSeekerId equals candidate.Id into candidates
                from candidate in candidates.DefaultIfEmpty()
                select new ReportReviewDetailDto
                {
                    ReviewId = review.Id,
                    ApplicationId = review.ApplicationId,
                    JobId = review.Application.JobId,
                    JobTitle = review.Application.Job.Title,
                    JobType = review.Application.Job.JobType,
                    IsRemote = review.Application.Job.IsRemote,
                    Rating = review.Rating,
                    Comment = review.Comment,
                    IsHidden = review.IsHidden,
                    CreatedAtUtc = review.CreatedAtUtc,
                    RecruiterId = review.RecruiterId,
                    RecruiterName = author == null ? null : author.FullName ?? author.Username,
                    CompanyName = recruiter == null ? null : recruiter.CompanyName,
                    JobSeekerId = review.JobSeekerId,
                    JobSeekerName = candidate == null ? null : candidate.FullName ?? candidate.Username
                }).FirstOrDefaultAsync(cancellationToken);
        }

        public async Task EnrichTargetTitlesAsync(IReadOnlyList<ReportDto> items, CancellationToken cancellationToken = default)
        {
            if (items.Count == 0) return;

            try
            {
                var userIds = items.Where(i => i.TargetType == ReportTargetType.User).Select(i => i.TargetId).Distinct().ToList();
                var jobIds = items.Where(i => i.TargetType == ReportTargetType.Job && long.TryParse(i.TargetId, out _)).Select(i => long.Parse(i.TargetId)).Distinct().ToList();
                var postIds = items.Where(i => i.TargetType == ReportTargetType.Post && long.TryParse(i.TargetId, out _)).Select(i => long.Parse(i.TargetId)).Distinct().ToList();
                var commentIds = items.Where(i => i.TargetType == ReportTargetType.Comment && long.TryParse(i.TargetId, out _)).Select(i => long.Parse(i.TargetId)).Distinct().ToList();
                var reviewIds = items.Where(i => i.TargetType == ReportTargetType.Review && long.TryParse(i.TargetId, out _)).Select(i => long.Parse(i.TargetId)).Distinct().ToList();
                var applicationIds = items.Where(i => i.TargetType == ReportTargetType.Application && long.TryParse(i.TargetId, out _)).Select(i => long.Parse(i.TargetId)).Distinct().ToList();

                var usersMap = userIds.Count > 0
                    ? await _context.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).Select(u => new { u.Id, Name = u.FullName ?? u.Username }).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken)
                    : new Dictionary<string, string>();

                var jobsMap = jobIds.Count > 0
                    ? await _context.Jobs.AsNoTracking().Where(j => jobIds.Contains(j.Id)).Select(j => new { j.Id, j.Title }).ToDictionaryAsync(j => j.Id, j => j.Title, cancellationToken)
                    : new Dictionary<long, string>();

                var postsMap = postIds.Count > 0
                    ? await _context.Posts.AsNoTracking().Where(p => postIds.Contains(p.Id)).Select(p => new { p.Id, p.Content }).ToDictionaryAsync(p => p.Id, p => p.Content, cancellationToken)
                    : new Dictionary<long, string>();

                var commentsMap = commentIds.Count > 0
                    ? await _context.PostComments.AsNoTracking().Where(c => commentIds.Contains(c.Id)).Select(c => new { c.Id, c.Content }).ToDictionaryAsync(c => c.Id, c => c.Content, cancellationToken)
                    : new Dictionary<long, string>();

                var reviewsMap = reviewIds.Count > 0
                    ? await _context.Reviews.AsNoTracking().Where(r => reviewIds.Contains(r.Id)).Select(r => new { r.Id, Comment = r.Comment ?? $"Đánh giá {r.Rating} sao" }).ToDictionaryAsync(r => r.Id, r => r.Comment, cancellationToken)
                    : new Dictionary<long, string>();

                var applicationsMap = applicationIds.Count > 0
                    ? await _context.Applications.AsNoTracking()
                        .Where(a => applicationIds.Contains(a.Id))
                        .Select(a => new
                        {
                            a.Id,
                            JobTitle = a.Job.Title,
                            CandidateName = a.JobSeeker.User.FullName != null && a.JobSeeker.User.FullName != ""
                                ? a.JobSeeker.User.FullName
                                : a.JobSeeker.User.Username
                        })
                        .ToDictionaryAsync(
                            a => a.Id,
                            a => string.IsNullOrWhiteSpace(a.JobTitle) ? a.CandidateName : $"{a.CandidateName} — {a.JobTitle}",
                            cancellationToken)
                    : new Dictionary<long, string>();

                var reportIds = items.Select(i => i.Id).Distinct().ToList();
                var moderationList = reportIds.Count > 0
                    ? await _context.ModerationActions
                        .AsNoTracking()
                        .Include(m => m.Moderator)
                        .Where(m => m.ReportId != null && reportIds.Contains(m.ReportId.Value))
                        .OrderByDescending(m => m.CreatedAtUtc)
                        .ThenByDescending(m => m.Id)
                        .Select(m => new
                        {
                            ReportId = m.ReportId!.Value,
                            m.Action,
                            m.Reason,
                            m.NewStatus,
                            m.CreatedAtUtc,
                            ModeratorName = m.Moderator != null && m.Moderator.FullName != null && m.Moderator.FullName != ""
                                ? m.Moderator.FullName
                                : (m.Moderator != null ? m.Moderator.Username : m.ModeratorId)
                        })
                        .ToListAsync(cancellationToken)
                    : new();

                var moderationMap = moderationList
                    .GroupBy(m => m.ReportId)
                    .ToDictionary(g => g.Key, g => g.First());

                foreach (var item in items)
                {
                    switch (item.TargetType)
                    {
                        case ReportTargetType.User:
                            if (usersMap.TryGetValue(item.TargetId, out var uname))
                                item.TargetTitle = uname;
                            break;
                        case ReportTargetType.Job:
                            if (long.TryParse(item.TargetId, out var jid) && jobsMap.TryGetValue(jid, out var jtitle))
                                item.TargetTitle = jtitle;
                            break;
                        case ReportTargetType.Post:
                            if (long.TryParse(item.TargetId, out var pid) && postsMap.TryGetValue(pid, out var pcontent))
                            {
                                var clean = StripHtmlTags(pcontent);
                                item.TargetTitle = clean.Length > 80 ? clean.Substring(0, 80) + "..." : clean;
                            }
                            break;
                        case ReportTargetType.Comment:
                            if (long.TryParse(item.TargetId, out var cid) && commentsMap.TryGetValue(cid, out var ccontent))
                            {
                                var clean = StripHtmlTags(ccontent);
                                item.TargetTitle = clean.Length > 300 ? clean.Substring(0, 300) + "..." : clean;
                            }
                            break;
                        case ReportTargetType.Review:
                            if (long.TryParse(item.TargetId, out var rid) && reviewsMap.TryGetValue(rid, out var rcomment))
                            {
                                var clean = StripHtmlTags(rcomment);
                                item.TargetTitle = clean.Length > 80 ? clean.Substring(0, 80) + "..." : clean;
                            }
                            break;
                        case ReportTargetType.Application:
                            if (long.TryParse(item.TargetId, out var aid) && applicationsMap.TryGetValue(aid, out var appTitle))
                                item.TargetTitle = appTitle;
                            break;
                    }

                    if (item.Status != ReportStatus.Pending && item.Status != ReportStatus.InReview)
                    {
                        if (moderationMap.TryGetValue(item.Id, out var mod))
                        {
                            item.ResolvedAtUtc = mod.CreatedAtUtc;
                            item.ResolvedBy = mod.ModeratorName;
                            item.ResolutionNote = mod.Reason;
                            if (item.Status == ReportStatus.Rejected || mod.Action == ModerationActionAction.Reject)
                            {
                                item.ResolutionAction = "Không áp dụng chế tài (Từ chối báo cáo)";
                            }
                            else if (mod.Action == ModerationActionAction.Block)
                            {
                                item.ResolutionAction = item.TargetType == ReportTargetType.Application
                                    ? "Chặn tài khoản ứng viên"
                                    : "Chặn tài khoản người dùng";
                            }
                            else if (mod.Action == ModerationActionAction.Hide)
                            {
                                item.ResolutionAction = item.TargetType switch
                                {
                                    ReportTargetType.Job => "Gỡ/ẩn tin tuyển dụng",
                                    ReportTargetType.Post => "Gỡ/ẩn bài viết vi phạm",
                                    ReportTargetType.Comment => "Xóa/ẩn bình luận vi phạm",
                                    ReportTargetType.Review => "Gỡ/ẩn đánh giá vi phạm",
                                    _ => "Gỡ/ẩn nội dung vi phạm"
                                };
                            }
                            else if (!string.IsNullOrWhiteSpace(mod.NewStatus) &&
                                     !string.Equals(mod.NewStatus, "BLOCKED", StringComparison.OrdinalIgnoreCase) &&
                                     !string.Equals(mod.NewStatus, "HIDDEN", StringComparison.OrdinalIgnoreCase) &&
                                     !string.Equals(mod.NewStatus, "Deleted", StringComparison.OrdinalIgnoreCase))
                            {
                                item.ResolutionAction = mod.NewStatus;
                            }
                            else
                            {
                                item.ResolutionAction = GetDefaultResolutionAction(item.TargetType, item.Status);
                            }
                        }
                        else
                        {
                            item.ResolutionAction = GetDefaultResolutionAction(item.TargetType, item.Status);
                        }
                    }
                }
            }
            catch
            {
                // Gracefully fallback to default formatting without interrupting report loading
            }
        }

        private static string GetDefaultResolutionAction(ReportTargetType targetType, ReportStatus status)
        {
            if (status == ReportStatus.Rejected)
                return "Không áp dụng chế tài (Từ chối báo cáo)";

            return targetType switch
            {
                ReportTargetType.User => "Chặn tài khoản người dùng",
                ReportTargetType.Application => "Chặn tài khoản ứng viên",
                ReportTargetType.Job => "Gỡ/ẩn tin tuyển dụng",
                ReportTargetType.Post => "Gỡ/ẩn bài viết vi phạm",
                ReportTargetType.Comment => "Xóa/ẩn bình luận vi phạm",
                ReportTargetType.Review => "Gỡ/ẩn đánh giá vi phạm",
                _ => "Gỡ/ẩn nội dung vi phạm"
            };
        }

        private static string StripHtmlTags(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            // Decode twice to handle double-encoded HTML entities (e.g. &amp;lt;span...)
            var decoded = System.Net.WebUtility.HtmlDecode(input);
            var stripped = System.Text.RegularExpressions.Regex.Replace(decoded, "<.*?>", " ", System.Text.RegularExpressions.RegexOptions.Singleline);
            stripped = System.Net.WebUtility.HtmlDecode(stripped);
            stripped = System.Text.RegularExpressions.Regex.Replace(stripped, "<.*?>", " ", System.Text.RegularExpressions.RegexOptions.Singleline);
            stripped = System.Text.RegularExpressions.Regex.Replace(stripped, @"\s+", " ").Trim();
            return stripped;
        }
    }
}
