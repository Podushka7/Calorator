using Calorator.BusinessLogic.Models;
using Calorator.BusinessLogic.Services;

namespace Calorator.BusinessLogic.Tests;

public sealed class DiaryServiceTests
{
    private static readonly DateOnly Day = new(2026, 10, 24);
    private static readonly ProductData CottageCheese = new("Творог", "04640009499755", 121, 48, 15, 9);
    private static readonly ProductSnapshot Snapshot = new("Творог", "04640009499755", 121, 48, 15, 9);

    [Fact]
    public void Constructor_RequiresRepository()
    {
        Assert.Throws<ArgumentNullException>(() => new DiaryService(null!));
    }

    [Fact]
    public async Task AddEntry_CalculatesPortionAndPassesCompleteSnapshotToRepository()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        DiaryEntry saved = await service.AddEntryAsync(
            7, Day, MealType.Lunch, CottageCheese with { Name = " Творог " }, 150);

        Assert.Equal(1, saved.Id);
        Assert.Equal(7, saved.UserId);
        Assert.Equal(Day, saved.Date);
        Assert.Equal(MealType.Lunch, saved.MealType);
        Assert.Equal("Творог", saved.Product.Name);
        Assert.Equal("04640009499755", saved.Product.Barcode);
        Assert.Equal(new NutritionValues(181.5, 72, 22.5, 13.5), saved.Nutrition);
        Assert.Equal(150, saved.Grams);
        Assert.Equal(1, repository.AddEntryCalls);
        Assert.Equal(saved.Product, repository.LastAddedEntry!.Product);
        Assert.Equal(saved.Nutrition, repository.LastAddedEntry.Nutrition);
    }

    [Fact]
    public async Task AddEntry_SnapshotKeepsOldProductValuesAfterCatalogChange()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);
        ProductData updatedCatalogProduct = CottageCheese;

        DiaryEntry saved = await service.AddEntryAsync(7, Day, MealType.Breakfast, updatedCatalogProduct, 100);
        updatedCatalogProduct = updatedCatalogProduct with { CaloriesPer100g = 200, Name = "Новый творог" };

        DiaryEntry oldEntry = Assert.Single(await service.GetEntriesAsync(7, Day));
        Assert.Equal(121, oldEntry.Product.CaloriesPer100g);
        Assert.Equal(121, oldEntry.Nutrition.Calories);
        Assert.Equal(saved, oldEntry);
        Assert.Equal(200, updatedCatalogProduct.CaloriesPer100g);
    }

    [Fact]
    public async Task AddEntry_DoesNotWriteWhenNutritionIsMissing()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AddEntryAsync(
            7, Day, MealType.Lunch, CottageCheese with { FatPer100g = null }, 100));

        Assert.Equal(0, repository.AddEntryCalls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task AddEntry_RejectsInvalidUserBeforeWrite(int userId)
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.AddEntryAsync(userId, Day, MealType.Lunch, CottageCheese, 100));

        Assert.Equal(0, repository.AddEntryCalls);
    }

    [Fact]
    public async Task AddEntry_RejectsMissingDateAndUnknownMealBeforeWrite()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.AddEntryAsync(7, default, MealType.Lunch, CottageCheese, 100));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.AddEntryAsync(7, Day, (MealType)99, CottageCheese, 100));

        Assert.Equal(0, repository.AddEntryCalls);
    }

    [Fact]
    public async Task AddEntry_RejectsInvalidMassBeforeWrite()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.AddEntryAsync(7, Day, MealType.Lunch, CottageCheese, 0));

        Assert.Equal(0, repository.AddEntryCalls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AddEntry_RejectsRepositoryRecordWithWrongIdentity(int defect)
    {
        var repository = new RecordingDiaryRepository
        {
            AddEntryOverride = entry => new DiaryEntry(
                defect == 0 ? 0 : 1,
                defect == 1 ? 99 : entry.UserId,
                defect == 2 ? Day.AddDays(1) : entry.Date,
                entry.MealType, entry.Product, entry.Grams, entry.Nutrition)
        };
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AddEntryAsync(7, Day, MealType.Lunch, CottageCheese, 100));

        Assert.Equal(1, repository.AddEntryCalls);
    }

    [Fact]
    public async Task GetEntries_ReturnsOnlyRequestedUserAndDaySortedByMealThenId()
    {
        var repository = new RecordingDiaryRepository();
        repository.Entries.AddRange(
        [
            Entry(4, 7, Day, MealType.Dinner),
            Entry(5, 8, Day, MealType.Breakfast),
            Entry(3, 7, Day, MealType.Breakfast),
            Entry(2, 7, Day, MealType.Breakfast),
            Entry(1, 7, Day.AddDays(1), MealType.Breakfast),
            Entry(6, 7, Day, MealType.Lunch)
        ]);
        var service = new DiaryService(repository);

        IReadOnlyList<DiaryEntry> result = await service.GetEntriesAsync(7, Day);

        Assert.Equal(new[] { 2, 3, 6, 4 }, result.Select(e => e.Id).ToArray());
        Assert.Equal(1, repository.GetEntriesCalls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task GetEntries_RejectsRepositoryLeakOrNullResult(int defect)
    {
        var repository = new RecordingDiaryRepository
        {
            GetEntriesOverride = (_, _) => defect switch
            {
                0 => [Entry(1, 8, Day, MealType.Lunch)],
                1 => [Entry(1, 7, Day.AddDays(1), MealType.Lunch)],
                _ => null
            }
        };
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetEntriesAsync(7, Day));
    }

    [Fact]
    public async Task GetEntries_RejectsInvalidUserAndDateBeforeRepositoryCall()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetEntriesAsync(0, Day));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetEntriesAsync(7, default));

        Assert.Equal(0, repository.GetEntriesCalls);
    }

    [Fact]
    public async Task DeleteEntry_RespectsOwnerAndReportsMissingRecords()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);
        DiaryEntry saved = await service.AddEntryAsync(7, Day, MealType.Lunch, CottageCheese, 100);

        Assert.False(await service.DeleteEntryAsync(8, saved.Id));
        Assert.Single(repository.Entries);
        Assert.True(await service.DeleteEntryAsync(7, saved.Id));
        Assert.False(await service.DeleteEntryAsync(7, saved.Id));
        Assert.Empty(await service.GetEntriesAsync(7, Day));
    }

    [Fact]
    public async Task DeleteEntry_RejectsInvalidIdsBeforeRepositoryCall()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.DeleteEntryAsync(0, 1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.DeleteEntryAsync(7, 0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.DeleteEntryAsync(7, -1));

        Assert.Equal(0, repository.DeleteEntryCalls);
    }

    [Fact]
    public async Task CancelledOperations_DoNotTouchRepository()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.AddEntryAsync(7, Day, MealType.Lunch, CottageCheese, 100, source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.GetEntriesAsync(7, Day, source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.DeleteEntryAsync(7, 1, source.Token));

        Assert.Equal(0, repository.AddEntryCalls);
        Assert.Equal(0, repository.GetEntriesCalls);
        Assert.Equal(0, repository.DeleteEntryCalls);
    }

    private static DiaryEntry Entry(int id, int userId, DateOnly day, MealType meal) =>
        new(id, userId, day, meal, Snapshot, 100, new NutritionValues(121, 48, 15, 9));
}
