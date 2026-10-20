namespace CampusJob.Application.Features.Packages.Commands.CreatePackage;

/// <summary>
/// Lệnh tạo gói dịch vụ đăng tin mới dành cho Manager/Admin (UC-68).
/// </summary>
public record CreatePackageCommand(
    string Name,
    decimal Price,
    int? NormalPostLimit,
    int? UrgentPostLimit,
    int DurationDays,
    bool IsActive = true,
    string? Description = null);
