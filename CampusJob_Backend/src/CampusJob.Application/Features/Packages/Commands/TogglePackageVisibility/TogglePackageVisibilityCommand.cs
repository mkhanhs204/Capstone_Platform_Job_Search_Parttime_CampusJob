namespace CampusJob.Application.Features.Packages.Commands.TogglePackageVisibility;

/// <summary>
/// Lệnh ẩn / hiện hoặc chuyển đổi trạng thái hiển thị của gói dịch vụ dành cho Manager/Admin (UC-70 / UC-71).
/// Nếu IsActive được cung cấp, hệ thống gán trạng thái tương ứng; nếu null, hệ thống đảo ngược trạng thái hiện tại (toggle).
/// </summary>
public record TogglePackageVisibilityCommand(long Id = 0, bool? IsActive = null);
