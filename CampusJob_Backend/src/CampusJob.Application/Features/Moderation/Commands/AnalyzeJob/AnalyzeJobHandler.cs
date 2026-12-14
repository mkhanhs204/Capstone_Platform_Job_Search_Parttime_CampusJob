using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Moderation.DTOs;
using System.Text.Json;

namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;

public sealed class AnalyzeJobHandler(
    IAIClient aiClient,
    AnalyzeJobValidator validator,
    IModerationImageFetcher? imageFetcher = null)
{
    public async Task<Result<AiModerationResult>> HandleAsync(
        AnalyzeJobCommand command,
        string currentUserId,
        CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);

        validator.Validate(command);

        var text = JsonSerializer.Serialize(new
        {
            title = command.Title,
            description = command.Description,
            requirements = command.Requirements,
            address = command.Address,
            salary = command.Salary,
            hasCoverImage = (command.Images is { Count: > 0 }) || !string.IsNullOrWhiteSpace(command.CoverImageUrl),
            candidateCriteria = command.CandidateCriteria.Select(criterion => new
            {
                criterionName = criterion.CriterionName,
                criterionValue = criterion.CriterionValue,
                isRequired = criterion.IsRequired
            })
        });

        IReadOnlyList<AiModerationImage>? imagesToInspect = command.Images;
        bool coverImageUnreadable = false;
        if ((imagesToInspect is null || imagesToInspect.Count == 0)
            && !string.IsNullOrWhiteSpace(command.CoverImageUrl)
            && imageFetcher is not null)
        {
            var fetched = await imageFetcher.FetchAsync(command.CoverImageUrl, cancellationToken);
            if (fetched is not null)
            {
                imagesToInspect = [fetched];
            }
            else
            {
                coverImageUnreadable = true;
            }
        }

        AiModerationResult analysis;

        try
        {
            analysis = imagesToInspect is { Count: > 0 }
                ? await aiClient.ModerateContentAsync("JOB", text, imagesToInspect, cancellationToken)
                : await aiClient.ModerateContentAsync("JOB", text, cancellationToken);
        }
        catch (Exception ex) when (
            ex is HttpRequestException
                or InvalidDataException
                or JsonException
                or InvalidOperationException)
        {
            throw new AppException(ErrorCode.AiModerationUnavailable, ex);
        }
        catch (OperationCanceledException ex)
            when (!cancellationToken.IsCancellationRequested)
        {
            throw new AppException(ErrorCode.AiModerationUnavailable, ex);
        }

        if (coverImageUnreadable && analysis.Status == AiAnalysisStatus.Success)
        {
            var combinedFindings = analysis.Findings.ToList();
            combinedFindings.Add(new AiFinding(
                "SPAM",
                72m,
                "Không thể tải ảnh bìa tin tuyển dụng để AI kiểm duyệt tự động — cần Quản lý kiểm tra ảnh trước khi hiển thị.")
                { IsTechnicalFallback = true });
            var summary = string.IsNullOrWhiteSpace(analysis.Summary)
                ? "Không thể tải ảnh bìa để AI kiểm duyệt tự động; tin được giữ lại chờ Quản lý xem xét."
                : $"{analysis.Summary} (Ảnh bìa chưa đọc được để AI kiểm duyệt tự động — chuyển Quản lý xem xét.)";
            if (summary.Length > 1000) summary = summary[..1000];
            analysis = new AiModerationResult(AiAnalysisStatus.Success, combinedFindings, summary);
        }

        return Result<AiModerationResult>.Success(analysis);
    }
}
