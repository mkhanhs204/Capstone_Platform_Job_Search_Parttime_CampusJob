namespace CampusJob.Application.Features.Packages.DTOs;

/// <summary>
/// DTO đại diện cho thông tin gói dịch vụ trong không gian làm việc của Manager/Admin.
/// </summary>
public record ManagerPackageDto(
    long Id,
    string Name,
    decimal Price,
    int? NormalPostLimit,
    int? UrgentPostLimit,
    bool IsActive,
    int TotalPurchases = 0,
    string? Description = null);
