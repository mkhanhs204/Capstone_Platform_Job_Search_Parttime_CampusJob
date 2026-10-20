namespace CampusJob.Application.Features.Packages.Commands.UpdatePackage;

/// <summary>
/// Lệnh cập nhật thông tin gói dịch vụ đăng tin dành cho Manager/Admin (UC-69).
/// </summary>
public record UpdatePackageCommand(
    long Id,
    string Name,
    decimal Price,
    int? NormalPostLimit,
    int? UrgentPostLimit,
    int DurationDays,
    bool IsActive = true,
    string? Description = null);
