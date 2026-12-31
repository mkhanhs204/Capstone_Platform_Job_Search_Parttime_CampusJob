using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.ShiftPairs;

/// <summary>Bỏ ghép chỉ xóa dòng ghép cặp; hai đơn giữ nguyên.</summary>
public class DeleteShiftPairHandler(
    IShiftPairRepository pairs,
    ICurrentUser currentUser,
    IUserRepository users,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(long pairId, CancellationToken cancellationToken = default)
    {
        var owner = await ShiftPairAccess.RequireSeekerAsync(currentUser, users, cancellationToken);
        var pair = await pairs.GetOwnedAsync(pairId, owner, cancellationToken)
            ?? throw new AppException(ErrorCode.ShiftPairNotFound);
        await pairs.RemoveAsync(pair, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }
}
