namespace CampusJob.Application.Abstractions.Common;

public interface ICurrentUser
{
    string? UserId { get; }
    string? Email { get; }
    string? Role { get; }
    string? SessionId => null;
    bool IsAuthenticated { get; }
}
