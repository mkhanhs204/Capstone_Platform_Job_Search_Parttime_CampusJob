using System.Net;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;

namespace CampusJob.Application.Tests;

public class AnalyzeContentHandlerTests
{
    private static AnalyzeContentCommand ValidCommand() => new()
    {
        ContentType = "JOB",
        Text = "Tuyển nhân viên phục vụ, không thu phí ứng viên."
    };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RejectsMissingUserBeforeCallingAi(string? userId)
    {
        var client = new AiClientStub();
        var handler = new AnalyzeContentHandler(client, new());

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(ValidCommand(), userId!, true));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RejectsMissingPermissionBeforeValidationOrCallingAi()
    {
        var client = new AiClientStub();
        var handler = new AnalyzeContentHandler(client, new());

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new(), "jobseeker", false));

        Assert.Same(ErrorCode.ModerationForbidden, exception.ErrorCode);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RejectsMissingCommandBeforeCallingAi()
    {
        var client = new AiClientStub();
        var handler = new AnalyzeContentHandler(client, new());

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(null!, "manager", true));

        Assert.Same(ErrorCode.AiModerationInputRequired, exception.ErrorCode);
        Assert.Equal(ErrorType.Validation, exception.ErrorCode.Type);
        Assert.Equal(0, client.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("USER")]
    [InlineData("UNKNOWN")]
    public async Task RejectsUnsupportedContentTypeBeforeCallingAi(string? contentType)
    {
        var client = new AiClientStub();
        var handler = new AnalyzeContentHandler(client, new());
        var command = ValidCommand();
        command.ContentType = contentType;

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command, "manager", true));

        Assert.Same(ErrorCode.AiModerationContentTypeInvalid, exception.ErrorCode);
        Assert.Equal(ErrorType.Validation, exception.ErrorCode.Type);
        Assert.Equal(0, client.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    public async Task RejectsBlankTextBeforeCallingAi(string? text)
    {
        var client = new AiClientStub();
        var handler = new AnalyzeContentHandler(client, new());
        var command = ValidCommand();
        command.Text = text;

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command, "manager", true));

        Assert.Same(ErrorCode.AiModerationTextRequired, exception.ErrorCode);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RejectsTextAboveLimitBeforeCallingAi()
    {
        var client = new AiClientStub();
        var handler = new AnalyzeContentHandler(client, new());
        var command = ValidCommand();
        command.Text = new string('a', 20_001);

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command, "manager", true));

        Assert.Same(ErrorCode.AiModerationTextTooLong, exception.ErrorCode);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task AcceptsTextAtLimit()
    {
        var client = new AiClientStub();
        var command = ValidCommand();
        command.Text = new string('a', 20_000);

        var result = await new AnalyzeContentHandler(client, new())
            .HandleAsync(command, "manager", true);

        Assert.True(result.IsSuccess);
        Assert.Equal(command.Text, client.LastText);
        Assert.Equal(1, client.Calls);
    }

    [Theory]
    [InlineData(" job ", "JOB")]
    [InlineData("post", "POST")]
    [InlineData("Comment", "COMMENT")]
    [InlineData(" REVIEW ", "REVIEW")]
    public async Task NormalizesTypeWhilePreservingOriginalTextAndCancellation(
        string contentType, string normalizedType)
    {
        var client = new AiClientStub();
        using var cancellation = new CancellationTokenSource();
        const string text = "  Tuyển dụng: không thu phí.\r\nGiữ nguyên nội dung!  ";
        var command = new AnalyzeContentCommand { ContentType = contentType, Text = text };

        var result = await new AnalyzeContentHandler(client, new())
            .HandleAsync(command, "manager", true, cancellation.Token);

        Assert.Same(client.Response, result.Value);
        Assert.Equal(normalizedType, client.LastContentType);
        Assert.Equal(text, client.LastText);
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

        var result = await new AnalyzeContentHandler(client, new())
            .HandleAsync(ValidCommand(), "manager", true);

        Assert.Same(client.Response, result.Value);
        Assert.Equal(AiAnalysisStatus.Blocked, result.Value.Status);
    }

    [Fact]
    public async Task PreservesRateLimitErrorForCallerRetryHandling()
    {
        var failure = new HttpRequestException("Rate limited.", null, HttpStatusCode.TooManyRequests);
        var client = new AiClientStub { Failure = failure };

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new AnalyzeContentHandler(client, new()).HandleAsync(ValidCommand(), "manager", true));

        Assert.Same(failure, exception);
        Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
        Assert.Equal(1, client.Calls);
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
