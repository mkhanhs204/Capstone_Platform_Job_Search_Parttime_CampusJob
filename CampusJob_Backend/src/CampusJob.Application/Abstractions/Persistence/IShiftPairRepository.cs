using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

/// <summary>Cặp ca tìm theo lượt quét: mã cặp, chủ cặp và đơn ca 2 dùng để khóa.</summary>
public sealed record ShiftPairScanRow(long PairId, string JobSeekerId, long SecondaryApplicationId);

public interface IShiftPairRepository
{
    Task<ShiftPair?> GetBySecondaryAsync(long secondaryApplicationId, CancellationToken cancellationToken = default);
    Task<ShiftPair?> GetOwnedAsync(long pairId, string jobSeekerId, CancellationToken cancellationToken = default);
    /// <summary>Mọi cặp của ứng viên có đơn này ở vai ca 1 hoặc ca 2.</summary>
    Task<IReadOnlyList<ShiftPair>> GetByApplicationAsync(long applicationId, string jobSeekerId, CancellationToken cancellationToken = default);
    Task AddAsync(ShiftPair pair, CancellationToken cancellationToken = default);
    Task RemoveAsync(ShiftPair pair, CancellationToken cancellationToken = default);

    /// <summary>Cặp có ca đã không thành mà chưa được xử lý.</summary>
    Task<IReadOnlyList<ShiftPairScanRow>> GetPendingOutcomesAsync(int batchSize, long afterPairId, CancellationToken cancellationToken = default);
    /// <summary>Cặp mà cả hai đơn còn mở.</summary>
    Task<IReadOnlyList<ShiftPairScanRow>> GetOpenPairsAsync(int batchSize, long afterPairId, CancellationToken cancellationToken = default);
}
