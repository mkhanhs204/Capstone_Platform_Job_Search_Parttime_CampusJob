using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.CandidateEvaluations.Services;

public sealed record CandidateScoringSettingsUpdate(
    int? RequiredWeight,
    int? PreferredWeight,
    int? PriorityReviewThreshold,
    bool? EnforceRequiredCriteria,
    int? GeneralCriterionPassThreshold = null);

public sealed class CandidateScoringSettingsHandler(
    ICurrentUser currentUser,
    IUserAccountRepository users,
    ICandidateScoringSettingsRepository repository)
{
    public async Task<CandidateScoringSettings> GetAsync(CancellationToken cancellationToken)
    {
        await RequireAdminAsync(cancellationToken);
        return await repository.GetAsync(cancellationToken);
    }

    public async Task<CandidateScoringSettings> UpdateAsync(
        CandidateScoringSettingsUpdate update, CancellationToken cancellationToken)
    {
        await RequireAdminAsync(cancellationToken);

        var errors = new Dictionary<string, string[]>();
        if (update.RequiredWeight is not (>= 1 and <= 100))
            errors[nameof(update.RequiredWeight)] = ["Trọng số bắt buộc phải là số nguyên từ 1 đến 100."];
        if (update.PreferredWeight is not (>= 1 and <= 100))
            errors[nameof(update.PreferredWeight)] = ["Trọng số ưu tiên phải là số nguyên từ 1 đến 100."];
        if (update.PriorityReviewThreshold is not (>= 0 and <= 100))
            errors[nameof(update.PriorityReviewThreshold)] = ["Ngưỡng ưu tiên xem phải từ 0% đến 100%."];
        if (update.GeneralCriterionPassThreshold is < 1 or > 100)
            errors[nameof(update.GeneralCriterionPassThreshold)] = ["Ngưỡng đạt tiêu chí phải là số nguyên từ 1% đến 100%."];
        if (update.EnforceRequiredCriteria is null)
            errors[nameof(update.EnforceRequiredCriteria)] = ["Chọn cách xử lý khi trượt tiêu chí bắt buộc."];
        if (errors.Count > 0)
            throw new ValidationException(errors);

        var preserveGeneralThreshold = update.GeneralCriterionPassThreshold is null;
        var settings = new CandidateScoringSettings(update.RequiredWeight!.Value, update.PreferredWeight!.Value,
            update.PriorityReviewThreshold!.Value, update.EnforceRequiredCriteria!.Value,
            update.GeneralCriterionPassThreshold ?? CandidateScoringSettings.DefaultGeneralCriterionPassThreshold);
        await repository.SaveAsync(settings, cancellationToken, preserveGeneralCriterionPassThreshold: preserveGeneralThreshold);
        return preserveGeneralThreshold ? await repository.GetAsync(cancellationToken) : settings;
    }

    private async Task RequireAdminAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var account = await users.GetAccessAsync(userId, cancellationToken);
        if (account is null || account.Status != AccountStatus.Active ||
            !string.Equals(account.Role, "ADMIN", StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.AdminAccessRequired);
    }
}
