using CampusJob.Application.Features.CandidateEvaluations;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class AiScreeningStatusNamesTests
{
    [Theory]
    [InlineData(false, false, null, "NOT_REQUIRED")]
    [InlineData(true, false, null, "NOT_CONSENTED")]
    [InlineData(true, false, AiScreeningTaskStatus.Pending, "NOT_CONSENTED")]
    [InlineData(true, false, AiScreeningTaskStatus.Completed, "COMPLETED")]
    [InlineData(true, false, AiScreeningTaskStatus.Failed, "FAILED")]
    [InlineData(true, true, null, "PENDING")]
    [InlineData(true, true, AiScreeningTaskStatus.Processing, "PROCESSING")]
    [InlineData(true, true, AiScreeningTaskStatus.ManualReview, "MANUAL_REVIEW")]
    public void StatusShownToRecruiters(bool hasCriteria, bool consented, AiScreeningTaskStatus? task, string expected)
    {
        var application = new ApplicationEntity
        {
            AiConsentAtUtc = consented ? DateTime.UtcNow : null,
            AiScreeningTask = task is null ? null : new AiScreeningTask { Status = task.Value }
        };

        Assert.Equal(expected, AiScreeningStatusNames.For(application, hasCriteria));
    }
}
