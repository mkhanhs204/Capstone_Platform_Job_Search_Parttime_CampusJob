using System.Text.Json;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.CandidateEvaluations.Privacy;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.CandidateEvaluations.Commands.ProcessAiScreeningTasks
{
    public class ProcessAiScreeningTasksHandler
    {
        public const int MaxRetryCount = 3;
        public static readonly TimeSpan DefaultLeaseDuration = TimeSpan.FromMinutes(2);

        private static readonly Regex EmailPattern =
            new(@"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", RegexOptions.Compiled);

        private static readonly Regex PhonePattern =
            new(@"(?:\+?\d[\d\s.-]{7,}\d)", RegexOptions.Compiled);

        private static readonly Regex UrlQueryPattern =
            new(@"https?://[^\s""'<>]+", RegexOptions.Compiled);

        private readonly IApplicationRepository _applicationRepository;
        private readonly CandidateEvaluationInputBuilder _inputBuilder;
        private readonly ICandidateEvaluationClient _evaluationClient;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICandidateCriterionScorer _criterionScorer;
        private readonly ICandidateScoringSettingsRepository _scoringSettingsRepository;
        private readonly ILogger<ProcessAiScreeningTasksHandler>? _logger;

        public ProcessAiScreeningTasksHandler(
            IApplicationRepository applicationRepository,
            CandidateEvaluationInputBuilder inputBuilder,
            ICandidateEvaluationClient evaluationClient,
            IUnitOfWork unitOfWork,
            ICandidateCriterionScorer criterionScorer,
            ICandidateScoringSettingsRepository scoringSettingsRepository,
            ILogger<ProcessAiScreeningTasksHandler>? logger = null)
        {
            _logger = logger;
            _applicationRepository = applicationRepository;
            _inputBuilder = inputBuilder;
            _evaluationClient = evaluationClient;
            _unitOfWork = unitOfWork;
            _criterionScorer = criterionScorer;
            _scoringSettingsRepository = scoringSettingsRepository;
        }

        public async Task<Result<int>> HandleAsync(
            string? workerId = null,
            int batchSize = 10,
            CancellationToken cancellationToken = default)
        {
            var effectiveWorkerId = string.IsNullOrWhiteSpace(workerId)
                ? $"ai-worker-{Environment.MachineName}"
                : workerId.Trim();

            var nowUtc = DateTime.UtcNow;

            // B1: Claim Lease cac task PENDING den han hoac PROCESSING bi qua han LockedUntil
            var claimedTasks = await _applicationRepository.ClaimEligibleAiScreeningTasksAsync(
                effectiveWorkerId,
                nowUtc,
                DefaultLeaseDuration,
                batchSize,
                cancellationToken);

            if (claimedTasks.Count == 0)
            {
                return Result<int>.Success(0);
            }

            var completedCount = 0;

            foreach (var claimedTask in claimedTasks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var app = await _applicationRepository.GetApplicationForAiScreeningAsync(
                    claimedTask.ApplicationId,
                    cancellationToken);

                var taskEntity = app?.AiScreeningTask ?? claimedTask;
                var stepNowUtc = DateTime.UtcNow;

                // Don khong ton tai, da bi rut/huy, hoac Job khong co tieu chi sang loc
                if (app is null ||
                    app.Job is null ||
                    IsObsoleteApplicationStatus(app.Status) ||
                    app.Job.JobCandidateCriteria.Count == 0)
                {
                    MarkTaskCompleted(taskEntity, stepNowUtc);
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                    completedCount++;
                    continue;
                }

                // The claim query already skips these; never read a profile without consent.
                if (app.AiConsentAtUtc is null)
                {
                    taskEntity.Status = AiScreeningTaskStatus.Pending;
                    taskEntity.LockedUntil = null;
                    taskEntity.UpdatedAtUtc = stepNowUtc;
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                    continue;
                }

                try
                {
                    var (evaluatedAtUtc, finalEntities) = await EvaluateCriteriaAsync(app, app.Job, cancellationToken);

                    await _unitOfWork.BeginTransactionAsync(cancellationToken);
                    try
                    {
                        await _applicationRepository.UpsertApplicationCriteriaResultsAsync(
                            app.Id,
                            finalEntities,
                            cancellationToken);

                        MarkTaskCompleted(taskEntity, evaluatedAtUtc);

                        await _unitOfWork.SaveChangesAsync(cancellationToken);
                        await _unitOfWork.CommitTransactionAsync(cancellationToken);
                        completedCount++;
                    }
                    catch
                    {
                        await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                        throw;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (CandidateManualReviewException ex)
                {
                    MarkTaskForManualReview(taskEntity, ex.Reason, DateTime.UtcNow);
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                    completedCount++;
                }
                catch (Exception ex)
                {
                    // B5: Xu ly Retry 1-5-15 phut (toi da 3 lan) & Lam sach PII trong LastError
                    ApplyRetryOrTerminalFailure(taskEntity, ex, DateTime.UtcNow);
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                }
            }

            return Result<int>.Success(completedCount);
        }

        private static bool IsObsoleteApplicationStatus(ApplicationStatus status) =>
            status is ApplicationStatus.Withdrawn
                or ApplicationStatus.CancelledConflict
                or ApplicationStatus.Rejected
                or ApplicationStatus.Declined
                or ApplicationStatus.OfferExpired;

        private static void MarkTaskCompleted(AiScreeningTask task, DateTime nowUtc)
        {
            task.Status = AiScreeningTaskStatus.Completed;
            task.CompletedAtUtc = nowUtc;
            task.LockedUntil = null;
            task.NextRetryAtUtc = null;
            task.LastError = null;
            task.UpdatedAtUtc = nowUtc;
        }

        private void MarkTaskForManualReview(AiScreeningTask task, string reason, DateTime nowUtc)
        {
            task.Status = AiScreeningTaskStatus.ManualReview;
            task.CompletedAtUtc = nowUtc;
            task.LockedUntil = null;
            task.NextRetryAtUtc = null;
            task.LastError = reason;
            task.UpdatedAtUtc = nowUtc;
            _logger?.LogWarning("AI screening for application {ApplicationId} needs a manual review: {Reason}.",
                task.ApplicationId, reason);
        }

        public static void ApplyRetryOrTerminalFailure(AiScreeningTask task, Exception exception, DateTime nowUtc)
        {
            task.RetryCount++;
            task.LockedUntil = null;
            task.UpdatedAtUtc = nowUtc;
            task.LastError = SanitizeErrorMessage(exception);

            if (task.RetryCount <= MaxRetryCount)
            {
                task.Status = AiScreeningTaskStatus.Pending;
                task.NextRetryAtUtc = nowUtc.Add(GetRetryDelay(task.RetryCount));
            }
            else
            {
                task.Status = AiScreeningTaskStatus.Failed;
                task.NextRetryAtUtc = null;
                task.CompletedAtUtc = nowUtc;
            }
        }

        public static TimeSpan GetRetryDelay(int retryAttempt) => retryAttempt switch
        {
            1 => TimeSpan.FromMinutes(1),
            2 => TimeSpan.FromMinutes(5),
            _ => TimeSpan.FromMinutes(15)
        };

        public static string SanitizeErrorMessage(Exception exception)
        {
            var category = exception switch
            {
                HttpRequestException httpEx => $"AI_HTTP_ERROR(Status={httpEx.StatusCode?.ToString() ?? "Unknown"})",
                TaskCanceledException or TimeoutException => "AI_PROVIDER_TIMEOUT",
                JsonException or InvalidDataException => "AI_INVALID_RESPONSE_FORMAT",
                _ => $"AI_PROCESSING_ERROR({exception.GetType().Name})"
            };

            var rawMessage = exception.Message ?? string.Empty;
            var scrubbed = UrlQueryPattern.Replace(rawMessage, "[REDACTED_URL]");
            scrubbed = EmailPattern.Replace(scrubbed, "[REDACTED_EMAIL]");
            scrubbed = PhonePattern.Replace(scrubbed, "[REDACTED_PHONE]");
            scrubbed = scrubbed.Replace("\r", " ").Replace("\n", " ").Trim();

            var combined = string.IsNullOrWhiteSpace(scrubbed)
                ? category
                : $"{category}: {scrubbed}";

            return combined.Length > 1000 ? combined[..1000] : combined;
        }

        public async Task<Result<bool>> ReEvaluateApplicationAsync(
            long applicationId,
            CancellationToken cancellationToken = default)
        {
            var app = await _applicationRepository.GetApplicationForAiScreeningAsync(
                applicationId,
                cancellationToken);

            if (app is null ||
                app.Job is null ||
                app.AiConsentAtUtc is null ||
                IsObsoleteApplicationStatus(app.Status) ||
                app.Job.JobCandidateCriteria.Count == 0)
            {
                return Result<bool>.Success(false);
            }

            var nowUtc = DateTime.UtcNow;
            var taskEntity = app.AiScreeningTask;
            if (taskEntity is not null &&
                taskEntity.Status == AiScreeningTaskStatus.Processing &&
                taskEntity.LockedUntil.HasValue &&
                taskEntity.LockedUntil.Value > nowUtc)
            {
                return Result<bool>.Success(false);
            }

            if (taskEntity is null)
            {
                taskEntity = new AiScreeningTask
                {
                    ApplicationId = app.Id,
                    Application = app,
                    Status = AiScreeningTaskStatus.Processing,
                    WorkerId = "manual-recheck",
                    StartedAtUtc = nowUtc,
                    LockedUntil = nowUtc.Add(DefaultLeaseDuration),
                    CreatedAtUtc = nowUtc,
                    UpdatedAtUtc = nowUtc
                };
                app.AiScreeningTask = taskEntity;
            }
            else
            {
                taskEntity.Status = AiScreeningTaskStatus.Processing;
                taskEntity.WorkerId = "manual-recheck";
                taskEntity.RetryCount = 0;
                taskEntity.LastError = null;
                taskEntity.NextRetryAtUtc = null;
                taskEntity.LockedUntil = nowUtc.Add(DefaultLeaseDuration);
                taskEntity.UpdatedAtUtc = nowUtc;
            }
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            try
            {
                var (evaluatedAtUtc, finalEntities) = await EvaluateCriteriaAsync(app, app.Job, cancellationToken);

                await _unitOfWork.BeginTransactionAsync(cancellationToken);
                try
                {
                    await _applicationRepository.UpsertApplicationCriteriaResultsAsync(
                        app.Id,
                        finalEntities,
                        cancellationToken);

                    MarkTaskCompleted(taskEntity, evaluatedAtUtc);

                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                    await _unitOfWork.CommitTransactionAsync(cancellationToken);
                    return Result<bool>.Success(true);
                }
                catch
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                    throw;
                }
            }
            catch (CandidateManualReviewException ex)
            {
                MarkTaskForManualReview(taskEntity, ex.Reason, DateTime.UtcNow);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                return Result<bool>.Success(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ApplyRetryOrTerminalFailure(taskEntity, ex, DateTime.UtcNow);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                return Result<bool>.Success(false);
            }
        }

        private async Task<(DateTime EvaluatedAtUtc, IReadOnlyList<ApplicationCriteriaResult> Results)> EvaluateCriteriaAsync(
            Domain.Entities.Application application,
            Job job,
            CancellationToken cancellationToken)
        {
            var criteria = CandidateScoringRules.BuildCriteria(job);
            var teachingSchedule = CandidateScoringRules.GetTeachingSchedule(application, criteria);
            var portfolioMedia = application.JobSeeker?.JobSeekerPortfolioMedia?.ToList()
                ?? new List<JobSeekerPortfolioMedia>();

            (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)? reputationStats = null;
            if (!string.IsNullOrWhiteSpace(application.JobSeekerId))
            {
                try
                {
                    var stats = await _applicationRepository.GetCandidatesReputationStatsAsync(
                        [application.JobSeekerId], cancellationToken);
                    if (stats.TryGetValue(application.JobSeekerId, out var candidateStats))
                        reputationStats = candidateStats;
                }
                catch (NotSupportedException)
                {
                    // Some repositories do not provide reputation statistics.
                }
            }

            // Only criteria that need no personal data go to the AI; with none, nothing is read or sent.
            var plans = job.JobCandidateCriteria.ToDictionary(criterion => criterion.Id, PersonalCriterionClassifier.Classify);
            var aiCriteria = criteria.Where(criterion => plans[criterion.Id].Evaluator == CriterionEvaluator.Ai).ToArray();
            var hasEvidence = false;
            var generalCriterionPassThreshold = CandidateScoringSettings.DefaultGeneralCriterionPassThreshold;
            IReadOnlyList<CandidateCriterionEvaluation> evaluations = Array.Empty<CandidateCriterionEvaluation>();

            if (aiCriteria.Length > 0)
            {
                CandidateEvaluationInput input;
                try
                {
                    input = await _inputBuilder.BuildAsync(
                        job.Title,
                        job.Description,
                        aiCriteria,
                        application.JobSeekerId,
                        application.CvSnapshotUrl,
                        application.CoverLetter,
                        portfolioMedia,
                        cancellationToken,
                        application,
                        reputationStats);
                    if (input.TextSources.Count > 0)
                        EnsureNoPersonalData(application, input);
                }
                catch (RegexMatchTimeoutException)
                {
                    // Text that cannot be masked in time is never sent, and trying again gives the same result.
                    throw new CandidateManualReviewException(CandidateManualReviewException.CvUnreadable);
                }

                if (teachingSchedule is not null)
                    input = input with { RequiredTeachingSchedule = teachingSchedule };

                hasEvidence = input.TextSources.Count > 0;
                if (hasEvidence)
                {
                    generalCriterionPassThreshold = (await _scoringSettingsRepository.GetAsync(cancellationToken))
                        .GeneralCriterionPassThreshold;
                    evaluations = await _evaluationClient.EvaluateAsync(input, cancellationToken)
                        ?? Array.Empty<CandidateCriterionEvaluation>();
                }
            }

            var byCriterion = evaluations
                .GroupBy(evaluation => evaluation.CriterionId)
                .ToDictionary(group => group.Key, group => group.Last());
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

            var evaluatedAtUtc = DateTime.UtcNow;
            var results = new List<ApplicationCriteriaResult>(criteria.Count);
            foreach (var criterion in criteria)
            {
                var plan = plans[criterion.Id];
                CandidateCriterionEvaluation? evaluation;
                if (plan.Evaluator != CriterionEvaluator.Ai)
                {
                    evaluation = PersonalCriterionEvaluator.Evaluate(criterion.Id, plan,
                        application.JobSeeker?.User?.DateOfBirth, application.JobSeeker?.Address, reputationStats, today);
                }
                else
                {
                    evaluation = byCriterion.GetValueOrDefault(criterion.Id);
                    if (evaluation is null || !Enum.IsDefined(evaluation.MatchStatus))
                    {
                        evaluation = new CandidateCriterionEvaluation(criterion.Id, CriteriaMatchStatus.Unknown,
                            hasEvidence
                                ? "Chưa đủ thông tin minh chứng trong hồ sơ để kết luận tiêu chí này."
                                : "Ứng viên chưa đính kèm CV, lời nhắn ứng tuyển hoặc minh chứng hồ sơ để đánh giá tiêu chí này.",
                            0m);
                    }
                    else
                    {
                        evaluation = _criterionScorer.Score(
                            criterion, evaluation, teachingSchedule, generalCriterionPassThreshold);
                    }
                }

                var reason = string.IsNullOrWhiteSpace(evaluation.AiReason)
                    ? "Đã đánh giá bởi hệ thống AI."
                    : evaluation.AiReason.Replace(CandidateTextRedactor.CandidatePlaceholder, "Ứng viên").Trim();
                results.Add(new ApplicationCriteriaResult
                {
                    ApplicationId = application.Id,
                    CriterionId = criterion.Id,
                    MatchStatus = evaluation.MatchStatus,
                    MatchPercentage = evaluation.MatchPercentage,
                    AiReason = reason.Length > 1000 ? reason[..1000] : reason,
                    EvaluatedAtUtc = evaluatedAtUtc
                });
            }

            return (evaluatedAtUtc, results);
        }

        private void EnsureNoPersonalData(Domain.Entities.Application application, CandidateEvaluationInput input)
        {
            var leaks = AiPayloadPrivacyGuard.FindLeaks(input, CandidateIdentity.From(application.JobSeeker));
            if (leaks.Count > 0)
            {
                _logger?.LogError("AI screening payload for application {ApplicationId} still held personal data ({Kinds}).",
                    application.Id, string.Join(",", leaks));
                throw new CandidateManualReviewException(CandidateManualReviewException.PersonalDataDetected);
            }

            _logger?.LogInformation(
                "AI screening payload for application {ApplicationId}: {Sources} text sources, {Characters} characters, removed {Removed}.",
                application.Id, input.TextSources.Count, input.TextSources.Sum(source => source.Text.Length),
                input.RedactionCounts is null ? "-" : string.Join(",", input.RedactionCounts.Select(pair => $"{pair.Key}={pair.Value}")));
        }
    }
}
