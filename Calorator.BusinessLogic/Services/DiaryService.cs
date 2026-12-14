using Calorator.BusinessLogic.Contracts;
using Calorator.BusinessLogic.Models;

namespace Calorator.BusinessLogic.Services;

/// <summary>Coordinates validated diary changes and daily totals for one account at a time.</summary>
public sealed class DiaryService
{
    private readonly IDiaryRepository _repository;
    private readonly TimeProvider _clock;

    public DiaryService(IDiaryRepository repository, TimeProvider? clock = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<DiaryEntry> AddEntryAsync(
        int userId,
        DateOnly date,
        MealType mealType,
        ProductData product,
        double grams,
        CancellationToken cancellationToken = default)
    {
        ValidateUserAndDate(userId, date);
        if (!Enum.IsDefined(mealType))
            throw new ArgumentOutOfRangeException(nameof(mealType));
        cancellationToken.ThrowIfCancellationRequested();

        ProductSnapshot snapshot = NutritionCalculator.CompleteProduct(product);
        NutritionValues portion = NutritionCalculator.CalculatePortion(snapshot, grams);
        var draft = new NewDiaryEntry(userId, date, mealType, snapshot, grams, portion);
        DiaryEntry saved = await _repository.AddEntryAsync(draft, cancellationToken);
        if (saved.Id <= 0 || saved.UserId != userId || saved.Date != date)
            throw new InvalidOperationException("Хранилище вернуло некорректную запись дневника.");
        return saved;
    }

    public async Task<IReadOnlyList<DiaryEntry>> GetEntriesAsync(
        int userId, DateOnly date, CancellationToken cancellationToken = default)
    {
        ValidateUserAndDate(userId, date);
        cancellationToken.ThrowIfCancellationRequested();
        var entries = await _repository.GetEntriesAsync(userId, date, cancellationToken);
        if (entries is null || entries.Any(e => e.UserId != userId || e.Date != date))
            throw new InvalidOperationException("Хранилище вернуло записи другого пользователя или дня.");
        return entries.OrderBy(e => e.MealType).ThenBy(e => e.Id).ToArray();
    }

    public async Task<bool> UpdateEntryAsync(
        int userId, int entryId, string productName, double grams, MealType mealType,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productName))
            throw new ArgumentException("Укажите название продукта.", nameof(productName));
        return await UpdateEntryCoreAsync(userId, entryId, grams, mealType,
            productName.Trim(), null, cancellationToken);
    }

    public Task<bool> UpdateEntryProductAsync(
        int userId, int entryId, ProductData? replacementProduct, double grams, MealType mealType,
        CancellationToken cancellationToken = default) =>
        UpdateEntryCoreAsync(userId, entryId, grams, mealType, null, replacementProduct, cancellationToken);

    private async Task<bool> UpdateEntryCoreAsync(
        int userId, int entryId, double grams, MealType mealType, string? productName,
        ProductData? replacementProduct, CancellationToken cancellationToken)
    {
        ValidateUser(userId);
        if (entryId <= 0) throw new ArgumentOutOfRangeException(nameof(entryId));
        if (!double.IsFinite(grams) || grams <= 0)
            throw new ArgumentOutOfRangeException(nameof(grams), "Масса порции должна быть больше нуля.");
        if (!Enum.IsDefined(mealType))
            throw new ArgumentOutOfRangeException(nameof(mealType), "Выберите приём пищи.");
        cancellationToken.ThrowIfCancellationRequested();

        DiaryEntry? current = await _repository.GetEntryAsync(userId, entryId, cancellationToken);
        if (current is null) return false;
        if (current.Id != entryId || current.UserId != userId)
            throw new InvalidOperationException("Хранилище вернуло некорректную запись дневника.");

        ProductSnapshot snapshot = current.Product;
        if (replacementProduct is not null)
            snapshot = NutritionCalculator.CompleteProduct(replacementProduct);
        else if (productName is not null)
            snapshot = snapshot with { Name = productName };

        NutritionValues portion = NutritionCalculator.CalculatePortion(snapshot, grams);
        cancellationToken.ThrowIfCancellationRequested();
        var update = new DiaryEntryUpdate
        {
            UserId = userId,
            EntryId = entryId,
            ExpectedProduct = current.Product,
            UpdatedProduct = snapshot,
            Grams = grams,
            MealType = mealType,
            Nutrition = portion
        };
        return await _repository.UpdateEntryAsync(update, cancellationToken);
    }

    public Task<bool> DeleteEntryAsync(int userId, int entryId, CancellationToken cancellationToken = default)
    {
        ValidateUser(userId);
        if (entryId <= 0) throw new ArgumentOutOfRangeException(nameof(entryId));
        cancellationToken.ThrowIfCancellationRequested();
        return _repository.DeleteEntryAsync(userId, entryId, cancellationToken);
    }

    public async Task<WaterEntry> AddWaterAsync(
        int userId,
        DateOnly date,
        int milliliters,
        TimeOnly? time = null,
        CancellationToken cancellationToken = default)
    {
        ValidateUserAndDate(userId, date);
        if (milliliters <= 0)
            throw new ArgumentOutOfRangeException(nameof(milliliters), "Объём воды должен быть больше нуля.");
        cancellationToken.ThrowIfCancellationRequested();

        TimeOnly recordedTime = time ?? TimeOnly.FromDateTime(_clock.GetLocalNow().DateTime);
        var draft = new NewWaterEntry(userId, date, recordedTime, milliliters);
        WaterEntry saved = await _repository.AddWaterAsync(draft, cancellationToken);
        if (saved.Id <= 0 || saved.UserId != userId || saved.Date != date)
            throw new InvalidOperationException("Хранилище вернуло некорректную запись о воде.");
        return saved;
    }

    public async Task<IReadOnlyList<WaterEntry>> GetWaterAsync(
        int userId, DateOnly date, CancellationToken cancellationToken = default)
    {
        ValidateUserAndDate(userId, date);
        cancellationToken.ThrowIfCancellationRequested();
        var entries = await _repository.GetWaterAsync(userId, date, cancellationToken);
        if (entries is null || entries.Any(e => e.UserId != userId || e.Date != date))
            throw new InvalidOperationException("Хранилище вернуло записи о воде другого пользователя или дня.");
        return entries.OrderBy(e => e.Time).ThenBy(e => e.Id).ToArray();
    }

    public Task<bool> UpdateWaterAsync(
        int userId, int entryId, int milliliters, CancellationToken cancellationToken = default)
    {
        ValidateUser(userId);
        if (entryId <= 0) throw new ArgumentOutOfRangeException(nameof(entryId));
        if (milliliters <= 0)
            throw new ArgumentOutOfRangeException(nameof(milliliters), "Объём воды должен быть больше нуля.");
        cancellationToken.ThrowIfCancellationRequested();
        return _repository.UpdateWaterAsync(userId, entryId, milliliters, cancellationToken);
    }

    public Task<bool> DeleteWaterAsync(int userId, int entryId, CancellationToken cancellationToken = default)
    {
        ValidateUser(userId);
        if (entryId <= 0) throw new ArgumentOutOfRangeException(nameof(entryId));
        cancellationToken.ThrowIfCancellationRequested();
        return _repository.DeleteWaterAsync(userId, entryId, cancellationToken);
    }

    public async Task<DailySummary> GetDailySummaryAsync(
        int userId,
        DateOnly date,
        double? calorieGoal = null,
        CancellationToken cancellationToken = default)
    {
        ValidateUserAndDate(userId, date);
        if (calorieGoal is double goal && (!double.IsFinite(goal) || goal <= 0))
            throw new ArgumentOutOfRangeException(nameof(calorieGoal), "Цель по калориям должна быть больше нуля.");

        var entries = await GetEntriesAsync(userId, date, cancellationToken);
        var water = await GetWaterAsync(userId, date, cancellationToken);
        NutritionValues total = NutritionValues.Zero;
        foreach (DiaryEntry entry in entries)
        {
            total += entry.Nutrition;
            if (!double.IsFinite(total.Calories) || !double.IsFinite(total.Protein) ||
                !double.IsFinite(total.Fat) || !double.IsFinite(total.Carbohydrates))
                throw new InvalidOperationException("Сумма КБЖУ за день слишком велика.");
        }

        long waterMilliliters = 0;
        foreach (WaterEntry entry in water)
        {
            if (entry.Milliliters <= 0)
                throw new InvalidOperationException("Хранилище вернуло некорректный объём воды.");
            waterMilliliters = checked(waterMilliliters + entry.Milliliters);
        }

        return new DailySummary(date, entries.Count, total, waterMilliliters, calorieGoal);
    }

    private static void ValidateUserAndDate(int userId, DateOnly date)
    {
        ValidateUser(userId);
        if (date == default) throw new ArgumentOutOfRangeException(nameof(date));
    }

    private static void ValidateUser(int userId)
    {
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
    }
}
