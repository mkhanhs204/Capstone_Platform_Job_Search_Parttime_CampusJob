using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Infrastructure.Integrations.SpeedSms;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CampusJob.Integration.Tests;

public class SpeedSmsIntegrationTests
{
    private const string TestAccessToken = "test-speedsms-access-token";

    [Fact]
    public async Task SendSmsAsync_ShouldPostToSpeedSmsEndpoint_WithBasicAuthAndPayload()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async req =>
        {
            capturedRequest = req;
            capturedBody = await req.Content!.ReadAsStringAsync();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"status":"success","code":"00","data":{"tranId":12345678,"totalSMS":1,"totalPrice":250,"invalidPhone":[]}}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        var settings = Options.Create(new SpeedSmsSettings
        {
            BaseUrl = "https://api.speedsms.vn/index.php",
            AccessToken = TestAccessToken,
            SmsType = 4,
            Sender = "Verify",
            OtpTemplate = "Ma OTP cua ban la {P}",
            TimeoutSeconds = 15
        });

        var sender = new SpeedSmsSender(new HttpClient(handler), settings, NullLogger<SpeedSmsSender>.Instance);

        await sender.SendSmsAsync("+84344051852", "Ma OTP cua ban la 123456");

        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Post, capturedRequest!.Method);
        Assert.Equal("https://api.speedsms.vn/index.php/sms/send", capturedRequest.RequestUri?.ToString());

        var authHeader = capturedRequest.Headers.Authorization;
        Assert.NotNull(authHeader);
        Assert.Equal("Basic", authHeader!.Scheme);
        var expectedAuth = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{TestAccessToken}:x"));
        Assert.Equal(expectedAuth, authHeader.Parameter);

        Assert.NotNull(capturedBody);
        using var doc = JsonDocument.Parse(capturedBody!);
        var root = doc.RootElement;
        var toArray = root.GetProperty("to").EnumerateArray().Select(x => x.GetString()).ToList();
        Assert.Single(toArray);
        Assert.Equal("0344051852", toArray[0]);
        Assert.Equal("Ma OTP cua ban la 123456", root.GetProperty("content").GetString());
        Assert.Equal(4, root.GetProperty("type").GetInt32());
        Assert.Equal(4, root.GetProperty("sms_type").GetInt32());
        Assert.Equal("Verify", root.GetProperty("sender").GetString());
    }

    [Theory]
    [InlineData(OtpPurpose.PhoneVerification)]
    [InlineData(OtpPurpose.EmailVerification)]
    [InlineData(OtpPurpose.PasswordReset)]
    public async Task SendOtpSmsAsync_ShouldReplacePlaceholderP_WithSixDigitOtp(OtpPurpose purpose)
    {
        string? capturedBody = null;
        var handler = new StubHttpMessageHandler(async req =>
        {
            capturedBody = await req.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"status":"success","code":"00","data":{"tranId":12345679,"totalSMS":1,"totalPrice":250,"invalidPhone":[]}}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        var settings = Options.Create(new SpeedSmsSettings
        {
            AccessToken = TestAccessToken,
            SmsType = 4,
            Sender = "Verify",
            OtpTemplate = "Ma OTP Verify cua ban la {P}"
        });

        var sender = new SpeedSmsSender(new HttpClient(handler), settings, NullLogger<SpeedSmsSender>.Instance);

        await sender.SendOtpSmsAsync("0344051852", " 849201 ", purpose);

        Assert.NotNull(capturedBody);
        using var doc = JsonDocument.Parse(capturedBody!);
        var root = doc.RootElement;
        var toArray = root.GetProperty("to").EnumerateArray().Select(x => x.GetString()).ToList();
        Assert.Single(toArray);
        Assert.Equal("0344051852", toArray[0]);
        Assert.Equal("Ma OTP Verify cua ban la 849201", root.GetProperty("content").GetString());
        Assert.Equal(4, root.GetProperty("type").GetInt32());
        Assert.Equal("Verify", root.GetProperty("sender").GetString());
    }

    [Theory]
    [InlineData("error", "sender not found")]
    [InlineData("error", "invalid access token")]
    [InlineData("failed", "Unknown Error")]
    public async Task SendSmsAsync_ShouldThrowSmsSendingFailed_WhenStatusIsNotSuccess(string status, string errorMsg)
    {
        var handler = new StubHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                $$"""{"status":"{{status}}","code":"99","message":"{{errorMsg}}"}""",
                Encoding.UTF8,
                "application/json")
        }));

        var settings = Options.Create(new SpeedSmsSettings
        {
            AccessToken = TestAccessToken,
            SmsType = 4,
            Sender = "Verify"
        });

        var sender = new SpeedSmsSender(new HttpClient(handler), settings, NullLogger<SpeedSmsSender>.Instance);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sender.SendSmsAsync("0344051852", "Ma OTP cua ban la 123456"));

        Assert.Same(ErrorCode.SmsSendingFailed, ex.ErrorCode);
    }

    [Fact]
    public async Task SendSmsAsync_ShouldThrowSmsSendingFailed_WhenAccessTokenIsMissing()
    {
        var handler = new StubHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var settings = Options.Create(new SpeedSmsSettings
        {
            AccessToken = ""
        });

        var sender = new SpeedSmsSender(new HttpClient(handler), settings, NullLogger<SpeedSmsSender>.Instance);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sender.SendSmsAsync("0344051852", "Ma OTP cua ban la 123456"));

        Assert.Same(ErrorCode.SmsSendingFailed, ex.ErrorCode);
    }

    [Fact]
    public async Task SendSmsAsync_ShouldThrowSmsSendingFailed_WhenNetworkFailureOccurs()
    {
        var handler = new StubHttpMessageHandler(_ =>
            throw new HttpRequestException("Simulated SpeedSMS network timeout"));

        var settings = Options.Create(new SpeedSmsSettings
        {
            AccessToken = TestAccessToken,
            SmsType = 4,
            Sender = "Verify"
        });

        var sender = new SpeedSmsSender(new HttpClient(handler), settings, NullLogger<SpeedSmsSender>.Instance);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sender.SendSmsAsync("0344051852", "Ma OTP cua ban la 123456"));

        Assert.Same(ErrorCode.SmsSendingFailed, ex.ErrorCode);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request);
    }
}
