using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Queries.GetManagerTransactions;

public class GetManagerTransactionsHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IUserAccountRepository _userAccountRepository;
    private readonly ICurrentUser _currentUser;
    private readonly GetManagerTransactionsValidator _validator;

    public GetManagerTransactionsHandler(
        IPackagePurchaseRepository purchaseRepository,
        IUserAccountRepository userAccountRepository,
        ICurrentUser currentUser,
        GetManagerTransactionsValidator validator)
    {
        _purchaseRepository = purchaseRepository;
        _userAccountRepository = userAccountRepository;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result<ManagerTransactionsResultDto>> HandleAsync(
        GetManagerTransactionsQuery query,
        CancellationToken cancellationToken = default)
    {
        // 1. Xác thực người dùng
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new ForbiddenException("Yêu cầu đăng nhập để truy cập lịch sử giao dịch.");
        }

        // 2. Kiểm tra vai trò & trạng thái tài khoản
        var access = await _userAccountRepository.GetAccessAsync(currentUserId, cancellationToken);
        if (access == null || access.Status != AccountStatus.Active)
        {
            throw new ForbiddenException("Tài khoản chưa được kích hoạt hoặc không tồn tại.");
        }

        var role = access.Role.Trim().ToUpperInvariant();
        if (role != "MANAGER" && role != "ADMIN")
        {
            throw new ForbiddenException("Chỉ Quản lý (Manager) hoặc Quản trị viên (Admin) mới có quyền giám sát toàn bộ giao dịch.");
        }

        // 3. Kiểm tra tính hợp lệ của tham số lọc
        _validator.Validate(query);

        // 4. Lấy thống kê tổng quan (Summary)
        var summary = await _purchaseRepository.GetTransactionSummaryAsync(
            query.Search,
            query.RecruiterId,
            query.Status,
            query.FromDateUtc,
            query.ToDateUtc,
            cancellationToken);

        // 5. Lấy danh sách giao dịch phân trang
        var transactions = await _purchaseRepository.GetManagerTransactionsAsync(
            query.Search,
            query.RecruiterId,
            query.Status,
            query.FromDateUtc,
            query.ToDateUtc,
            query.PageNumber,
            query.PageSize,
            cancellationToken);

        return Result<ManagerTransactionsResultDto>.Success(
            new ManagerTransactionsResultDto(summary, transactions));
    }
}
