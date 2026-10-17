using CampusJob.Domain.Entities;
namespace CampusJob.Application.Abstractions.Security
{
    public record GeneratedRefreshToken(
        string SessionId,
        string RawToken,// Định dạng "{sid}.{secret}" trả về cho Client sid giúp tìm nhanh trong redis
        string HashedToken,
        DateTime ExpiresAtUtc);
    public interface ITokenService
    {
        string GenerateAccessToken(User user, string roleName, string sessionId, long authVersion);
        string GeneratedRefreshToken(string? existingSesionId = null, DateTime? existingAbsoluteExpiryUtc = null);
        bool TryParseRefreshToken(string rawRefreshToken, out string sessionId, out string HashedToken);
        int AccessTokenExpirySeconds { get; }
    }
}
