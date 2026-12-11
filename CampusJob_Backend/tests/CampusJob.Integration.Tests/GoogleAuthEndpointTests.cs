using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusJob.API.Configuration;
using CampusJob.API.Controllers;
using CampusJob.API.Middleware;
using CampusJob.Application;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.Firebase;
using CampusJob.Infrastructure.Integrations.Google;
using Newtonsoft.Json.Linq;
using CampusJob.Infrastructure.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CampusJob.Integration.Tests;

public sealed class GoogleAuthEndpointTests : IAsyncLifetime
{
    private readonly Store _store = new();
    private readonly GoogleAuthOptions _options = new() { ClientId = "test-client.apps.googleusercontent.com" };
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(GoogleAuthController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddCustomCors(builder.Configuration);
        builder.Services.AddSingleton<IOptions<GoogleAuthOptions>>(Options.Create(_options));
        builder.Services.AddSingleton<IGoogleLoginChallengeService>(_store);
        builder.Services.AddSingleton<IGoogleSignInTicketStore>(_store);
        builder.Services.AddSingleton<IGoogleTokenVerifier>(_store);
        builder.Services.AddSingleton<IGoogleAccountRepository>(_store);
        builder.Services.AddSingleton<IUserRepository>(_store);
        builder.Services.AddSingleton<IUnitOfWork>(_store);
        builder.Services.AddSingleton<IPasswordHasher>(_store);
        builder.Services.AddSingleton<IAuthSessionService>(_store);
        builder.Services.AddSingleton<IEmailSender>(_store);
        builder.Services.AddSingleton<ITokenService, TokenService>();
        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseCors(CorsConfiguration.PolicyName);
        _app.MapControllers();
        await _app.StartAsync();
        _client = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    private async Task<JsonElement> BeginAsync()
    {
        using var response = await _client.PostAsJsonAsync("/api/auth/google/challenge", new { });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = response.Headers.GetValues("Set-Cookie").Single();
        _client.DefaultRequestHeaders.Remove("Cookie");
        _client.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        _store.Identity = _store.Identity with { Nonce = _store.LastChallenge!.Nonce };
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private Task<HttpResponseMessage> LoginAsync() => _client.PostAsJsonAsync("/api/auth/google/login", new { idToken = "google-id-token" });
    private Task<HttpResponseMessage> CompleteAsync(string ticket, string? password = null, bool terms = true,
        string? name = "Student Name", string? username = "student.name", string? phoneNumber = "+84912345678",
        string accountType = "JOBSEEKER", string? companyName = null)
        => _client.PostAsJsonAsync("/api/auth/google/complete", new
        {
            ticket, password, agreeTerms = terms, fullName = name, username, phoneNumber, accountType, companyName
        });

    private async Task<string> GetTicketAsync()
    {
        await BeginAsync();
        using var response = await LoginAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        return result.GetProperty("ticket").GetString()!;
    }

    [Fact]
    public async Task ChallengeReturnsPublicConfigurationAndSecureCookieWithoutBrowserSecretInBody()
    {
        using var response = await _client.PostAsJsonAsync("/api/auth/google/challenge", new { });
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains(_options.ClientId, json);
        Assert.DoesNotContain(_store.LastChallenge!.BrowserToken, json);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var cookie = response.Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
        foreach (var attribute in new[] { "__host-cjs_google=", "secure", "httponly", "samesite=strict", "path=/" })
            Assert.Contains(attribute, cookie);
        Assert.DoesNotContain("domain=", cookie);
    }

    [Fact]
    public async Task PlaceholderClientIdReturnsActionableError()
    {
        _options.ClientId = "your-client-id.apps.googleusercontent.com";
        using var response = await _client.PostAsJsonAsync("/api/auth/google/challenge", new { });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("1034", await response.Content.ReadAsStringAsync());
        Assert.Null(_store.LastChallenge);
    }

    [Theory]
    [InlineData("RECRUITER")]
    [InlineData("MANAGER")]
    [InlineData("ADMIN")]
    public async Task ReturningIdentityGetsDatabaseRoleJwtAndRefreshCookie(string role)
    {
        var user = _store.AddUser("local-user", "stored@example.test", role, _store.Identity.Subject);
        await BeginAsync();
        using var response = await LoginAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AUTHENTICATED", result.GetProperty("status").GetString());
        var session = result.GetProperty("session");
        Assert.Equal(role, session.GetProperty("user").GetProperty("role").GetString());
        Assert.False(session.TryGetProperty("refreshToken", out _));
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(session.GetProperty("accessToken").GetString());
        Assert.Equal(user.Id, jwt.Subject);
        Assert.Equal(role, jwt.GetClaim("role").Value);
        Assert.Equal(_store.Sessions.Single().SessionId, jwt.GetClaim("sid").Value);
        Assert.Equal("1", jwt.GetClaim("av").Value);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith("__Host-cjs_rt="));
        Assert.DoesNotContain(_store.Sessions.Single().RefreshTokenHash, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("JOBSEEKER")]
    [InlineData("RECRUITER")]
    public async Task MobileClientReceivesRefreshTokenInJsonForAllowedRoles(string role)
    {
        _store.AddUser("mobile-user", "mobile@example.test", role, _store.Identity.Subject);
        await BeginAsync();
        using var response = await _client.PostAsJsonAsync(
            "/api/auth/google/login",
            new { idToken = "google-id-token", clientType = "MOBILE" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AUTHENTICATED", result.GetProperty("status").GetString());
        var session = result.GetProperty("session");
        Assert.True(session.TryGetProperty("refreshToken", out var rtProp));
        Assert.False(string.IsNullOrWhiteSpace(rtProp.GetString()));
        Assert.Equal("MOBILE", _store.Sessions.Single().ClientType);
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("MANAGER")]
    [InlineData("STAFF")]
    public async Task MobileClientRejectsDisallowedRolesWithForbidden(string role)
    {
        _store.AddUser("staff-user", "staff@example.test", role, _store.Identity.Subject);
        await BeginAsync();
        using var response = await _client.PostAsJsonAsync(
            "/api/auth/google/login",
            new { idToken = "google-id-token", clientType = "MOBILE" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("1026", await response.Content.ReadAsStringAsync());
        Assert.Empty(_store.Sessions);
    }

    [Fact]
    public async Task NonceCannotBeReplayed()
    {
        _store.AddUser("user", _store.Identity.Email, "JOBSEEKER", _store.Identity.Subject);
        await BeginAsync();
        using var first = await LoginAsync();
        using var replay = await LoginAsync();
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Single(_store.Sessions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingCookieOrWrongNonceCannotSignIn(bool wrongNonce)
    {
        await BeginAsync();
        if (wrongNonce) _store.Identity = _store.Identity with { Nonce = new string('0', 64) };
        else _client.DefaultRequestHeaders.Remove("Cookie");
        using var response = await LoginAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_store.Sessions);
        Assert.Empty(_store.Tickets);
    }

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Deactivated)]
    [InlineData(AccountStatus.Suspended)]
    public async Task InactiveMappedAccountGetsNoSession(AccountStatus status)
    {
        _store.AddUser("user", _store.Identity.Email, "JOBSEEKER", _store.Identity.Subject).AccountStatus = status;
        await BeginAsync();
        using var response = await LoginAsync();
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(_store.Sessions);
    }

    [Fact]
    public async Task InvalidGoogleTokenGetsNoContinuation()
    {
        await BeginAsync();
        _store.VerificationError = ErrorCode.GoogleTokenInvalid;
        using var response = await LoginAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_store.Tickets);
        Assert.Empty(_store.Sessions);
    }

    [Fact]
    public async Task GoogleOutageDoesNotCreateAccountOrSession()
    {
        await BeginAsync();
        _store.VerificationError = ErrorCode.GoogleAuthUnavailable;
        using var response = await LoginAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Empty(_store.Users);
        Assert.Empty(_store.Sessions);
    }

    [Fact]
    public async Task UnverifiedGoogleEmailIsRejected()
    {
        _store.Identity = _store.Identity with { EmailVerified = false };
        await BeginAsync();
        using var response = await LoginAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_store.Tickets);
    }

    [Fact]
    public async Task ExistingEmailRequiresPasswordAndTicketRemainsUsableAfterWrongPassword()
    {
        var user = _store.AddUser("local", _store.Identity.Email);
        var ticket = await GetTicketAsync();
        Assert.Null(user.GoogleSubject);
        Assert.Empty(_store.Sessions);
        using var wrong = await CompleteAsync(ticket, "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(1, _store.FailedLogins);
        Assert.Null(user.GoogleSubject);
        using var correct = await CompleteAsync(ticket, "correct-password", accountType: "RECRUITER");
        Assert.Equal(HttpStatusCode.OK, correct.StatusCode);
        Assert.Equal(_store.Identity.Subject, user.GoogleSubject);
        Assert.Equal("JOBSEEKER", user.Role.Name);
        Assert.Empty(_store.Recruiters);
        Assert.Single(_store.Sessions);
        using var replay = await CompleteAsync(ticket, "correct-password");
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task LinkUsesExistingLoginAttemptLimit()
    {
        var user = _store.AddUser("local", _store.Identity.Email);
        var ticket = await GetTicketAsync();
        _store.LoginAllowed = false;
        using var response = await CompleteAsync(ticket, "correct-password");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(user.GoogleSubject);
        Assert.Empty(_store.Sessions);
    }

    [Fact]
    public async Task AccountBlockedAfterChallengeCannotBeLinked()
    {
        var user = _store.AddUser("local", _store.Identity.Email);
        var ticket = await GetTicketAsync();
        user.AccountStatus = AccountStatus.Blocked;
        using var response = await CompleteAsync(ticket, "correct-password");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(user.GoogleSubject);
    }

    [Fact]
    public async Task ExistingGoogleAssociationCannotBeOverwritten()
    {
        var user = _store.AddUser("local", _store.Identity.Email);
        var ticket = await GetTicketAsync();
        user.GoogleSubject = "another-google-subject";
        using var response = await CompleteAsync(ticket, "correct-password");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("another-google-subject", user.GoogleSubject);
        Assert.Empty(_store.Sessions);
    }

    [Fact]
    public async Task TicketIsBoundToBrowserAndExpires()
    {
        var ticket = await GetTicketAsync();
        var cookie = _client.DefaultRequestHeaders.GetValues("Cookie").Single();
        _client.DefaultRequestHeaders.Remove("Cookie");
        _client.DefaultRequestHeaders.Add("Cookie", "__Host-cjs_google=" + new string('F', 64));
        using var stolen = await CompleteAsync(ticket);
        Assert.Equal(HttpStatusCode.Unauthorized, stolen.StatusCode);
        _client.DefaultRequestHeaders.Remove("Cookie");
        _client.DefaultRequestHeaders.Add("Cookie", cookie);
        _store.ExpireTickets = true;
        using var expired = await CompleteAsync(ticket);
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.Empty(_store.Users);
    }

    [Fact]
    public async Task GmailSignupRequiresTermsCreatesHiddenStudentAndRejectsRoleSpoofing()
    {
        var ticket = await GetTicketAsync();
        using var noTerms = await CompleteAsync(ticket, terms: false);
        Assert.Equal(HttpStatusCode.BadRequest, noTerms.StatusCode);
        using var privilegedRole = await CompleteAsync(ticket, accountType: "ADMIN");
        Assert.Equal(HttpStatusCode.BadRequest, privilegedRole.StatusCode);
        Assert.Empty(_store.Users);
        using var response = await CompleteAsync(ticket, name: " Student Name ", username: " student.name ");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var user = Assert.Single(_store.Users);
        Assert.Equal("JOBSEEKER", user.Role.Name);
        Assert.Equal("Student Name", user.FullName);
        Assert.Equal("student.name", user.Username);
        Assert.Equal("0912345678", user.PhoneNumber);
        Assert.Equal(_store.Identity.Subject, user.GoogleSubject);
        Assert.Null(user.PasswordHash);
        Assert.Equal(AccountStatus.Active, user.AccountStatus);
        Assert.NotNull(user.EmailVerifiedAtUtc);
        var profile = Assert.Single(_store.Profiles);
        Assert.Equal(user.Id, profile.Id);
        Assert.Equal(ProfileVisibility.Hidden, profile.ProfileVisibility);
        Assert.Equal(4326, profile.Location.SRID);
        Assert.Single(_store.Sessions);
        using var replay = await CompleteAsync(ticket);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task GoogleRecruiterSignupCreatesRecruiterProfileAndQuota()
    {
        var ticket = await GetTicketAsync();
        using var missingCompany = await CompleteAsync(ticket, accountType: "RECRUITER");
        Assert.Equal(HttpStatusCode.BadRequest, missingCompany.StatusCode);
        Assert.Empty(_store.Users);

        using var response = await CompleteAsync(ticket, name: "Recruiter Contact", accountType: " recruiter ", companyName: " Campus Cafe ");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("RECRUITER", result.GetProperty("session").GetProperty("user").GetProperty("role").GetString());
        var user = Assert.Single(_store.Users);
        Assert.Equal("Recruiter Contact", user.FullName);
        Assert.Equal("0912345678", user.PhoneNumber);
        var (profile, quota) = Assert.Single(_store.Recruiters);
        Assert.Equal(user.Id, profile.Id);
        Assert.Equal("Campus Cafe", profile.CompanyName);
        Assert.False(profile.IsVerified);
        Assert.Equal(4326, profile.Location.SRID);
        Assert.Equal(user.Id, quota.RecruiterId);
        Assert.Equal(5, quota.NormalPostsRemaining);
        Assert.Equal(3, quota.UrgentPostsRemaining);
        Assert.Empty(_store.Profiles);
    }

    [Fact]
    public async Task GoogleBrowserSignupRequiresUsernameAndPhoneEvenWithMobileClientType()
    {
        var ticket = await GetTicketAsync();
        using var response = await _client.PostAsJsonAsync("/api/auth/google/complete",
            new { ticket, fullName = "Student Name", agreeTerms = true, clientType = "MOBILE" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("Errors");
        Assert.True(errors.TryGetProperty("Username", out _));
        Assert.True(errors.TryGetProperty("PhoneNumber", out _));
        Assert.Empty(_store.Users);
        Assert.Single(_store.Tickets);
    }

    [Fact]
    public async Task GoogleSignupTicketCanBeRetriedAfterUsernameOrPhoneConflict()
    {
        var existing = _store.AddUser("taken.name", "other@gmail.com");
        existing.PhoneNumber = "0912345678";
        var ticket = await GetTicketAsync();

        using var usernameConflict = await CompleteAsync(ticket, username: existing.Username);
        Assert.Equal(HttpStatusCode.Conflict, usernameConflict.StatusCode);
        Assert.Contains("1008", await usernameConflict.Content.ReadAsStringAsync());
        using var phoneConflict = await CompleteAsync(ticket);
        Assert.Equal(HttpStatusCode.Conflict, phoneConflict.StatusCode);
        Assert.Contains("1017", await phoneConflict.Content.ReadAsStringAsync());
        Assert.Single(_store.Users);

        using var response = await CompleteAsync(ticket, phoneNumber: "0987654321");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, _store.Users.Count);
        Assert.Single(_store.Profiles);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task SignupRequiresName(string name)
    {
        var ticket = await GetTicketAsync();
        using var response = await CompleteAsync(ticket, name: name);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_store.Users);
    }

    [Theory]
    [InlineData(null, "VERIFY_EMAIL")]
    [InlineData("university.edu", "AUTHENTICATED")]
    public async Task ThirdPartyEmailUsesOtpUnlessGoogleWorkspaceIsAuthoritative(string? hostedDomain, string expectedStatus)
    {
        _store.Identity = _store.Identity with { Email = "student@university.edu", HostedDomain = hostedDomain };
        var ticket = await GetTicketAsync();
        using var response = await CompleteAsync(ticket);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expectedStatus, result.GetProperty("status").GetString());
        Assert.Equal(hostedDomain is null ? 1 : 0, _store.OtpEmails);
        Assert.Equal(hostedDomain is null ? 0 : 1, _store.Sessions.Count);
    }

    [Theory]
    [InlineData("http://localhost:8443", true)]
    [InlineData("https://untrusted.example", false)]
    public async Task CorsOnlyAllowsConfiguredFrontend(string origin, bool allowed)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/google/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        using var response = await _client.SendAsync(request);
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
        if (allowed) Assert.Equal(origin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Theory]
    [InlineData("JOBSEEKER")]
    [InlineData("RECRUITER")]
    public async Task MobileFirebaseLoginAuthenticatesReturningUserWithoutCookie(string role)
    {
        _store.AddUser("synced-user", "synced@gmail.com", role, _store.Identity.Subject);
        _client.DefaultRequestHeaders.Remove("Cookie");

        using var response = await _client.PostAsJsonAsync(
            "/api/auth/google/login",
            new { idToken = "firebase-id-token", clientType = "MOBILE", authProvider = "FIREBASE" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(_store.FirebaseVerifyCalled);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AUTHENTICATED", result.GetProperty("status").GetString());
        var session = result.GetProperty("session");
        Assert.Equal(role, session.GetProperty("user").GetProperty("role").GetString());
        Assert.False(string.IsNullOrWhiteSpace(session.GetProperty("refreshToken").GetString()));
    }

    [Fact]
    public async Task MobileFirebaseLoginRegisterAndCompleteUsesBindingTokenWithoutCookie()
    {
        _client.DefaultRequestHeaders.Remove("Cookie");

        using var loginResponse = await _client.PostAsJsonAsync(
            "/api/auth/google/login",
            new { idToken = "firebase-id-token", clientType = "MOBILE", authProvider = "FIREBASE" });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginJson = await loginResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("REGISTER_REQUIRED", loginJson.GetProperty("status").GetString());
        var ticket = loginJson.GetProperty("ticket").GetString()!;
        var bindingToken = loginJson.GetProperty("bindingToken").GetString()!;
        Assert.Equal(64, bindingToken.Length);

        // Wrong bindingToken is rejected
        using var stolenResponse = await _client.PostAsJsonAsync(
            "/api/auth/google/complete",
            new { ticket, bindingToken = new string('A', 64), fullName = "Mobile Student", agreeTerms = true, clientType = "MOBILE" });
        Assert.Equal(HttpStatusCode.Unauthorized, stolenResponse.StatusCode);

        using var missingPhone = await _client.PostAsJsonAsync(
            "/api/auth/google/complete",
            new { ticket, bindingToken, fullName = "Mobile Student", agreeTerms = true, clientType = "MOBILE" });
        Assert.Equal(HttpStatusCode.BadRequest, missingPhone.StatusCode);

        using var completeResponse = await _client.PostAsJsonAsync(
            "/api/auth/google/complete",
            new { ticket, bindingToken, fullName = "Mobile Student", phoneNumber = "0912345678", agreeTerms = true, clientType = "MOBILE" });
        Assert.Equal(HttpStatusCode.OK, completeResponse.StatusCode);
        var completeJson = await completeResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AUTHENTICATED", completeJson.GetProperty("status").GetString());
        Assert.False(string.IsNullOrWhiteSpace(completeJson.GetProperty("session").GetProperty("refreshToken").GetString()));
        var created = Assert.Single(_store.Users);
        Assert.Equal(_store.Identity.Subject, created.GoogleSubject);
        Assert.Equal("0912345678", created.PhoneNumber);
    }

    [Fact]
    public async Task MobileFirebaseLoginLinkRequiredCompletesWithPasswordAndBindingToken()
    {
        var user = _store.AddUser("existing-local", _store.Identity.Email, "JOBSEEKER", subject: null);
        _client.DefaultRequestHeaders.Remove("Cookie");

        using var loginResponse = await _client.PostAsJsonAsync(
            "/api/auth/google/login",
            new { idToken = "firebase-id-token", clientType = "MOBILE", authProvider = "FIREBASE" });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginJson = await loginResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("LINK_REQUIRED", loginJson.GetProperty("status").GetString());
        var ticket = loginJson.GetProperty("ticket").GetString()!;
        var bindingToken = loginJson.GetProperty("bindingToken").GetString()!;

        using var completeResponse = await _client.PostAsJsonAsync(
            "/api/auth/google/complete",
            new { ticket, bindingToken, password = "correct-password", clientType = "MOBILE" });
        Assert.Equal(HttpStatusCode.OK, completeResponse.StatusCode);
        Assert.Equal(_store.Identity.Subject, user.GoogleSubject);
    }

    [Theory]
    [InlineData("MANAGER")]
    [InlineData("ADMIN")]
    public async Task MobileFirebaseLoginRejectsDisallowedRoles(string role)
    {
        _store.AddUser("mgr", "mgr@gmail.com", role, _store.Identity.Subject);
        _client.DefaultRequestHeaders.Remove("Cookie");

        using var response = await _client.PostAsJsonAsync(
            "/api/auth/google/login",
            new { idToken = "firebase-id-token", clientType = "MOBILE", authProvider = "FIREBASE" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(_store.Sessions);
    }

    [Fact]
    public async Task WebClientCannotBypassChallengeCookieWithFirebaseProvider()
    {
        _store.AddUser("web-user", _store.Identity.Email, "JOBSEEKER", _store.Identity.Subject);
        _client.DefaultRequestHeaders.Remove("Cookie");

        using var response = await _client.PostAsJsonAsync(
            "/api/auth/google/login",
            new { idToken = "firebase-id-token", clientType = "WEB", authProvider = "FIREBASE" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(_store.FirebaseVerifyCalled);
        Assert.Empty(_store.Sessions);
    }

    [Fact]
    public void FirebaseGoogleClaimsExtractor_ExtractsGoogleSubjectFromJObjectAndDictionary()
    {
        var jObjectClaims = new Dictionary<string, object>
        {
            ["email"] = "student@gmail.com",
            ["email_verified"] = true,
            ["name"] = "Sinh Vien",
            ["picture"] = "https://lh3.googleusercontent.com/a/photo",
            ["firebase"] = JObject.Parse("""{"sign_in_provider":"google.com","identities":{"google.com":["109876543210123456789"],"email":["student@gmail.com"]}}""")
        };
        var id1 = FirebaseGoogleClaimsExtractor.ExtractGoogleIdentity(jObjectClaims);
        Assert.Equal("109876543210123456789", id1.Subject);
        Assert.Equal("student@gmail.com", id1.Email);
        Assert.True(id1.EmailVerified);
        Assert.Equal("Sinh Vien", id1.FullName);

        var dictClaims = new Dictionary<string, object>
        {
            ["email"] = "student2@gmail.com",
            ["email_verified"] = true,
            ["firebase"] = new Dictionary<string, object>
            {
                ["sign_in_provider"] = "google.com",
                ["identities"] = new Dictionary<string, object>
                {
                    ["google.com"] = new List<object> { "101112223334445556667" }
                }
            }
        };
        var id2 = FirebaseGoogleClaimsExtractor.ExtractGoogleIdentity(dictClaims);
        Assert.Equal("101112223334445556667", id2.Subject);
    }

    [Theory]
    [InlineData("password", true)]
    [InlineData("anonymous", true)]
    [InlineData("google.com", false)]
    public void FirebaseGoogleClaimsExtractor_RejectsNonGoogleOrUnverifiedClaims(string provider, bool emailVerified)
    {
        var claims = new Dictionary<string, object>
        {
            ["email"] = "student@gmail.com",
            ["email_verified"] = emailVerified,
            ["firebase"] = new Dictionary<string, object>
            {
                ["sign_in_provider"] = provider,
                ["identities"] = new Dictionary<string, object>
                {
                    ["google.com"] = new List<object> { "101112223334445556667" }
                }
            }
        };

        var ex = Assert.Throws<AppException>(() => FirebaseGoogleClaimsExtractor.ExtractGoogleIdentity(claims));
        Assert.Equal(ErrorCode.GoogleTokenInvalid, ex.ErrorCode);
    }

    private sealed class Store : IUserRepository, IGoogleAccountRepository, IUnitOfWork, IGoogleTokenVerifier,
        IGoogleLoginChallengeService, IGoogleSignInTicketStore, IPasswordHasher, IAuthSessionService, IEmailSender
    {
        public GoogleIdentity Identity = new("google-subject", "student@gmail.com", true, null, "Student", null, null);
        public bool FirebaseVerifyCalled;
        public GoogleLoginChallenge? LastChallenge;
        public ErrorCode? VerificationError;
        public bool LoginAllowed = true;
        public bool ExpireTickets;
        public int FailedLogins;
        public int OtpEmails;
        public List<User> Users = [];
        public List<JobSeeker> Profiles = [];
        public List<(Recruiter Profile, RecruiterQuota Quota)> Recruiters = [];
        public List<AuthSessionData> Sessions = [];
        public ConcurrentDictionary<(string, string), GoogleSignInTicket> Tickets = new();
        private readonly ConcurrentDictionary<(string, string), byte> _challenges = new();
        public User AddUser(string id, string email, string role = "JOBSEEKER", string? subject = null)
        {
            var user = new User { Id = id, Username = id, Email = email, GoogleSubject = subject,
                PasswordHash = "HASH:correct-password", AccountStatus = AccountStatus.Active, Role = new Role { Id = 1, Name = role } };
            Users.Add(user);
            return user;
        }
        public Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken = default)
            => VerificationError is null ? Task.FromResult(Identity) : Task.FromException<GoogleIdentity>(new AppException(VerificationError));
        public Task<GoogleIdentity> VerifyFirebaseAsync(string firebaseIdToken, CancellationToken cancellationToken = default)
        {
            FirebaseVerifyCalled = true;
            return VerificationError is null ? Task.FromResult(Identity with { Nonce = null }) : Task.FromException<GoogleIdentity>(new AppException(VerificationError));
        }
        public Task<GoogleLoginChallenge> CreateAsync(CancellationToken cancellationToken = default)
        {
            var challenge = new GoogleLoginChallenge(Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
                Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"), DateTime.UtcNow.AddMinutes(5));
            LastChallenge = challenge;
            _challenges[(challenge.BrowserToken, challenge.Nonce)] = 1;
            return Task.FromResult(challenge);
        }
        Task<bool> IGoogleLoginChallengeService.ConsumeAsync(string? browserToken, string? nonce, CancellationToken cancellationToken)
            => Task.FromResult(browserToken is not null && nonce is not null && _challenges.TryRemove((browserToken, nonce), out _));
        public Task<string> CreateAsync(GoogleSignInTicket ticket, string browserToken, CancellationToken cancellationToken = default)
        {
            var key = Guid.NewGuid().ToString("N");
            Tickets[(key, browserToken)] = ticket;
            return Task.FromResult(key);
        }
        public Task<GoogleSignInTicket?> ReadAsync(string ticket, string? browserToken, CancellationToken cancellationToken = default)
        {
            Tickets.TryGetValue((ticket, browserToken ?? ""), out var value);
            return Task.FromResult(ExpireTickets && value is not null ? value with { ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1) } : value);
        }
        Task<bool> IGoogleSignInTicketStore.ConsumeAsync(string ticket, string? browserToken, CancellationToken cancellationToken)
            => Task.FromResult(Tickets.TryRemove((ticket, browserToken ?? ""), out _));
        public Task<User?> GetBySubjectWithRoleAsync(string subject, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.SingleOrDefault(user => user.GoogleSubject == subject));
        public Task<bool> TryLinkAsync(string userId, string subject, CancellationToken cancellationToken = default)
        {
            var user = Users.Single(user => user.Id == userId);
            if (user.GoogleSubject is not null && user.GoogleSubject != subject) return Task.FromResult(false);
            user.GoogleSubject = subject;
            return Task.FromResult(true);
        }
        public Task<User?> GetByIdWithRoleAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(Users.SingleOrDefault(user => user.Id == id));
        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(Users.SingleOrDefault(user => user.Email == email));
        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default) => Task.FromResult(Users.SingleOrDefault(user => string.Equals(user.Username, username.Trim(), StringComparison.OrdinalIgnoreCase)));
        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default) => Task.FromResult(Users.SingleOrDefault(user => string.Equals(user.Email, identifier.Trim(), StringComparison.OrdinalIgnoreCase) || string.Equals(user.Username, identifier.Trim(), StringComparison.OrdinalIgnoreCase)));
        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default) => Task.FromResult(Users.SingleOrDefault(user => user.PhoneNumber == phoneNumber));
        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default) => Task.FromResult(Users.Any(user => user.PhoneNumber == phoneNumber && (excludeUserId == null || user.Id != excludeUserId)));
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(Users.Any(user => user.Email == email));
        public Task<bool> ExistsByUsernameAsync(string name, CancellationToken cancellationToken = default) => Task.FromResult(Users.Any(user => user.Username == name));
        public Task<Role?> GetRoleByNameAsync(string role, CancellationToken cancellationToken = default) => Task.FromResult<Role?>(new Role { Id = 1, Name = role });
        public Task AddUserAsync(User user, CancellationToken cancellationToken = default) { Users.Add(user); return Task.CompletedTask; }
        public Task AddJobSeekerProfileAsync(JobSeeker profile, CancellationToken cancellationToken = default) { Profiles.Add(profile); return Task.CompletedTask; }
        public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            Recruiters.Add((recruiter, quota));
            return Task.CompletedTask;
        }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public string HashPassword(string password) => "HASH:" + password;
        public bool VerifyPassword(string password, string passwordHash) => passwordHash == HashPassword(password);
        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(1L);
        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(2L);
        public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default) { Sessions.Add(session); return Task.CompletedTask; }
        public Task<AuthSessionData?> GetSessionAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(Sessions.SingleOrDefault(session => session.SessionId == id));
        public Task<bool> ValidateRequestSessionAsync(string id, string userId, long version, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> RotateRefreshTokenAsync(string id, string oldHash, string newHash, DateTime now, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RevokeSessionAsync(string id, string userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default) => Task.FromResult("123456");
        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otp, CancellationToken cancellationToken = default) => Task.FromResult(otp == "123456");
        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(LoginAllowed);
        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default) { FailedLogins++; return Task.CompletedTask; }
        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendOtpEmailAsync(string to, string? name, string otp, OtpPurpose purpose, CancellationToken cancellationToken = default) { OtpEmails++; return Task.CompletedTask; }
    }
}
