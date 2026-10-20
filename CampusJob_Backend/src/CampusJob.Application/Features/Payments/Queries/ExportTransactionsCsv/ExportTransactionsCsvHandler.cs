using System.Text;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Queries.ExportTransactionsCsv;

public class ExportTransactionsCsvHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IUserAccountRepository _userAccountRepository;
    private readonly ICurrentUser _currentUser;

    public ExportTransactionsCsvHandler(
        IPackagePurchaseRepository purchaseRepository,
        IUserAccountRepository userAccountRepository,
        ICurrentUser currentUser)
    {
        _purchaseRepository = purchaseRepository;
        _userAccountRepository = userAccountRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<byte[]>> HandleAsync(
        ExportTransactionsCsvQuery query,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new ForbiddenException("Yêu cầu đăng nhập để xuất báo cáo giao dịch.");
        }

        var access = await _userAccountRepository.GetAccessAsync(currentUserId, cancellationToken);
        if (access == null || access.Status != AccountStatus.Active)
        {
            throw new ForbiddenException("Tài khoản chưa được kích hoạt hoặc không tồn tại.");
        }

        var role = access.Role.Trim().ToUpperInvariant();
        if (role != "MANAGER" && role != "ADMIN")
        {
            throw new ForbiddenException("Chỉ Quản lý (Manager) hoặc Quản trị viên (Admin) mới có quyền xuất báo cáo giao dịch.");
        }

        var items = await _purchaseRepository.GetAllFilteredTransactionsAsync(
            query.Search,
            query.RecruiterId,
            query.Status,
            query.FromDateUtc,
            query.ToDateUtc,
            cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("Mã đơn hàng,Mã hóa đơn,Mã nhà tuyển dụng,Tên công ty,Mã gói,Tên gói,Số tiền (VNĐ),Trạng thái,Số tin thường,Số tin gấp,Thời hạn (ngày),Thời gian giao dịch (UTC)");

        foreach (var item in items)
        {
            var line = $"{item.OrderCode},{item.PurchaseId},\"{EscapeCsv(item.RecruiterId)}\",\"{EscapeCsv(item.CompanyName)}\",{item.PackageId},\"{EscapeCsv(item.PackageName)}\",{item.PricePaid},\"{item.Status}\",{item.NormalPostLimit ?? 0},{item.UrgentPostLimit ?? 0},{item.DurationDays ?? 0},{item.PurchasedAtUtc:yyyy-MM-dd HH:mm:ss}";
            sb.AppendLine(line);
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return Result<byte[]>.Success(bytes);
    }

    private static string EscapeCsv(string? field)
    {
        if (string.IsNullOrEmpty(field)) return string.Empty;
        return field.Replace("\"", "\"\"");
    }
}
