using System.Text.Json;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class ApplicationTargetContractTests
{
    private readonly ApplyForShiftValidator validator = new();

    [Fact]
    public void LegacyShiftRequestRetainsItsContract()
    {
        var command = JsonSerializer.Deserialize<ApplyForShiftCommand>(
            """{"jobTimeSlotId":42,"coverNote":"Hello","attachCurrentCv":true}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        validator.Validate(command);
        Assert.Equal(42, command.JobTimeSlotId);
        Assert.Null(command.JobId);
        Assert.Null(command.JobRecurringShiftId);
        Assert.True(command.AttachCurrentCv);
    }

    [Theory]
    [InlineData("""{"jobId":10,"jobRecurringShiftId":20}""")]
    [InlineData("""{"jobId":10}""")]
    [InlineData("""{"jobId":10,"jobTimeSlotId":30}""")]
    public void ThreeTargetShapesAreRepresentableWithoutInventedShiftIds(string json)
    {
        var command = JsonSerializer.Deserialize<ApplyForShiftCommand>(json,
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        validator.Validate(command);
        if (!json.Contains("jobTimeSlotId")) Assert.Null(command.JobTimeSlotId);
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(null, 10L, 0L)]
    [InlineData(null, 0L, 20L)]
    [InlineData(null, null, 20L)]
    [InlineData(30L, 10L, 20L)]
    [InlineData(30L, -10L, null)]
    public void AmbiguousOrInvalidTargetIdentifiersAreRejected(long? shift, long? job, long? recurring)
    {
        var error = Assert.Throws<AppException>(() => validator.Validate(
            new(shift, JobId: job, JobRecurringShiftId: recurring)));
        Assert.Same(ErrorCode.ApplicationTargetInvalid, error.ErrorCode);
    }

    [Fact]
    public void AdditiveReadContractPreservesNullIdentifiersAndTypeSpecificMetadata()
    {
        var dto = new ApplicationDto(1, "owner", 10)
        {
            JobType = JobType.RecurringParttime, JobRecurringShiftId = 20,
            RecurringDaysOfWeek = "[1,3,5]", RecurringStartDate = new(2026, 12, 1),
            RecurringEndDate = new(2026, 12, 31), SalaryType = SalaryType.Monthly, IsRemote = true
        };
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(dto,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var root = json.RootElement;
        Assert.Equal(JsonValueKind.Null, root.GetProperty("jobTimeSlotId").ValueKind);
        Assert.Equal(20, root.GetProperty("jobRecurringShiftId").GetInt64());
        Assert.Equal("[1,3,5]", root.GetProperty("recurringDaysOfWeek").GetString());
        Assert.True(root.GetProperty("isRemote").GetBoolean());
        Assert.Equal(1, root.GetProperty("id").GetInt64());
    }
}
