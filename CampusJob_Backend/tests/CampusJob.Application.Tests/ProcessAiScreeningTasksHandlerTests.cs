using System.Net;
using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.CandidateEvaluations.Commands.ProcessAiScreeningTasks;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class ProcessAiScreeningTasksHandlerTests
{
    [Fact]
    public async Task HandleAsync_NormalizesAiReasonsBeforePersistingThem()
    {
        var harness = new ScreeningTestHarness();
        var application = harness.SeedPendingApplicationWithCriteria();
        harness.EvaluationClient.NextResult =
        [
            new CandidateCriterionEvaluation(101, CriteriaMatchStatus.Match, "   ", 90m),
            new CandidateCriterionEvaluation(102, CriteriaMatchStatus.Match, new string('x', 1001), 90m)
        ];

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        var evaluations = harness.Repository.GetSavedResults(application.Id);
        Assert.Equal("Đã đánh giá bởi hệ thống AI.", Assert.Single(evaluations, item => item.CriterionId == 101).AiReason);
        Assert.Equal(new string('x', 1000), Assert.Single(evaluations, item => item.CriterionId == 102).AiReason);
        Assert.Equal(AiScreeningTaskStatus.Completed, application.AiScreeningTask!.Status);
    }

    [Fact]
    public async Task HandleAsync_FallsBackToUnknownForAllCriteria_WhenAiReturnsNoResults()
    {
        var harness = new ScreeningTestHarness();
        var application = harness.SeedPendingApplicationWithCriteria();
        harness.EvaluationClient.NextResult = null!;

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        var evaluations = harness.Repository.GetSavedResults(application.Id);
        Assert.Equal(2, evaluations.Count);
        Assert.All(evaluations, item => Assert.Equal(CriteriaMatchStatus.Unknown, item.MatchStatus));
        Assert.Equal(ApplicationStatus.Pending, application.Status);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnZero_WhenNoEligibleTasksExist()
    {
        var harness = new ScreeningTestHarness();

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(0, harness.EvaluationClient.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Screening_UsesConfiguredGeneralPassThresholdInBothFlows(bool manualReevaluation)
    {
        var harness = new ScreeningTestHarness();
        harness.ScoringSettings.Settings = new CandidateScoringSettings(
            PriorityReviewThreshold: 95, GeneralCriterionPassThreshold: 10);
        var application = harness.SeedPendingApplicationWithCriteria();
        var criterion = application.Job!.JobCandidateCriteria.First(item => item.Id == 101);
        criterion.CriterionName = "Ca làm";
        criterion.CriterionValue = "Làm được ca tối thứ Sáu";
        harness.EvaluationClient.NextResult =
        [
            new(101, CriteriaMatchStatus.NoMatch, "Có thể làm một phần ca tối thứ Sáu.", 50m),
            new(102, CriteriaMatchStatus.Match, "Mức độ phù hợp về kinh nghiệm pha chế thấp.", 9m)
        ];

        if (manualReevaluation)
            Assert.True((await harness.Handler.ReEvaluateApplicationAsync(application.Id)).Value);
        else
            Assert.Equal(1, (await harness.Handler.HandleAsync("worker-1")).Value);

        var results = harness.Repository.GetSavedResults(application.Id);
        var matched = Assert.Single(results, item => item.CriterionId == 101);
        var unmatched = Assert.Single(results, item => item.CriterionId == 102);
        Assert.Equal(CriteriaMatchStatus.Match, matched.MatchStatus);
        Assert.Equal(50m, matched.MatchPercentage);
        Assert.Equal(CriteriaMatchStatus.NoMatch, unmatched.MatchStatus);
        Assert.Equal(9m, unmatched.MatchPercentage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Screening_UsesTheIeltsBandToRankCandidatesWhoBothMatch(bool manualReevaluation)
    {
        async Task<decimal?> ScreenCandidateAsync(decimal band)
        {
            var harness = new ScreeningTestHarness();
            var app = harness.SeedPendingApplicationWithCriteria(coverLetter: $"IELTS Speaking {band:0.0}.");
            app.Job!.JobCandidateCriteria =
            [
                new JobCandidateCriterion
                {
                    Id = 101, JobId = app.JobId, CriterionName = "Tiếng Anh", CriterionValue = "Giao tiếp", IsRequired = true
                }
            ];
            harness.EvaluationClient.NextResult =
            [
                new CandidateCriterionEvaluation(101, CriteriaMatchStatus.Match, "Đáp ứng tiếng Anh giao tiếp.", 100m, band)
            ];

            if (manualReevaluation)
                Assert.True((await harness.Handler.ReEvaluateApplicationAsync(app.Id)).Value);
            else
                Assert.Equal(1, (await harness.Handler.HandleAsync("worker-1")).Value);

            return Assert.Single(harness.Repository.GetSavedResults(app.Id)).MatchPercentage;
        }

        Assert.Equal(100m, await ScreenCandidateAsync(9.0m));
        Assert.Equal(97.78m, await ScreenCandidateAsync(8.5m));
    }

    [Fact]
    public async Task Screening_UsesExplicitMathGradeAndIgnoresIeltsForUnrelatedCriteria()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        var criterion = app.Job!.JobCandidateCriteria.First();
        criterion.CriterionName = "Nền tảng kiến thức môn Toán";
        criterion.CriterionValue = "Điểm thi THPT môn Toán từ 8,0 hoặc có thành tích học tập tốt.";
        harness.EvaluationClient.NextResult =
        [
            new(101, CriteriaMatchStatus.Match, "Toán THPT 8,8 và IELTS 7,5.", 100m, 7.5m, 8.8m),
            new(102, CriteriaMatchStatus.Match, "Có kinh nghiệm.", 75m, 7.5m)
        ];

        await harness.Handler.HandleAsync();

        var results = harness.Repository.GetSavedResults(app.Id);
        Assert.Equal(88m, results.Single(item => item.CriterionId == 101).MatchPercentage);
        Assert.Equal(75m, results.Single(item => item.CriterionId == 102).MatchPercentage);
        Assert.Equal(83.67m, CandidateMatchPercentage.Calculate(app.AiScreeningTask!.Status,
            app.Job.JobCandidateCriteria, results.ToDictionary(item => item.CriterionId)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Screening_ScoresTutorRubricFromEvidenceInBothFlows(bool manualReevaluation)
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        var job = app.Job!;
        job.Title = "Gia sư Toán THCS 1–1";
        job.JobCandidateCriteria =
        [
            new() { Id = 101, CriterionName = "Nền tảng Toán", CriterionValue = "Điểm Toán THPT từ 8,0", IsRequired = true },
            new() { Id = 102, CriterionName = "Kinh nghiệm THCS", CriterionValue = "Đã từng kèm Toán THCS", IsRequired = true },
            new() { Id = 103, CriterionName = "Phương pháp giảng dạy", CriterionValue = "Phương pháp kèm Toán" },
            new() { Id = 104, CriterionName = "Lịch dạy", CriterionValue = "T2, T4, T6 từ 19h đến 21h" },
            new() { Id = 105, CriterionName = "Thời gian cam kết", CriterionValue = "Ít nhất 3 tháng" }
        ];
        harness.EvaluationClient.NextResult =
        [
            new(101, CriteriaMatchStatus.Match, "Toán THPT 8,8.", 100m, 7.5m, 8.8m),
            new(102, CriteriaMatchStatus.Match, "Đăng ký nhận lớp 6.", 100m),
            new(103, CriteriaMatchStatus.Match, "Hướng dẫn làm bài tập cơ bản.", 100m,
                TutoringEvidence: new(null, null, false, null, null, null)),
            new(104, CriteriaMatchStatus.Match, "Rảnh ba buổi.", 100m,
                TutoringEvidence: new(null, null, null, [1, 3, 5], null, null)),
            new(105, CriteriaMatchStatus.Match, "Cam kết ít nhất 4 tháng.", 100m,
                TutoringEvidence: new(null, null, null, null, 4m, null))
        ];

        if (manualReevaluation)
            Assert.True((await harness.Handler.ReEvaluateApplicationAsync(app.Id)).Value);
        else
            Assert.Equal(1, (await harness.Handler.HandleAsync()).Value);

        var results = harness.Repository.GetSavedResults(app.Id).ToDictionary(item => item.CriterionId);
        Assert.Equal(new decimal?[] { 88m, 0m, 70m, 100m, 100m },
            results.Values.OrderBy(item => item.CriterionId).Select(item => item.MatchPercentage));
        Assert.Equal(CriteriaMatchStatus.Unknown, results[102].MatchStatus);
        Assert.Equal(new[] { 1, 3, 5 }, harness.EvaluationClient.LastInput!.RequiredTeachingSchedule!.IsoDays);

        var percentage = CandidateMatchPercentage.Calculate(app.AiScreeningTask!.Status, job.JobCandidateCriteria, results);
        Assert.Equal(63.71m, percentage);
        Assert.Equal("NEEDS_VERIFICATION", CandidateMatchPercentage.GetRecommendation(
            app.AiScreeningTask.Status, percentage, job.JobCandidateCriteria, results));
    }

    [Theory]
    [InlineData(false, new[] { 1, 3, 5 }, 2, 3, CriteriaMatchStatus.NoMatch)]
    [InlineData(true, new int[] { }, 2, 3, CriteriaMatchStatus.NoMatch)]
    [InlineData(false, new[] { 2, 4 }, 4, null, CriteriaMatchStatus.NoMatch)]
    [InlineData(false, new[] { 2, 4, 6 }, 2, 2, CriteriaMatchStatus.NoMatch)]
    [InlineData(false, new[] { 2, 4, 6 }, 2, 3, CriteriaMatchStatus.Unknown)]
    [InlineData(false, null, 3, null, CriteriaMatchStatus.Unknown)]
    [InlineData(false, new[] { 2, 4, 6 }, 3, null, CriteriaMatchStatus.Match)]
    public async Task Screening_RequiresEvidenceForTheFixedTeachingSchedule(
        bool manuallyReevaluate, int[]? availableDays, int minimumMonths, int? maximumMonths,
        CriteriaMatchStatus expectedStatus)
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        var job = app.Job!;
        job.Title = "Gia sư Toán";
        job.JobType = JobType.RecurringParttime;
        job.JobCandidateCriteria =
        [
            new()
            {
                Id = 101, CriterionName = "Cam kết lịch dạy cố định", IsRequired = true,
                CriterionValue = "Sắp xếp được lịch dạy cố định theo đúng khung giờ đã đăng ký tối thiểu 3 tháng."
            }
        ];
        app.JobTimeSlotId = null;
        app.JobRecurringShift = new JobRecurringShift
        {
            Id = 4, ShiftName = "Ca tối T2 - T4 - T6", DaysOfWeek = "[2,4,6]",
            StartTime = TimeSpan.FromHours(19), EndTime = TimeSpan.FromHours(21),
            StartDate = new DateOnly(2026, 12, 14), EndDate = new DateOnly(2027, 3, 14)
        };
        app.JobRecurringShiftId = app.JobRecurringShift.Id;
        harness.EvaluationClient.NextResult =
        [
            new(101, CriteriaMatchStatus.Match, "Có thể dạy theo lịch cố định.", 60m,
                TutoringEvidence: new(null, null, null, availableDays, minimumMonths, maximumMonths))
        ];

        if (manuallyReevaluate)
            Assert.True((await harness.Handler.ReEvaluateApplicationAsync(app.Id)).Value);
        else
            Assert.Equal(1, (await harness.Handler.HandleAsync()).Value);

        var evaluation = Assert.Single(harness.Repository.GetSavedResults(app.Id));
        Assert.Equal(expectedStatus, evaluation.MatchStatus);
        Assert.Equal(expectedStatus == CriteriaMatchStatus.Match ? 60m : 0m, evaluation.MatchPercentage);
        Assert.Equal(new[] { 2, 4, 6 }, harness.EvaluationClient.LastInput!.RequiredTeachingSchedule!.IsoDays);
    }

    [Fact]
    public async Task Screening_SendsConfiguredWeekdaysInsteadOfMisleadingShiftName()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        app.Job!.JobType = JobType.RecurringParttime;
        app.JobSeeker!.SelfIntroduction = "Tôi có thể trao đổi về lịch.";
        app.JobTimeSlotId = null;
        app.JobRecurringShift = new JobRecurringShift
        {
            Id = 4,
            ShiftName = "Ca tối T2 - T4 - T6",
            DaysOfWeek = "[2,4,6]",
            StartTime = TimeSpan.FromHours(19),
            EndTime = TimeSpan.FromHours(21),
            StartDate = new DateOnly(2026, 12, 14),
            EndDate = new DateOnly(2027, 3, 14)
        };
        app.JobRecurringShiftId = app.JobRecurringShift.Id;

        await harness.Handler.HandleAsync();

        var schedule = Assert.Single(harness.EvaluationClient.LastInput!.TextSources,
            source => source.SourceId == "profile:schedule-and-shift");
        Assert.Contains("Thứ Ba, Thứ Năm, Thứ Bảy", schedule.Text);
        Assert.DoesNotContain("T2 - T4 - T6", schedule.Text);
    }

    [Fact]
    public async Task HandleAsync_HappyPath_ShouldEvaluateAndPersistCriteriaResults_AndMarkTaskCompleted_WithoutChangingApplicationStatus()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();

        harness.EvaluationClient.NextResult =
        [
            new CandidateCriterionEvaluation(101, CriteriaMatchStatus.Match, "Ứng viên có chứng chỉ TOEIC 750 trong CV.", 90m),
            new CandidateCriterionEvaluation(102, CriteriaMatchStatus.NoMatch, "Chưa có kinh nghiệm pha chế thực tế.", 45m)
        ];

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Equal(1, harness.EvaluationClient.Calls);

        // Kiem tra trang thai AiScreeningTask chuyen sang COMPLETED
        Assert.Equal(AiScreeningTaskStatus.Completed, app.AiScreeningTask!.Status);
        Assert.NotNull(app.AiScreeningTask.CompletedAtUtc);
        Assert.Null(app.AiScreeningTask.LockedUntil);
        Assert.Null(app.AiScreeningTask.LastError);

        // BR-23: Tuyet doi khong tu y chuyen trang thai Application
        Assert.Equal(ApplicationStatus.Pending, app.Status);

        // Kiem tra ket qua luu xuong bang application_criteria_results
        var savedResults = harness.Repository.GetSavedResults(app.Id);
        Assert.Equal(2, savedResults.Count);
        Assert.Contains(savedResults, r => r.CriterionId == 101 && r.MatchStatus == CriteriaMatchStatus.Match);
        Assert.Contains(savedResults, r => r.CriterionId == 102 && r.MatchStatus == CriteriaMatchStatus.NoMatch);
    }

    [Fact]
    public async Task HandleAsync_IdempotentUpsert_ShouldUpdateExistingCriterionResult_WithoutCreatingDuplicates()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();

        // Gia lap da co san ket qua tu lan chay truoc
        await harness.Repository.UpsertApplicationCriteriaResultsAsync(app.Id,
        [
            new ApplicationCriteriaResult
            {
                ApplicationId = app.Id,
                CriterionId = 101,
                MatchStatus = CriteriaMatchStatus.Unknown,
                AiReason = "Kết quả cũ",
                EvaluatedAtUtc = DateTime.UtcNow.AddMinutes(-10)
            }
        ]);

        harness.EvaluationClient.NextResult =
        [
            new CandidateCriterionEvaluation(101, CriteriaMatchStatus.Match, "Đã cập nhật: TOEIC 800.", 87.5m),
            new CandidateCriterionEvaluation(102, CriteriaMatchStatus.Match, "Đã có 1 năm kinh nghiệm Barista.")
        ];

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        var savedResults = harness.Repository.GetSavedResults(app.Id);
        Assert.Equal(2, savedResults.Count);

        var updated101 = Assert.Single(savedResults, r => r.CriterionId == 101);
        Assert.Equal(CriteriaMatchStatus.Match, updated101.MatchStatus);
        Assert.Equal(87.5m, updated101.MatchPercentage);
        Assert.Equal("Đã cập nhật: TOEIC 800.", updated101.AiReason);
    }

    [Fact]
    public async Task HandleAsync_ShouldDefaultMissingCriterionOutcomeToUnknown_WhenAiOmitsCriterion()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();

        // AI chi tra ve ket qua cho tieu chi 101, bo sot tieu chi 102
        harness.EvaluationClient.NextResult =
        [
            new CandidateCriterionEvaluation(101, CriteriaMatchStatus.Match, "Đạt tiêu chí 101.")
        ];

        await harness.Handler.HandleAsync("worker-1");

        var savedResults = harness.Repository.GetSavedResults(app.Id);
        Assert.Equal(2, savedResults.Count);

        var fallback102 = Assert.Single(savedResults, r => r.CriterionId == 102);
        Assert.Equal(CriteriaMatchStatus.Unknown, fallback102.MatchStatus);
        Assert.False(string.IsNullOrWhiteSpace(fallback102.AiReason));
        Assert.Equal(AiScreeningTaskStatus.Completed, app.AiScreeningTask!.Status);
    }

    [Fact]
    public async Task HandleAsync_ShouldRecordUnknownWithoutCallingGemini_WhenCandidateHasNoDocumentsAndNoText()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria(cvSnapshotUrl: null, coverLetter: "   ");

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Equal(0, harness.EvaluationClient.Calls);
        Assert.Equal(AiScreeningTaskStatus.Completed, app.AiScreeningTask!.Status);

        var savedResults = harness.Repository.GetSavedResults(app.Id);
        Assert.Equal(2, savedResults.Count);
        Assert.All(savedResults, r => Assert.Equal(CriteriaMatchStatus.Unknown, r.MatchStatus));
    }

    [Theory]
    [InlineData(false, false, "CV_UNAVAILABLE")]
    [InlineData(true, false, "CV_UNAVAILABLE")]
    [InlineData(false, true, "CV_UNREADABLE")]
    [InlineData(true, true, "CV_UNREADABLE")]
    public async Task Screening_HandsAnUnreadableCvToTheRecruiterWithoutCallingTheAi(
        bool manualReevaluation, bool scanned, string reason)
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        if (scanned)
            harness.TextExtractor.Text = null;
        else
            harness.DocumentReader.Failure = new InvalidDataException("URL tài liệu không hợp lệ.");

        if (manualReevaluation)
            Assert.False((await harness.Handler.ReEvaluateApplicationAsync(app.Id)).Value);
        else
            Assert.Equal(1, (await harness.Handler.HandleAsync("worker-1")).Value);

        Assert.Equal(0, harness.EvaluationClient.Calls);
        Assert.Empty(harness.Repository.GetSavedResults(app.Id));
        Assert.Equal(AiScreeningTaskStatus.ManualReview, app.AiScreeningTask!.Status);
        Assert.Equal(reason, app.AiScreeningTask.LastError);
        Assert.Equal(0, app.AiScreeningTask.RetryCount);
        Assert.Null(app.AiScreeningTask.NextRetryAtUtc);
        Assert.Null(app.AiScreeningTask.LockedUntil);
    }

    [Fact]
    public async Task HandleAsync_RetriesWhenTheCvCannotBeDownloadedRightNow()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        harness.DocumentReader.Failure = new HttpRequestException("timeout", null, HttpStatusCode.BadGateway);

        await harness.Handler.HandleAsync("worker-1");

        Assert.Equal(0, harness.EvaluationClient.Calls);
        Assert.Equal(AiScreeningTaskStatus.Pending, app.AiScreeningTask!.Status);
        Assert.Equal(1, app.AiScreeningTask.RetryCount);
    }

    [Fact]
    public async Task HandleAsync_JudgesPersonalCriteriaItselfAndSendsTheAiOnlyTheRest()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        app.JobSeeker.User = new User { Id = "seeker-1", DateOfBirth = new DateOnly(2004, 5, 15) };
        app.Job.JobCandidateCriteria.Add(new JobCandidateCriterion { Id = 103, JobId = 10, CriterionName = "Độ tuổi", CriterionValue = "18 - 25", IsRequired = true });
        app.Job.JobCandidateCriteria.Add(new JobCandidateCriterion { Id = 104, JobId = 10, CriterionName = "Giới tính", CriterionValue = "Nữ" });

        await harness.Handler.HandleAsync("worker-1");

        Assert.Equal([101L, 102L], harness.EvaluationClient.LastInput!.Criteria.Select(criterion => criterion.Id));
        var saved = harness.Repository.GetSavedResults(app.Id).ToDictionary(result => result.CriterionId);
        Assert.Equal(CriteriaMatchStatus.Match, saved[103].MatchStatus);
        Assert.Equal(100m, saved[103].MatchPercentage);
        Assert.Equal(CriteriaMatchStatus.Unknown, saved[104].MatchStatus);
        Assert.Equal(PersonalCriterionEvaluator.RecruiterReason, saved[104].AiReason);
        Assert.Equal(AiScreeningTaskStatus.Completed, app.AiScreeningTask!.Status);
    }

    [Fact]
    public async Task HandleAsync_ReadsAndSendsNothingWhenNoCriterionNeedsTheAi()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        app.Job.JobCandidateCriteria =
        [
            new JobCandidateCriterion { Id = 104, JobId = 10, CriterionName = "Giới tính", CriterionValue = "Nữ" },
            new JobCandidateCriterion { Id = 105, JobId = 10, CriterionName = "Uy tín", CriterionValue = "Không vắng ca" }
        ];
        harness.TextExtractor.Text = null;

        await harness.Handler.HandleAsync("worker-1");

        Assert.Equal(0, harness.DocumentReader.CvReads);
        Assert.Equal(0, harness.EvaluationClient.Calls);
        Assert.Equal(2, harness.Repository.GetSavedResults(app.Id).Count);
        Assert.Equal(AiScreeningTaskStatus.Completed, app.AiScreeningTask!.Status);
    }

    [Fact]
    public async Task HandleAsync_HandsOverWhenMaskingTakesTooLong()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        harness.TextExtractor.Failure = new System.Text.RegularExpressions.RegexMatchTimeoutException();

        await harness.Handler.HandleAsync("worker-1");

        Assert.Equal(0, harness.EvaluationClient.Calls);
        Assert.Equal(AiScreeningTaskStatus.ManualReview, app.AiScreeningTask!.Status);
    }

    [Fact]
    public async Task HandleAsync_DoesNotCallTheAiWhenPersonalDataSurvivesMasking()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria(cvSnapshotUrl: null);
        // A name broken up with slashes slips past the masking, and the final check has to stop it.
        app.JobSeeker.User = new User { Id = "seeker-1", FullName = "Nguyễn Văn Minh" };
        app.CoverLetter = "Nguyễn / Văn / Minh";

        await harness.Handler.HandleAsync("worker-1");

        Assert.Equal(0, harness.EvaluationClient.Calls);
        Assert.Equal(AiScreeningTaskStatus.ManualReview, app.AiScreeningTask!.Status);
        Assert.Equal("PERSONAL_DATA_DETECTED", app.AiScreeningTask.LastError);
    }

    [Fact]
    public async Task HandleAsync_RollsBackAndSchedulesRetry_WhenSavingEvaluationsFails()
    {
        var harness = new ScreeningTestHarness();
        var application = harness.SeedPendingApplicationWithCriteria();
        harness.Repository.UpsertFailure = new InvalidOperationException("Unable to save evaluations");

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(1, harness.UnitOfWork.RollbackCalls);
        Assert.Empty(harness.Repository.GetSavedResults(application.Id));
        Assert.Equal(ApplicationStatus.Pending, application.Status);
        var task = application.AiScreeningTask!;
        Assert.Equal(AiScreeningTaskStatus.Pending, task.Status);
        Assert.Equal(1, task.RetryCount);
        Assert.NotNull(task.NextRetryAtUtc);
        Assert.Null(task.CompletedAtUtc);
    }

    [Fact]
    public async Task HandleAsync_PropagatesWorkerCancellationWithoutSchedulingRetry()
    {
        var harness = new ScreeningTestHarness();
        var application = harness.SeedPendingApplicationWithCriteria();
        using var cancellation = new CancellationTokenSource();
        harness.EvaluationClient.OnEvaluate = cancellation.Cancel;
        harness.EvaluationClient.Failure = new OperationCanceledException(cancellation.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            harness.Handler.HandleAsync("worker-1", cancellationToken: cancellation.Token));

        Assert.Empty(harness.Repository.GetSavedResults(application.Id));
        Assert.Equal(0, application.AiScreeningTask!.RetryCount);
        Assert.Null(application.AiScreeningTask.NextRetryAtUtc);
    }

    [Fact]
    public void SanitizeErrorMessage_ClassifiesProviderTimeoutWithoutExposingTheRequestUrl()
    {
        var error = new TimeoutException("Timed out at https://example.test/path?private=value");

        var message = ProcessAiScreeningTasksHandler.SanitizeErrorMessage(error);

        Assert.StartsWith("AI_PROVIDER_TIMEOUT", message);
        Assert.Contains("[REDACTED_URL]", message);
        Assert.DoesNotContain("private=value", message);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 2, 5)]
    [InlineData(2, 3, 15)]
    public async Task HandleAsync_TransientFailure_ShouldScheduleRetryAt1_5_15Minutes_AndSanitizePiiInLastError(
        int initialRetryCount,
        int expectedRetryCount,
        int expectedDelayMinutes)
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        app.AiScreeningTask!.RetryCount = initialRetryCount;

        harness.EvaluationClient.Failure = new HttpRequestException(
            "Gemini error for candidate student.test@fpt.edu.vn phone +84987654321 at https://api.cloudinary.com/v1_1/demo/raw/download?sig=secret",
            null,
            HttpStatusCode.TooManyRequests);

        var beforeUtc = DateTime.UtcNow;
        var result = await harness.Handler.HandleAsync("worker-1");
        var afterUtc = DateTime.UtcNow;

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);

        var task = app.AiScreeningTask!;
        Assert.Equal(AiScreeningTaskStatus.Pending, task.Status);
        Assert.Equal(expectedRetryCount, task.RetryCount);
        Assert.Null(task.LockedUntil);
        Assert.NotNull(task.NextRetryAtUtc);
        Assert.InRange(
            task.NextRetryAtUtc!.Value,
            beforeUtc.AddMinutes(expectedDelayMinutes).AddSeconds(-2),
            afterUtc.AddMinutes(expectedDelayMinutes).AddSeconds(2));

        // Kiem tra PII da bi an khoi LastError
        Assert.NotNull(task.LastError);
        Assert.DoesNotContain("student.test@fpt.edu.vn", task.LastError);
        Assert.DoesNotContain("84987654321", task.LastError);
        Assert.DoesNotContain("sig=secret", task.LastError);
        Assert.Contains("[REDACTED_EMAIL]", task.LastError);
        Assert.Contains("[REDACTED_PHONE]", task.LastError);
        Assert.Contains("[REDACTED_URL]", task.LastError);

        // Don ung tuyen van giu nguyen PENDING
        Assert.Equal(ApplicationStatus.Pending, app.Status);
    }

    [Fact]
    public async Task HandleAsync_ExhaustedRetries_ShouldTransitionTaskToFailed_AndKeepApplicationPending()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        app.AiScreeningTask!.RetryCount = ProcessAiScreeningTasksHandler.MaxRetryCount; // Da thu 3 lan

        harness.EvaluationClient.Failure = new JsonException("Malformed JSON from provider");

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);

        var task = app.AiScreeningTask!;
        Assert.Equal(AiScreeningTaskStatus.Failed, task.Status);
        Assert.Equal(4, task.RetryCount);
        Assert.Null(task.NextRetryAtUtc);
        Assert.Null(task.LockedUntil);
        Assert.NotNull(task.CompletedAtUtc);
        Assert.Equal(ApplicationStatus.Pending, app.Status);
    }

    [Fact]
    public async Task HandleAsync_StaleLockRecovery_ShouldReclaimExpiredProcessingTask_AndCompleteIt()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();

        // Gia lap Worker cu dang PROCESSING nhung da qua han LockedUntil 5 phut truoc
        app.AiScreeningTask!.Status = AiScreeningTaskStatus.Processing;
        app.AiScreeningTask.WorkerId = "crashed-worker";
        app.AiScreeningTask.LockedUntil = DateTime.UtcNow.AddMinutes(-5);

        harness.EvaluationClient.NextResult =
        [
            new CandidateCriterionEvaluation(101, CriteriaMatchStatus.Match, "Đạt 101"),
            new CandidateCriterionEvaluation(102, CriteriaMatchStatus.Match, "Đạt 102")
        ];

        var result = await harness.Handler.HandleAsync("recovery-worker");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Equal(AiScreeningTaskStatus.Completed, app.AiScreeningTask.Status);
        Assert.Equal("recovery-worker", app.AiScreeningTask.WorkerId);
    }

    [Fact]
    public async Task HandleAsync_ShouldSkipAiCallAndCompleteTask_WhenApplicationIsWithdrawn()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        app.ChangeStatus(ApplicationStatus.Withdrawn);

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Equal(0, harness.EvaluationClient.Calls);
        Assert.Equal(AiScreeningTaskStatus.Completed, app.AiScreeningTask!.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HandleAsync_NeverReadsAProfileWithoutConsent(bool manualReevaluation)
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria();
        app.AiConsentAtUtc = null;

        if (manualReevaluation)
            Assert.False((await harness.Handler.ReEvaluateApplicationAsync(app.Id)).Value);
        else
            Assert.Equal(0, (await harness.Handler.HandleAsync("worker-1")).Value);

        Assert.Equal(0, harness.EvaluationClient.Calls);
        Assert.Equal(0, harness.DocumentReader.CvReads);
        Assert.Equal(AiScreeningTaskStatus.Pending, app.AiScreeningTask!.Status);
    }

    [Fact]
    public async Task HandleAsync_DoesNotReadTheProfileCvWhenNoneWasAttached()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria(cvSnapshotUrl: null);
        app.JobSeeker.JobSeekerCv = new JobSeekerCv { JobSeekerId = "seeker-1", FileUrl = "profile-cv-ref" };

        await harness.Handler.HandleAsync("worker-1");

        Assert.Equal(0, harness.DocumentReader.CvReads);
    }

    [Fact]
    public async Task HandleAsync_SendsTheProfileWithoutAnyPersonalData()
    {
        var harness = new ScreeningTestHarness();
        var app = harness.SeedPendingApplicationWithCriteria(cvSnapshotUrl: null, coverLetter: null);
        app.JobSeeker.User = new User
        {
            Id = "seeker-1",
            FullName = "Nguyễn Văn Minh",
            Gender = Gender.Male,
            DateOfBirth = new DateOnly(2004, 5, 15)
        };
        app.JobSeeker.Address = "Quận Cầu Giấy, Hà Nội";
        app.JobSeeker.SelfIntroduction = "Sinh viên năm 3 năng động, chịu khó.";
        app.JobSeeker.JobSeekerSkills =
        [
            new JobSeekerSkill
            {
                JobSeekerId = "seeker-1",
                SkillId = 1,
                ProficiencyLevel = ProficiencyLevel.Advanced,
                Skill = new Skill { Id = 1, Name = "Pha chế Espresso" }
            }
        ];
        app.JobSeeker.WorkExperiences =
        [
            JobSeekerWorkExperience.Create(
                "seeker-1",
                "Barista Part-time",
                "Highlands Coffee",
                EmploymentType.PartTime,
                new DateOnly(2025, 1, 1),
                new DateOnly(2025, 8, 1),
                false,
                "Ca tối 18:00 - 22:00",
                "Pha chế đồ uống và thu ngân.",
                DateTime.UtcNow)
        ];

        harness.EvaluationClient.NextResult =
        [
            new CandidateCriterionEvaluation(101, CriteriaMatchStatus.NoMatch, "Hồ sơ ứng viên Nguyễn Văn Minh (Nam, sinh năm 2004) chưa nêu chứng chỉ TOEIC."),
            new CandidateCriterionEvaluation(102, CriteriaMatchStatus.Match, "Ứng viên Nam, sinh năm 2004, đã có kinh nghiệm Barista Part-time tại Highlands Coffee và kỹ năng Pha chế Espresso.")
        ];

        var result = await harness.Handler.HandleAsync("worker-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Equal(1, harness.EvaluationClient.Calls);

        var evaluationInput = Assert.IsType<CandidateEvaluationInput>(harness.EvaluationClient.LastInput);
        Assert.DoesNotContain(evaluationInput.TextSources, s => s.SourceId == "profile:personal-info");
        var sent = string.Join("\n", evaluationInput.TextSources.Select(s => s.Text));
        foreach (var secret in new[] { "Nguyễn Văn Minh", "Giới tính", "15/05/2004", "2004", "Cầu Giấy", "01/01/2025" })
            Assert.DoesNotContain(secret, sent);

        Assert.Contains(evaluationInput.TextSources, s => s.SourceId == "profile:introduction" && s.Text.Contains("Sinh viên năm 3"));
        Assert.Contains(evaluationInput.TextSources, s => s.SourceId == "profile:skills" && s.Text.Contains("Pha chế Espresso"));
        Assert.Contains(evaluationInput.TextSources, s => s.SourceId == "profile:work-experiences" &&
            s.Text.Contains("Highlands Coffee") && s.Text.Contains("khoảng 8 tháng"));
        Assert.Contains(evaluationInput.TextSources, s => s.SourceId == "profile:schedule-and-shift");
        Assert.Contains(evaluationInput.TextSources, s => s.SourceId == "profile:preferences-and-reputation");
    }

    private sealed class ScreeningTestHarness
    {
        private static readonly ServiceProvider ScoringServices =
            new ServiceCollection().AddApplication().BuildServiceProvider();

        public FakeScreeningApplicationRepository Repository { get; } = new();
        public StubDocumentReader DocumentReader { get; } = new();
        public StubTextExtractor TextExtractor { get; } = new();
        public StubEvaluationClient EvaluationClient { get; } = new();
        public FakeUnitOfWork UnitOfWork { get; } = new();
        public CandidateScoringSettingsRepositoryStub ScoringSettings { get; } = new();
        public ProcessAiScreeningTasksHandler Handler { get; }

        public ScreeningTestHarness()
        {
            var builder = new CandidateEvaluationInputBuilder(DocumentReader, TextExtractor);
            Handler = new ProcessAiScreeningTasksHandler(Repository, builder, EvaluationClient, UnitOfWork,
                ScoringServices.GetRequiredService<ICandidateCriterionScorer>(), ScoringSettings);
        }

        public ApplicationEntity SeedPendingApplicationWithCriteria(
            string? cvSnapshotUrl = "cv-private-ref-01",
            string? coverLetter = "Em xin ứng tuyển vị trí Barista.")
        {
            var job = new Job
            {
                Id = 10,
                RecruiterId = "recruiter-1",
                Title = "Nhân viên Pha chế Ca tối",
                Description = "Pha chế đồ uống tại quán.",
                JobCandidateCriteria =
                [
                    new JobCandidateCriterion { Id = 101, JobId = 10, CriterionName = "TOEIC", CriterionValue = ">= 650", IsRequired = true },
                    new JobCandidateCriterion { Id = 102, JobId = 10, CriterionName = "Kinh nghiệm", CriterionValue = "Có kinh nghiệm pha chế", IsRequired = false }
                ]
            };

            var app = new ApplicationEntity
            {
                Id = 500,
                JobId = 10,
                Job = job,
                JobTimeSlotId = 20,
                JobSeekerId = "seeker-1",
                CvSnapshotUrl = cvSnapshotUrl,
                AiConsentAtUtc = DateTime.UtcNow,
                CoverLetter = coverLetter,
                JobSeeker = new JobSeeker
                {
                    Id = "seeker-1",
                    JobSeekerPortfolioMedia = []
                }
            };

            var task = new AiScreeningTask
            {
                Id = 900,
                ApplicationId = app.Id,
                Application = app,
                Status = AiScreeningTaskStatus.Pending,
                RetryCount = 0,
                CreatedAtUtc = DateTime.UtcNow.AddMinutes(-1)
            };

            app.AiScreeningTask = task;
            Repository.Applications.Add(app);
            Repository.Tasks.Add(task);
            return app;
        }
    }

    private sealed class StubDocumentReader : ICandidateDocumentReader
    {
        public Exception? Failure { get; set; }
        public int CvReads { get; private set; }

        public Task<CandidateDocument> ReadCvAsync(string resourceReference, string jobSeekerId, CancellationToken cancellationToken = default)
        {
            CvReads++;
            return ReadCvCoreAsync();
        }

        private Task<CandidateDocument> ReadCvCoreAsync()
        {
            if (Failure is not null)
                return Task.FromException<CandidateDocument>(Failure);

            return Task.FromResult(new CandidateDocument("cv", "application/pdf", [0x25, 0x50, 0x44, 0x46, 0x2D]));
        }
    }

    private sealed class StubTextExtractor : IPdfTextExtractor
    {
        public string? Text { get; set; } = "Kỹ năng pha chế đồ uống, TOEIC 750.";

        public Exception? Failure { get; set; }

        public string? Extract(byte[] pdf) => Failure is null ? Text : throw Failure;
    }

    private sealed class StubEvaluationClient : ICandidateEvaluationClient
    {
        public int Calls { get; private set; }
        public CandidateEvaluationInput? LastInput { get; private set; }
        public Exception? Failure { get; set; }
        public int CvReads { get; private set; }
        public Action? OnEvaluate { get; set; }
        public IReadOnlyList<CandidateCriterionEvaluation> NextResult { get; set; } = [];

        public Task<IReadOnlyList<CandidateCriterionEvaluation>> EvaluateAsync(
            CandidateEvaluationInput input,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            LastInput = input;
            OnEvaluate?.Invoke();
            if (Failure is not null)
                return Task.FromException<IReadOnlyList<CandidateCriterionEvaluation>>(Failure);

            return Task.FromResult(NextResult);
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int RollbackCalls { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            RollbackCalls++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeScreeningApplicationRepository : IApplicationRepository
    {
        public List<ApplicationEntity> Applications { get; } = [];
        public List<AiScreeningTask> Tasks { get; } = [];
        public Exception? UpsertFailure { get; set; }
        private readonly List<ApplicationCriteriaResult> _results = [];

        public IReadOnlyList<ApplicationCriteriaResult> GetSavedResults(long applicationId) =>
            _results.Where(r => r.ApplicationId == applicationId).ToList();

        public Task<IReadOnlyList<AiScreeningTask>> ClaimEligibleAiScreeningTasksAsync(
            string workerId,
            DateTime nowUtc,
            TimeSpan leaseDuration,
            int batchSize = 10,
            CancellationToken cancellationToken = default)
        {
            var eligible = Tasks
                .Where(t =>
                    (t.Status == AiScreeningTaskStatus.Pending &&
                     (!t.NextRetryAtUtc.HasValue || t.NextRetryAtUtc.Value <= nowUtc) &&
                     (!t.LockedUntil.HasValue || t.LockedUntil.Value <= nowUtc))
                    ||
                    (t.Status == AiScreeningTaskStatus.Processing &&
                     t.LockedUntil.HasValue &&
                     t.LockedUntil.Value <= nowUtc))
                .Take(batchSize)
                .ToList();

            foreach (var task in eligible)
            {
                task.Status = AiScreeningTaskStatus.Processing;
                task.WorkerId = workerId;
                task.LockedUntil = nowUtc.Add(leaseDuration);
                task.StartedAtUtc ??= nowUtc;
                task.UpdatedAtUtc = nowUtc;
            }

            return Task.FromResult<IReadOnlyList<AiScreeningTask>>(eligible);
        }

        public Task<ApplicationEntity?> GetApplicationForAiScreeningAsync(long applicationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Applications.FirstOrDefault(a => a.Id == applicationId));

        public Task UpsertApplicationCriteriaResultsAsync(
            long applicationId,
            IReadOnlyList<ApplicationCriteriaResult> evaluations,
            CancellationToken cancellationToken = default)
        {
            if (UpsertFailure is not null)
                return Task.FromException(UpsertFailure);

            foreach (var item in evaluations.GroupBy(e => e.CriterionId).Select(g => g.Last()))
            {
                var existing = _results.FirstOrDefault(r => r.ApplicationId == applicationId && r.CriterionId == item.CriterionId);
                if (existing is not null)
                {
                    existing.MatchStatus = item.MatchStatus;
                    existing.MatchPercentage = item.MatchPercentage;
                    existing.AiReason = item.AiReason;
                    existing.EvaluatedAtUtc = item.EvaluatedAtUtc;
                }
                else
                {
                    _results.Add(new ApplicationCriteriaResult
                    {
                        ApplicationId = applicationId,
                        CriterionId = item.CriterionId,
                        MatchStatus = item.MatchStatus,
                        MatchPercentage = item.MatchPercentage,
                        AiReason = item.AiReason,
                        EvaluatedAtUtc = item.EvaluatedAtUtc
                    });
                }
            }
            return Task.CompletedTask;
        }

        public Task<ApplicationEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<ApplicationEntity>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<ApplicationEntity>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task UpdateAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)> GetJobCandidatesPagedAsync(
            long jobId,
            long? jobTimeSlotId,
            ApplicationStatus? status,
            string? keyword,
            IReadOnlyCollection<long>? matchedCriterionIds,
            bool matchAllCriteria,
            AiScreeningTaskStatus? aiScreeningStatus,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>>(
                new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>());
        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
