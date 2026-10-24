namespace CampusJob.Application.Features.Packages.Commands.UpdatePackage;

/// <summary>
/// Lệnh cập nhật thông tin gói dịch vụ đăng tin dành cho Manager/Admin (UC-69).
/// </summary>
public record UpdatePackageCommand(
    long Id = 0,
    string Name = "",
    decimal Price = 0,
    int? NormalPostLimit = null,
    int? UrgentPostLimit = null,
    int DurationDays = 0,
    bool IsActive = true,
    string? Description = null);
