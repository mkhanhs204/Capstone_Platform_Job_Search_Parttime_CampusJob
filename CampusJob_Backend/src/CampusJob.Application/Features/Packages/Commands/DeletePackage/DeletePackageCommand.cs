namespace CampusJob.Application.Features.Packages.Commands.DeletePackage;

/// <summary>
/// Lệnh xóa gói dịch vụ đăng tin dành cho Manager/Admin (UC-72).
/// Chỉ cho phép xóa nếu gói chưa từng phát sinh giao dịch mua nào trong lịch sử.
/// </summary>
public record DeletePackageCommand(long Id);
