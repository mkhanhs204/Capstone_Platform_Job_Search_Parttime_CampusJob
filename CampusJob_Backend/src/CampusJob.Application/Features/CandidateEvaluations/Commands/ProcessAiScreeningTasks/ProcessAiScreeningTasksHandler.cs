using System.Text.Json;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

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

        public ProcessAiScreeningTasksHandler(
            IApplicationRepository applicationRepository,
            CandidateEvaluationInputBuilder inputBuilder,
            ICandidateEvaluationClient evaluationClient,
            IUnitOfWork unitOfWork)
        {
            _applicationRepository = applicationRepository;
            _inputBuilder = inputBuilder;
            _evaluationClient = evaluationClient;
            _unitOfWork = unitOfWork;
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

                try
                {
                    var criteriaInputs = app.Job.JobCandidateCriteria
                        .OrderBy(c => c.Id)
                        .Select(c => new CandidateCriterionInput(
                            c.Id,
                            c.CriterionName,
                            c.CriterionValue,
                            c.IsRequired))
                        .ToList();

                    var portfolioMedia = app.JobSeeker?.JobSeekerPortfolioMedia?.ToList()
                        ?? new List<JobSeekerPortfolioMedia>();

                    (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)? reputationStats = null;
                    if (!string.IsNullOrWhiteSpace(app.JobSeekerId))
                    {
                        try
                        {
                            var repMap = await _applicationRepository.GetCandidatesReputationStatsAsync(
                                [app.JobSeekerId],
                                cancellationToken);
                            if (repMap.TryGetValue(app.JobSeekerId, out var rep))
                            {
                                reputationStats = rep;
                            }
                        }
                        catch (NotSupportedException)
                        {
                            // Fallback cho in-memory fake repository trong unit test
                        }
                    }

                    // B2: Chuan bi du lieu dau vao (Full Profile + CV PDF + Portfolio + CoverLetter)
                    CandidateEvaluationInput evaluationInput;
                    try
                    {
                        evaluationInput = await _inputBuilder.BuildAsync(
                            app.Job.Title,
                            app.Job.Description,
                            criteriaInputs,
                            app.JobSeekerId,
                            app.CvSnapshotUrl,
                            app.CoverLetter,
                            portfolioMedia,
                            cancellationToken,
                            app,
                            reputationStats);
                    }
                    catch (InvalidDataException)
                    {
                        // Neu tai lieu dinh kem khong hop le/khong doc duoc, khong danh sap ngay neu van co ho so/CoverLetter/Caption
                        evaluationInput = BuildTextOnlyFallbackInput(
                            app.Job.Title,
                            app.Job.Description,
                            criteriaInputs,
                            app.CoverLetter,
                            portfolioMedia,
                            app,
                            reputationStats);
                    }

                    IReadOnlyList<CandidateCriterionEvaluation> aiEvaluations;

                    // Neu ung vien hoan toan khong co CV, khong co CoverLetter va khong co Portfolio -> Gan UNKNOWN 
                    if (evaluationInput.Documents.Count == 0 && evaluationInput.TextSources.Count == 0)
                    {
                        aiEvaluations = criteriaInputs
                            .Select(c => new CandidateCriterionEvaluation(
                                c.Id,
                                CriteriaMatchStatus.Unknown,
                                "Ứng viên chưa đính kèm CV, lời nhắn ứng tuyển hoặc minh chứng hồ sơ để đánh giá tiêu chí này."))
                            .ToList();
                    }
                    else
                    {
                        //B3): Goi Gemini AI danh gia theo tieu chi
                        aiEvaluations = await _evaluationClient.EvaluateAsync(evaluationInput, cancellationToken);
                    }

                    // B4: Chuan hoa du moi tieu chi cua Job & Idempotent Upsert
                    var evaluatedAtUtc = DateTime.UtcNow;

                    var aiByCriterionId = (aiEvaluations ?? Array.Empty<CandidateCriterionEvaluation>())
                        .GroupBy(e => e.CriterionId)
                        .ToDictionary(g => g.Key, g => g.Last());

                    var finalEntities = new List<ApplicationCriteriaResult>(criteriaInputs.Count);
                    foreach (var criterion in criteriaInputs)
                    {
                        if (aiByCriterionId.TryGetValue(criterion.Id, out var eval) &&
                            Enum.IsDefined(typeof(CriteriaMatchStatus), eval.MatchStatus))
                        {
                            var reason = string.IsNullOrWhiteSpace(eval.AiReason)
                                ? "Đã đánh giá bởi hệ thống AI."
                                : eval.AiReason.Trim();

                            finalEntities.Add(new ApplicationCriteriaResult
                            {
                                ApplicationId = app.Id,
                                CriterionId = criterion.Id,
                                MatchStatus = eval.MatchStatus,
                                MatchPercentage = CalculateCriterionPercentage(eval),
                                AiReason = reason.Length > 1000 ? reason[..1000] : reason,
                                EvaluatedAtUtc = evaluatedAtUtc
                            });
                        }
                        else
                        {
                            finalEntities.Add(new ApplicationCriteriaResult
                            {
                                ApplicationId = app.Id,
                                CriterionId = criterion.Id,
                                MatchStatus = CriteriaMatchStatus.Unknown,
                                MatchPercentage = 0m,
                                AiReason = "Chưa đủ thông tin minh chứng trong hồ sơ để kết luận tiêu chí này.",
                                EvaluatedAtUtc = evaluatedAtUtc
                            });
                        }
                    }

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
                var criteriaInputs = app.Job.JobCandidateCriteria
                    .OrderBy(c => c.Id)
                    .Select(c => new CandidateCriterionInput(
                        c.Id,
                        c.CriterionName,
                        c.CriterionValue,
                        c.IsRequired))
                    .ToList();

                var portfolioMedia = app.JobSeeker?.JobSeekerPortfolioMedia?.ToList()
                    ?? new List<JobSeekerPortfolioMedia>();

                (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)? reputationStats = null;
                if (!string.IsNullOrWhiteSpace(app.JobSeekerId))
                {
                    try
                    {
                        var repMap = await _applicationRepository.GetCandidatesReputationStatsAsync(
                            [app.JobSeekerId],
                            cancellationToken);
                        if (repMap.TryGetValue(app.JobSeekerId, out var rep))
                        {
                            reputationStats = rep;
                        }
                    }
                    catch (NotSupportedException)
                    {
                    }
                }

                CandidateEvaluationInput evaluationInput;
                try
                {
                    evaluationInput = await _inputBuilder.BuildAsync(
                        app.Job.Title,
                        app.Job.Description,
                        criteriaInputs,
                        app.JobSeekerId,
                        app.CvSnapshotUrl,
                        app.CoverLetter,
                        portfolioMedia,
                        cancellationToken,
                        app,
                        reputationStats);
                }
                catch (InvalidDataException)
                {
                    evaluationInput = BuildTextOnlyFallbackInput(
                        app.Job.Title,
                        app.Job.Description,
                        criteriaInputs,
                        app.CoverLetter,
                        portfolioMedia,
                        app,
                        reputationStats);
                }

                IReadOnlyList<CandidateCriterionEvaluation> aiEvaluations;
                if (evaluationInput.Documents.Count == 0 && evaluationInput.TextSources.Count == 0)
                {
                    aiEvaluations = criteriaInputs
                        .Select(c => new CandidateCriterionEvaluation(
                            c.Id,
                            CriteriaMatchStatus.Unknown,
                            "Ứng viên chưa đính kèm CV, lời nhắn ứng tuyển hoặc minh chứng hồ sơ để đánh giá tiêu chí này."))
                        .ToList();
                }
                else
                {
                    aiEvaluations = await _evaluationClient.EvaluateAsync(evaluationInput, cancellationToken);
                }

                var evaluatedAtUtc = DateTime.UtcNow;
                var aiByCriterionId = (aiEvaluations ?? Array.Empty<CandidateCriterionEvaluation>())
                    .GroupBy(e => e.CriterionId)
                    .ToDictionary(g => g.Key, g => g.Last());

                var finalEntities = new List<ApplicationCriteriaResult>(criteriaInputs.Count);
                foreach (var criterion in criteriaInputs)
                {
                    if (aiByCriterionId.TryGetValue(criterion.Id, out var eval) &&
                        Enum.IsDefined(typeof(CriteriaMatchStatus), eval.MatchStatus))
                    {
                        var reason = string.IsNullOrWhiteSpace(eval.AiReason)
                            ? "Đã đánh giá toàn bộ hồ sơ bởi hệ thống AI."
                            : eval.AiReason.Trim();

                        finalEntities.Add(new ApplicationCriteriaResult
                        {
                            ApplicationId = app.Id,
                            CriterionId = criterion.Id,
                            MatchStatus = eval.MatchStatus,
                            MatchPercentage = CalculateCriterionPercentage(eval),
                            AiReason = reason.Length > 1000 ? reason[..1000] : reason,
                            EvaluatedAtUtc = evaluatedAtUtc
                        });
                    }
                    else
                    {
                        finalEntities.Add(new ApplicationCriteriaResult
                        {
                            ApplicationId = app.Id,
                            CriterionId = criterion.Id,
                            MatchStatus = CriteriaMatchStatus.Unknown,
                            MatchPercentage = 0m,
                            AiReason = "Chưa đủ thông tin minh chứng trong toàn bộ hồ sơ để kết luận tiêu chí này.",
                            EvaluatedAtUtc = evaluatedAtUtc
                        });
                    }
                }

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
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ApplyRetryOrTerminalFailure(taskEntity, ex, DateTime.UtcNow);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                return Result<bool>.Success(false);
            }
        }

        private static decimal CalculateCriterionPercentage(CandidateCriterionEvaluation evaluation)
        {
            var percentage = evaluation.MatchStatus switch
            {
                CriteriaMatchStatus.Match => Math.Clamp(evaluation.MatchPercentage ?? 100m, 60m, 100m),
                CriteriaMatchStatus.NoMatch => Math.Clamp(evaluation.MatchPercentage ?? 0m, 0m, 59m),
                _ => 0m
            };

            // Apply the same scale to valid IELTS bands across candidates evaluated in separate requests.
            if (evaluation.CandidateIeltsBand is decimal band && band is >= 0 and <= 9 && band % 0.5m == 0)
            {
                percentage = evaluation.MatchStatus switch
                {
                    CriteriaMatchStatus.Match => 60m + 40m * band / 9m,
                    CriteriaMatchStatus.NoMatch => 59m * band / 9m,
                    _ => 0m
                };
            }

            return Math.Round(percentage, 2, MidpointRounding.AwayFromZero);
        }

        private static CandidateEvaluationInput BuildTextOnlyFallbackInput(
            string jobTitle,
            string jobDescription,
            IReadOnlyList<CandidateCriterionInput> criteria,
            string? coverLetter,
            IReadOnlyList<JobSeekerPortfolioMedia> portfolioMedia,
            Domain.Entities.Application? application = null,
            (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)? reputationStats = null)
        {
            var textSources = new List<CandidateTextSource>();
            textSources.AddRange(CandidateEvaluationInputBuilder.BuildProfileTextSources(application, reputationStats));

            if (!string.IsNullOrWhiteSpace(coverLetter))
            {
                textSources.Add(new CandidateTextSource("cover-letter", coverLetter.Trim()));
            }

            foreach (var media in portfolioMedia.OrderBy(m => m.DisplayOrder).ThenBy(m => m.Id))
            {
                if (!string.IsNullOrWhiteSpace(media.Caption))
                {
                    textSources.Add(new CandidateTextSource($"portfolio:{media.Id}:caption", media.Caption.Trim()));
                }
                else if (media.MediaType == PortfolioMediaType.Link &&
                         !string.IsNullOrWhiteSpace(media.MediaUrl))
                {
                    textSources.Add(new CandidateTextSource(
                        $"portfolio:{media.Id}:link",
                        $"Liên kết dự án Portfolio: {media.MediaUrl.Trim()}"));
                }
            }

            return new CandidateEvaluationInput(
                JobTitle: jobTitle,
                JobDescription: jobDescription,
                Criteria: criteria,
                TextSources: textSources,
                Documents: Array.Empty<CandidateDocument>());
        }
    }
}
