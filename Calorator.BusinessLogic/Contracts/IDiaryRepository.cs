using Calorator.BusinessLogic.Models;

namespace Calorator.BusinessLogic.Contracts;

/// <summary>
/// Persistence boundary for the diary. Implementations must store product snapshots,
/// enforce UserId on reads and writes, and assign positive entry identifiers.
/// A guest is represented by a persistent user identifier provided by the account layer.
/// </summary>
public interface IDiaryRepository
{
    Task<DiaryEntry> AddEntryAsync(NewDiaryEntry entry, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiaryEntry>> GetEntriesAsync(int userId, DateOnly date, CancellationToken cancellationToken = default);
    Task<DiaryEntry?> GetEntryAsync(int userId, int entryId, CancellationToken cancellationToken = default);
    Task<bool> UpdateEntryAsync(DiaryEntryUpdate update, CancellationToken cancellationToken = default);
    Task<bool> DeleteEntryAsync(int userId, int entryId, CancellationToken cancellationToken = default);

    Task<WaterEntry> AddWaterAsync(NewWaterEntry entry, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WaterEntry>> GetWaterAsync(int userId, DateOnly date, CancellationToken cancellationToken = default);
    Task<bool> UpdateWaterAsync(int userId, int entryId, int milliliters, CancellationToken cancellationToken = default);
    Task<bool> DeleteWaterAsync(int userId, int entryId, CancellationToken cancellationToken = default);
}
