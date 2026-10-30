using System.Net;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Infrastructure.Integrations.Resend;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using ResendSdk = global::Resend;

namespace CampusJob.Integration.Tests;

public class ResendEmailIntegrationTests
{
    [Fact]
    public async Task SendEmailAsync_ShouldPostToResendApiWithBearerToken_AndFormattedFromHeader()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;
        string? capturedAuth = null;

        var handler = new StubHttpMessageHandler(async req =>
        {
            capturedRequest = req;
            capturedAuth = req.Headers.Authorization?.ToString();
            capturedBody = await req.Content!.ReadAsStringAsync();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"49a3999c-0ce1-4ea6-ab68-afcd6dc2e794"}""", Encoding.UTF8, "application/json")
            };
        });

        var resendClient = ResendSdk.ResendClient.Create(
            new ResendSdk.ResendClientOptions { ApiToken = "re_test_123456" },
            new HttpClient(handler));

        var settings = Options.Create(new ResendSettings
        {
            ApiKey = "re_test_123456",
            FromEmail = "noreply@campusjob.vn",
            FromName = "CampusJob Support"
        });

        var sender = new ResendEmailSender(resendClient, settings, NullLogger<ResendEmailSender>.Instance);

        await sender.SendEmailAsync(
            "student@campusjob.vn",
            "Chào mừng đến với CampusJob",
            "<p>Xin chào!</p>");

        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Post, capturedRequest!.Method);
        Assert.Equal("Bearer re_test_123456", capturedAuth);
        Assert.NotNull(capturedBody);

        using var doc = JsonDocument.Parse(capturedBody!);
        var root = doc.RootElement;
        Assert.Equal("CampusJob Support <noreply@campusjob.vn>", root.GetProperty("from").GetString());
        Assert.Equal("Chào mừng đến với CampusJob", root.GetProperty("subject").GetString());
        Assert.Equal("<p>Xin chào!</p>", root.GetProperty("html").GetString());
        Assert.Contains("student@campusjob.vn", root.GetProperty("to").EnumerateArray().Select(x => x.GetString()));
    }

    [Theory]
    [InlineData(OtpPurpose.EmailVerification, "[CampusJob] Mã xác thực tài khoản (OTP)", "Xác thực địa chỉ Email của bạn")]
    [InlineData(OtpPurpose.PasswordReset, "[CampusJob] Mã khôi phục mật khẩu (OTP)", "Yêu cầu đặt lại mật khẩu")]
    public async Task SendOtpEmailAsync_ShouldBuildHtmlEmailAndEncodeRecipientNameAndOtp(
        OtpPurpose purpose,
        string expectedSubject,
        string expectedHeading)
    {
        string? capturedBody = null;
        var handler = new StubHttpMessageHandler(async req =>
        {
            capturedBody = await req.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"49a3999c-0ce1-4ea6-ab68-afcd6dc2e794"}""", Encoding.UTF8, "application/json")
            };
        });

        var resendClient = ResendSdk.ResendClient.Create(
            new ResendSdk.ResendClientOptions { ApiToken = "re_test_123456" },
            new HttpClient(handler));

        var settings = Options.Create(new ResendSettings
        {
            ApiKey = "re_test_123456",
            FromEmail = "noreply@campusjob.vn",
            FromName = "CampusJob"
        });

        var sender = new ResendEmailSender(resendClient, settings, NullLogger<ResendEmailSender>.Instance);

        await sender.SendOtpEmailAsync(
            "student@campusjob.vn",
            "Nguyễn <script>alert(1)</script>",
            "849201",
            purpose);

        Assert.NotNull(capturedBody);
        using var doc = JsonDocument.Parse(capturedBody!);
        var root = doc.RootElement;

        Assert.Equal(expectedSubject, root.GetProperty("subject").GetString());
        var html = root.GetProperty("html").GetString()!;
        Assert.Contains(expectedHeading, html);
        Assert.Contains("849201", html);
        // Đảm bảo tên người nhận được HTML-encode để chống HTML/XSS injection
        Assert.Contains("Nguyễn &lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
    }

    [Fact]
    public async Task SendEmailAsync_ShouldThrowEmailSendingFailed_WhenApiKeyIsMissing()
    {
        var handler = new StubHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var resendClient = ResendSdk.ResendClient.Create(
            new ResendSdk.ResendClientOptions { ApiToken = string.Empty },
            new HttpClient(handler));

        var settings = Options.Create(new ResendSettings
        {
            ApiKey = "   ",
            FromEmail = "noreply@campusjob.vn"
        });

        var sender = new ResendEmailSender(resendClient, settings, NullLogger<ResendEmailSender>.Instance);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sender.SendEmailAsync("student@campusjob.vn", "Test", "<p>Body</p>"));

        Assert.Same(ErrorCode.EmailSendingFailed, ex.ErrorCode);
    }

    [Fact]
    public async Task SendEmailAsync_ShouldThrowEmailSendingFailed_WhenResendApiReturnsError()
    {
        var handler = new StubHttpMessageHandler(_ =>
            throw new HttpRequestException("Simulated Resend network failure"));

        var resendClient = ResendSdk.ResendClient.Create(
            new ResendSdk.ResendClientOptions { ApiToken = "re_test_123456" },
            new HttpClient(handler));

        var settings = Options.Create(new ResendSettings
        {
            ApiKey = "re_test_123456",
            FromEmail = "noreply@campusjob.vn"
        });

        var sender = new ResendEmailSender(resendClient, settings, NullLogger<ResendEmailSender>.Instance);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sender.SendEmailAsync("student@campusjob.vn", "Test", "<p>Body</p>"));

        Assert.Same(ErrorCode.EmailSendingFailed, ex.ErrorCode);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request);
    }
}
