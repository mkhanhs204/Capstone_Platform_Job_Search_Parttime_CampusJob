using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Community;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost
{
    public class AnalyzeContentPostHandler(
        IAIClient aiClient,
        IContentModerationPolicyRepository? policies = null,
        IModerationImageFetcher? imageFetcher = null)
    {
        public async Task<PostModerationDecision> HandleAsync(PostType type, string content, CancellationToken cancellationToken = default)
        {
            var rules = policies is null
                ? Array.Empty<CampusJob.Domain.Entities.ModerationRule>()
                : (await policies.GetActiveAsync(ModerationRuleRuleScope.Post, cancellationToken))
                    .Where(rule => rule.IsActive && rule.RuleScope is ModerationRuleRuleScope.Post or ModerationRuleRuleScope.All).ToArray();
            if (rules.Length == 0)
                return new(PostModerationStatus.NotAnalyzed, null, null, Array.Empty<long>());

            // Trích xuất và tải toàn bộ hình ảnh đính kèm trong bài viết để AI kiểm duyệt đồng thời cả văn bản lẫn ảnh
            var imageExtraction = CommunityPostImageExtractor.Extract(content);
            var imagesToInspect = new List<AiModerationImage>(imageExtraction.InlineImages);
            var hasUnreadableImage = imageExtraction.HasUnreadableImageReference;

            if (imageExtraction.RemoteImageUrls.Count > 0 && imageFetcher is not null)
            {
                foreach (var url in imageExtraction.RemoteImageUrls)
                {
                    if (imagesToInspect.Count >= CommunityPostImageExtractor.MaxImagesPerPost)
                        break;

                    var fetched = await imageFetcher.FetchAsync(url, cancellationToken);
                    if (fetched is not null)
                    {
                        imagesToInspect.Add(fetched);
                    }
                    else
                    {
                        hasUnreadableImage = true;
                    }
                }
            }

            var hasAttachedImages = imagesToInspect.Count > 0 || imageExtraction.TotalImageCount > 0 || hasUnreadableImage;
            var input = JsonSerializer.Serialize(new
            {
                postType = type.ToString(),
                content,
                hasImages = hasAttachedImages,
                imageCount = Math.Max(imagesToInspect.Count, imageExtraction.TotalImageCount)
            });

            AiModerationResult analysis;
            try
            {
                analysis = imagesToInspect.Count > 0
                    ? await aiClient.ModerateContentAsync("POST", input, imagesToInspect, cancellationToken)
                    : await aiClient.ModerateContentAsync("POST", input, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (AppException ex) when (ex.ErrorCode == ErrorCode.AiModerationUnavailable)
            {
                var failure = AiModerationFailureDiagnostics.Describe(ex);
                return PostModerationDecision.PendingDueToAiUnavailable(failure, imagesToInspect.Count, hasUnreadableImage);
            }
            catch (Exception ex) when (
                ex is HttpRequestException
                    or InvalidDataException
                    or JsonException
                    or InvalidOperationException
                    or OperationCanceledException)
            {
                var failure = AiModerationFailureDiagnostics.Describe(ex);
                return PostModerationDecision.PendingDueToAiUnavailable(failure, imagesToInspect.Count, hasUnreadableImage);
            }

            // Nếu bài viết bị bộ lọc an toàn của nhà cung cấp AI chặn thẳng,
            // chuyển thành phát hiện DANGEROUS (95%) để áp dụng luật ẩn / chờ duyệt của Quản lý thay vì báo lỗi gián đoạn.
            if (analysis.Status == AiAnalysisStatus.Blocked)
            {
                var blockedDetail = string.IsNullOrWhiteSpace(analysis.Summary)
                    ? (imagesToInspect.Count > 0
                        ? "Bộ lọc an toàn AI đã chặn hình ảnh đính kèm trong bài viết."
                        : "Bộ lọc an toàn AI đã chặn nội dung bài viết.")
                    : $"Bộ lọc an toàn AI đã chặn nội dung{(imagesToInspect.Count > 0 ? " hoặc hình ảnh đính kèm" : "")} ({analysis.Summary}).";
                analysis = new AiModerationResult(
                    AiAnalysisStatus.Success,
                    [new AiFinding("DANGEROUS", 95m, blockedDetail)],
                    "Nội dung bài viết bị bộ lọc an toàn AI chặn — bài viết được giữ lại để Quản lý xem xét.");
            }

            if (analysis.Status != AiAnalysisStatus.Success)
            {
                var failure = AiModerationFailureDiagnostics.FromFailedResult(analysis);
                return PostModerationDecision.PendingDueToAiUnavailable(failure, imagesToInspect.Count, hasUnreadableImage);
            }

            // Fail-closed: nếu bài viết có gắn ảnh nhưng hệ thống không tải/đọc được ảnh để AI quét,
            // giữ bài ở trạng thái chờ Quản lý kiểm duyệt thay vì cho qua tự động.
            if (hasUnreadableImage)
            {
                var pendingThreshold = rules
                    .Where(r => r.ModerationAction == ModerationRuleModerationAction.PendingReview)
                    .Select(r => r.ConfidenceThreshold)
                    .DefaultIfEmpty(72m)
                    .Min();
                var hideThreshold = rules
                    .Where(r => r.ModerationAction == ModerationRuleModerationAction.Hide)
                    .Select(r => r.ConfidenceThreshold)
                    .DefaultIfEmpty(101m)
                    .Min();
                var unreadableConfidence = pendingThreshold < hideThreshold
                    ? Math.Max(72m, pendingThreshold)
                    : 72m;

                var combinedFindings = analysis.Findings.ToList();
                combinedFindings.Add(new AiFinding(
                    "SPAM",
                    unreadableConfidence,
                    "Không thể tải hình ảnh đính kèm trong bài viết để AI kiểm duyệt tự động — cần Quản lý kiểm tra ảnh trước khi hiển thị.")
                    { IsTechnicalFallback = true });
                var summary = string.IsNullOrWhiteSpace(analysis.Summary)
                    ? "Không thể tải hình ảnh đính kèm để AI kiểm duyệt tự động; bài viết được giữ lại chờ Quản lý xem xét."
                    : $"{analysis.Summary} (Có hình ảnh đính kèm chưa đọc được để AI kiểm duyệt tự động — chuyển Quản lý xem xét.)";
                if (summary.Length > 1000) summary = summary[..1000];
                analysis = new AiModerationResult(AiAnalysisStatus.Success, combinedFindings, summary);
            }

            var matched = analysis.MatchRules(rules);
            var status = matched.Any(rule => rule.ModerationAction == ModerationRuleModerationAction.Hide) ? PostModerationStatus.Hidden
                : matched.Any(rule => rule.ModerationAction == ModerationRuleModerationAction.PendingReview) ? PostModerationStatus.PendingReview
                : matched.Length > 0 ? PostModerationStatus.Flagged : PostModerationStatus.Passed;

            if (hasUnreadableImage && status is PostModerationStatus.Passed or PostModerationStatus.Flagged)
            {
                status = PostModerationStatus.PendingReview;
            }

            var confidence = analysis.Findings.Count == 0 ? (decimal?)null : analysis.Findings.Max(finding => finding.Confidence);
            var json = JsonSerializer.Serialize(new
            {
                analyzedAtUtc = DateTime.UtcNow, analysis.Status, analysis.Summary, analysis.Findings,
                inspectedImageCount = imagesToInspect.Count,
                hasUnreadableImage,
                matchedRules = matched.Select(rule => new { rule.Id, rule.RuleName, rule.RuleScope, rule.ConfidenceThreshold, rule.ModerationAction, rule.UpdatedAtUtc })
            });
            return new(status, confidence, json, matched.Select(rule => rule.Id).ToArray(),
                Warning: analysis.GetAccountWarning(matched));
        }
    }
}
