using System.Net;
using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;

namespace CampusJob.Application.Tests;

public class AnalyzeContentHandlerTests
{
    private static AnalyzeJobCommand ValidCommand(
        string? title = "Tuyển nhân viên phục vụ",
        string? description = "Không thu phí ứng viên.",
        string? address = "123 Nguyễn Trãi, TP. Hồ Chí Minh",
        string? requirements = null,
        decimal? salary = null,
        IReadOnlyList<AnalyzeJobCriterionInput>? candidateCriteria = null) => new()
    {
        Title = title!,
        Description = description!,
        Address = address!,
        Requirements = requirements,
        Salary = salary,
        CandidateCriteria = candidateCriteria ?? []
    };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RejectsMissingUserBeforeCallingAi(string? userId)
    {
        var client = new AiClientStub();
        var handler = new AnalyzeJobHandler(client, new());

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(ValidCommand(), userId!));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RejectsMissingCommandBeforeCallingAi()
    {
        var client = new AiClientStub();
        var handler = new AnalyzeJobHandler(client, new());

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(null!, "manager"));

        Assert.Same(ErrorCode.AiModerationInputRequired, exception.ErrorCode);
        Assert.Equal(ErrorType.Validation, exception.ErrorCode.Type);
        Assert.Equal(0, client.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RejectsMissingTitleBeforeCallingAi(string? title)
    {
        var client = new AiClientStub();
        var handler = new AnalyzeJobHandler(client, new());

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(ValidCommand(title: title), "manager"));

        Assert.Contains("Title", exception.Errors.Keys);
        Assert.Equal(0, client.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    public async Task RejectsMissingDescriptionBeforeCallingAi(string? description)
    {
        var client = new AiClientStub();
        var handler = new AnalyzeJobHandler(client, new());

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(ValidCommand(description: description), "manager"));

        Assert.Contains("Description", exception.Errors.Keys);
        Assert.Equal(0, client.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    public async Task RejectsMissingAddressBeforeCallingAi(string? address)
    {
        var client = new AiClientStub();
        var handler = new AnalyzeJobHandler(client, new());

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(ValidCommand(address: address), "manager"));

        Assert.Contains("Address", exception.Errors.Keys);
        Assert.Equal(0, client.Calls);
    }

    [Theory]
    [InlineData("Title", 151)]
    [InlineData("Address", 256)]
    public async Task RejectsFieldsAboveTheirLimitsBeforeCallingAi(string field, int length)
    {
        var client = new AiClientStub();
        var command = field == "Title"
            ? ValidCommand(title: new string('a', length))
            : ValidCommand(address: new string('a', length));

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(command, "manager"));

        Assert.Contains(field, exception.Errors.Keys);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RejectsNegativeSalaryBeforeCallingAi()
    {
        var client = new AiClientStub();

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            new AnalyzeJobHandler(client, new())
                .HandleAsync(ValidCommand(salary: -0.01m), "manager"));

        Assert.Contains("Salary", exception.Errors.Keys);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task ReturnsAllInvalidFieldsBeforeCallingAi()
    {
        var client = new AiClientStub();
        var command = ValidCommand(title: null, description: " ", address: "", salary: -1);

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(command, "manager"));

        Assert.Equal(new[] { "Address", "Description", "Salary", "Title" }, exception.Errors.Keys.Order());
        Assert.Equal(0, client.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectsCombinedTextAboveLimitBeforeCallingAi(bool overlongRequirements)
    {
        var client = new AiClientStub();
        var command = ValidCommand(
            title: new string('a', 150),
            address: new string('b', 255),
            requirements: new string('c', overlongRequirements ? 101 : 100),
            description: new string('d', overlongRequirements ? 19_495 : 19_496));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(command, "manager"));

        Assert.Same(ErrorCode.AiModerationTextTooLong, exception.ErrorCode);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task AcceptsFieldsAndCombinedTextAtTheirLimits()
    {
        var client = new AiClientStub();
        var command = ValidCommand(
            title: new string('a', 150),
            address: new string('b', 255),
            requirements: new string('c', 100),
            description: new string('d', 19_495),
            salary: 0);

        var result = await new AnalyzeJobHandler(client, new())
            .HandleAsync(command, "manager");

        Assert.True(result.IsSuccess);
        using var input = JsonDocument.Parse(client.LastText!);
        Assert.Equal(command.Description, input.RootElement.GetProperty("description").GetString());
        Assert.Equal(1, client.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    public async Task AcceptsOptionalRequirementsAndSalary(string? requirements)
    {
        var client = new AiClientStub();

        var result = await new AnalyzeJobHandler(client, new())
            .HandleAsync(ValidCommand(requirements: requirements), "manager");

        Assert.True(result.IsSuccess);
        using var input = JsonDocument.Parse(client.LastText!);
        Assert.Equal(requirements, input.RootElement.GetProperty("requirements").GetString());
        Assert.Equal(JsonValueKind.Null, input.RootElement.GetProperty("salary").ValueKind);
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task SendsJobTypeWhilePreservingAllFieldsAndCancellation()
    {
        var client = new AiClientStub();
        using var cancellation = new CancellationTokenSource();
        var command = ValidCommand(
            title: "  Tuyển nhân viên phục vụ  ",
            description: "  Tuyển dụng: không thu phí.\r\nGiữ nguyên nội dung!  ",
            requirements: "Có kinh nghiệm \"phục vụ\".\r\nKhông đặt cọc.",
            salary: 25_000.50m);

        var result = await new AnalyzeJobHandler(client, new())
            .HandleAsync(command, "manager", cancellation.Token);

        Assert.Same(client.Response, result.Value);
        Assert.Equal("JOB", client.LastContentType);
        using var input = JsonDocument.Parse(client.LastText!);
        var content = input.RootElement;
        Assert.Equal(command.Title, content.GetProperty("title").GetString());
        Assert.Equal(command.Description, content.GetProperty("description").GetString());
        Assert.Equal(command.Requirements, content.GetProperty("requirements").GetString());
        Assert.Equal(command.Address, content.GetProperty("address").GetString());
        Assert.Equal(command.Salary, content.GetProperty("salary").GetDecimal());
        Assert.Equal(cancellation.Token, client.LastCancellationToken);
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task PreservesBlockedProviderResult()
    {
        var client = new AiClientStub
        {
            Response = new(AiAnalysisStatus.Blocked, Array.Empty<AiFinding>(), "Provider blocked input.")
        };

        var result = await new AnalyzeJobHandler(client, new())
            .HandleAsync(ValidCommand(), "manager");

        Assert.Same(client.Response, result.Value);
        Assert.Equal(AiAnalysisStatus.Blocked, result.Value.Status);
    }

    [Fact]
    public async Task ReturnsUnavailableWhenProviderRateLimits()
    {
        var failure = new HttpRequestException("Rate limited.", null, HttpStatusCode.TooManyRequests);
        var client = new AiClientStub { Failure = failure };

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(ValidCommand(), "manager"));

        Assert.Same(ErrorCode.AiModerationUnavailable, exception.ErrorCode);
        Assert.Equal(ErrorType.Unavailable, exception.ErrorCode.Type);
        Assert.Equal(1, client.Calls);
    }

    [Theory]
    [InlineData(null, "Value")]
    [InlineData("", "Value")]
    [InlineData("Name", null)]
    [InlineData("Name", " ")]
    public async Task RejectsInvalidCandidateCriteriaBeforeCallingAi(string? name, string? value)
    {
        var client = new AiClientStub();
        var command = ValidCommand(candidateCriteria: [new(name!, value!, true)]);

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(command, "recruiter"));

        Assert.Contains(exception.Errors.Keys, field => field.StartsWith("CandidateCriteria[0]."));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RejectsNullCandidateCollectionBeforeCallingAi()
    {
        var client = new AiClientStub();
        var command = new AnalyzeJobCommand
        {
            Title = "Title", Description = "Description", Address = "Address", CandidateCriteria = null!
        };

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(command, "recruiter"));

        Assert.Contains("CandidateCriteria", exception.Errors.Keys);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RejectsNullCandidateItemBeforeCallingAi()
    {
        var client = new AiClientStub();

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(
                ValidCommand(candidateCriteria: [null!]), "recruiter"));

        Assert.Contains("CandidateCriteria[0]", exception.Errors.Keys);
        Assert.Equal(0, client.Calls);
    }

    [Theory]
    [InlineData(151, 1)]
    [InlineData(1, 501)]
    public async Task RejectsOverlongCandidateFields(int nameLength, int valueLength)
    {
        var client = new AiClientStub();
        var command = ValidCommand(candidateCriteria:
            [new(new string('a', nameLength), new string('b', valueLength), true)]);

        await Assert.ThrowsAsync<ValidationException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(command, "recruiter"));

        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task CandidateCriteriaCountTowardCombinedTextLimit()
    {
        var client = new AiClientStub();
        var command = ValidCommand(candidateCriteria: Enumerable.Range(0, 40)
            .Select(index => new AnalyzeJobCriterionInput($"Criterion {index}", new string('a', 500), true))
            .ToArray());

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(command, "recruiter"));

        Assert.Same(ErrorCode.AiModerationTextTooLong, exception.ErrorCode);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task SerializesCandidateCriteriaWithoutChangingEvidence()
    {
        var client = new AiClientStub();
        const string evidence = "Đặt cọc \"trước khi nhận việc\".\r\n";

        await new AnalyzeJobHandler(client, new()).HandleAsync(
            ValidCommand(candidateCriteria: [new("Điều kiện", evidence, true)]), "recruiter");

        using var input = JsonDocument.Parse(client.LastText!);
        var criterion = input.RootElement.GetProperty("candidateCriteria")[0];
        Assert.Equal("Điều kiện", criterion.GetProperty("criterionName").GetString());
        Assert.Equal(evidence, criterion.GetProperty("criterionValue").GetString());
        Assert.True(criterion.GetProperty("isRequired").GetBoolean());
    }

    [Fact]
    public async Task RequestCancellationIsNotConvertedIntoProviderFailure()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = new OperationCanceledException(cancellation.Token);
        var client = new AiClientStub { Failure = failure };

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(ValidCommand(), "recruiter", cancellation.Token));

        Assert.Same(failure, exception);
    }

    [Fact]
    public async Task ProviderTimeoutReturnsUnavailable()
    {
        var client = new AiClientStub { Failure = new TaskCanceledException("Provider timeout.") };

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new AnalyzeJobHandler(client, new()).HandleAsync(ValidCommand(), "recruiter"));

        Assert.Same(ErrorCode.AiModerationUnavailable, exception.ErrorCode);
    }

    private sealed class AiClientStub : IAIClient
    {
        public int Calls { get; private set; }
        public string? LastContentType { get; private set; }
        public string? LastText { get; private set; }
        public CancellationToken LastCancellationToken { get; private set; }
        public Exception? Failure { get; init; }
        public AiModerationResult Response { get; init; } =
            new(AiAnalysisStatus.Success, Array.Empty<AiFinding>(), "No violations detected.");

        public Task<AiModerationResult> ModerateContentAsync(
            string contentType, string text, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastContentType = contentType;
            LastText = text;
            LastCancellationToken = cancellationToken;
            return Failure is null
                ? Task.FromResult(Response)
                : Task.FromException<AiModerationResult>(Failure);
        }

        public Task<AiScreeningResult> ScreenApplicationAsync(
            string cvText, string jobDescription, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
