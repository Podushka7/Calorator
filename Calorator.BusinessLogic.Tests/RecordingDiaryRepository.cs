using Calorator.BusinessLogic.Contracts;
using Calorator.BusinessLogic.Models;

namespace Calorator.BusinessLogic.Tests;

/// <summary>Test double for the repository contract; production persistence is tested separately.</summary>
internal sealed class RecordingDiaryRepository : IDiaryRepository
{
    private int _nextEntryId = 1;
    private int _nextWaterId = 1;

    public List<DiaryEntry> Entries { get; } = [];
    public List<WaterEntry> WaterEntries { get; } = [];
    public int AddEntryCalls { get; private set; }
    public int GetEntriesCalls { get; private set; }
    public int DeleteEntryCalls { get; private set; }
    public int AddWaterCalls { get; private set; }
    public int GetWaterCalls { get; private set; }
    public int DeleteWaterCalls { get; private set; }
    public NewDiaryEntry? LastAddedEntry { get; private set; }
    public NewWaterEntry? LastAddedWater { get; private set; }

    public Func<NewDiaryEntry, DiaryEntry>? AddEntryOverride { get; set; }
    public Func<int, DateOnly, IReadOnlyList<DiaryEntry>?>? GetEntriesOverride { get; set; }
    public Func<NewWaterEntry, WaterEntry>? AddWaterOverride { get; set; }
    public Func<int, DateOnly, IReadOnlyList<WaterEntry>?>? GetWaterOverride { get; set; }

    public Task<DiaryEntry> AddEntryAsync(NewDiaryEntry entry, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AddEntryCalls++;
        LastAddedEntry = entry;
        var saved = AddEntryOverride?.Invoke(entry) ?? new DiaryEntry(
            _nextEntryId++, entry.UserId, entry.Date, entry.MealType, entry.Product, entry.Grams, entry.Nutrition);
        if (AddEntryOverride is null) Entries.Add(saved);
        return Task.FromResult(saved);
    }

    public Task<IReadOnlyList<DiaryEntry>> GetEntriesAsync(
        int userId, DateOnly date, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GetEntriesCalls++;
        IReadOnlyList<DiaryEntry>? result = GetEntriesOverride is null
            ? Entries.Where(e => e.UserId == userId && e.Date == date).ToArray()
            : GetEntriesOverride(userId, date);
        return Task.FromResult(result!);
    }

    public Task<bool> DeleteEntryAsync(int userId, int entryId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DeleteEntryCalls++;
        int index = Entries.FindIndex(e => e.UserId == userId && e.Id == entryId);
        if (index < 0) return Task.FromResult(false);
        Entries.RemoveAt(index);
        return Task.FromResult(true);
    }

    public Task<DiaryEntry?> GetEntryAsync(int userId, int entryId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Entries.Find(entry => entry.UserId == userId && entry.Id == entryId));
    }

    public Task<bool> UpdateEntryAsync(
        DiaryEntryUpdate update, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int index = Entries.FindIndex(entry => entry.UserId == update.UserId &&
            entry.Id == update.EntryId && entry.Product == update.ExpectedProduct);
        if (index < 0) return Task.FromResult(false);

        var existing = Entries[index];
        Entries[index] = existing with
        {
            Product = update.UpdatedProduct,
            Grams = update.Grams,
            MealType = update.MealType,
            Nutrition = update.Nutrition
        };
        return Task.FromResult(true);
    }

    public Task<WaterEntry> AddWaterAsync(NewWaterEntry entry, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AddWaterCalls++;
        LastAddedWater = entry;
        var saved = AddWaterOverride?.Invoke(entry) ?? new WaterEntry(
            _nextWaterId++, entry.UserId, entry.Date, entry.Time, entry.Milliliters);
        if (AddWaterOverride is null) WaterEntries.Add(saved);
        return Task.FromResult(saved);
    }

    public Task<IReadOnlyList<WaterEntry>> GetWaterAsync(
        int userId, DateOnly date, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GetWaterCalls++;
        IReadOnlyList<WaterEntry>? result = GetWaterOverride is null
            ? WaterEntries.Where(e => e.UserId == userId && e.Date == date).ToArray()
            : GetWaterOverride(userId, date);
        return Task.FromResult(result!);
    }

    public Task<bool> DeleteWaterAsync(int userId, int entryId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DeleteWaterCalls++;
        int index = WaterEntries.FindIndex(e => e.UserId == userId && e.Id == entryId);
        if (index < 0) return Task.FromResult(false);
        WaterEntries.RemoveAt(index);
        return Task.FromResult(true);
    }

    public Task<bool> UpdateWaterAsync(
        int userId, int entryId, int milliliters, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int index = WaterEntries.FindIndex(entry => entry.UserId == userId && entry.Id == entryId);
        if (index < 0) return Task.FromResult(false);

        WaterEntries[index] = WaterEntries[index] with { Milliliters = milliliters };
        return Task.FromResult(true);
    }
}
