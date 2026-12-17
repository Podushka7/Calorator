using Calorator.BusinessLogic.Models;
using Calorator.BusinessLogic.Services;

namespace Calorator.BusinessLogic.Tests;

public sealed class WaterAndSummaryTests
{
    private static readonly DateOnly Day = new(2026, 10, 24);
    private static readonly ProductData CottageCheese = new("Творог", "04640009499755", 121, 48, 15, 9);
    private static readonly ProductData Rice = new("Рис", null, 200, 4, 1, 40);
    private static readonly ProductSnapshot Snapshot = new("Творог", "04640009499755", 121, 48, 15, 9);

    [Fact]
    public async Task AddWater_SavesExplicitTimeAndVolume()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);
        var time = new TimeOnly(13, 45);

        WaterEntry saved = await service.AddWaterAsync(7, Day, 350, time);

        Assert.Equal(1, saved.Id);
        Assert.Equal(7, saved.UserId);
        Assert.Equal(Day, saved.Date);
        Assert.Equal(time, saved.Time);
        Assert.Equal(350, saved.Milliliters);
        Assert.Equal(saved.Time, repository.LastAddedWater!.Time);
        Assert.Equal(1, repository.AddWaterCalls);
    }

    [Fact]
    public async Task AddWater_UsesClockLocalTimeWhenTimeIsOmitted()
    {
        var repository = new RecordingDiaryRepository();
        var clock = new FixedUtcTimeProvider(new DateTimeOffset(2026, 10, 24, 16, 25, 30, TimeSpan.Zero));
        var service = new DiaryService(repository, clock);

        WaterEntry saved = await service.AddWaterAsync(7, Day, 250);

        Assert.Equal(new TimeOnly(16, 25, 30), saved.Time);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public async Task AddWater_RejectsNonpositiveVolumeBeforeWrite(int milliliters)
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.AddWaterAsync(7, Day, milliliters));

        Assert.Equal(0, repository.AddWaterCalls);
    }

    [Fact]
    public async Task AddWater_RejectsInvalidUserAndDateBeforeWrite()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.AddWaterAsync(0, Day, 250));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.AddWaterAsync(7, default, 250));

        Assert.Equal(0, repository.AddWaterCalls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AddWater_RejectsRepositoryRecordWithWrongIdentity(int defect)
    {
        var repository = new RecordingDiaryRepository
        {
            AddWaterOverride = entry => new WaterEntry(
                defect == 0 ? 0 : 1,
                defect == 1 ? 8 : entry.UserId,
                defect == 2 ? Day.AddDays(1) : entry.Date,
                entry.Time, entry.Milliliters)
        };
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AddWaterAsync(7, Day, 250));

        Assert.Equal(1, repository.AddWaterCalls);
    }

    [Fact]
    public async Task GetWater_ReturnsOnlyRequestedUserAndDaySortedByTimeThenId()
    {
        var repository = new RecordingDiaryRepository();
        repository.WaterEntries.AddRange(
        [
            Water(4, 7, Day, 14, 200),
            Water(5, 8, Day, 8, 200),
            Water(3, 7, Day, 8, 200),
            Water(2, 7, Day, 8, 200),
            Water(1, 7, Day.AddDays(1), 8, 200),
            Water(6, 7, Day, 11, 200)
        ]);
        var service = new DiaryService(repository);

        IReadOnlyList<WaterEntry> result = await service.GetWaterAsync(7, Day);

        Assert.Equal(new[] { 2, 3, 6, 4 }, result.Select(e => e.Id).ToArray());
        Assert.Equal(1, repository.GetWaterCalls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task GetWater_RejectsRepositoryLeakOrNullResult(int defect)
    {
        var repository = new RecordingDiaryRepository
        {
            GetWaterOverride = (_, _) => defect switch
            {
                0 => [Water(1, 8, Day, 8, 250)],
                1 => [Water(1, 7, Day.AddDays(1), 8, 250)],
                _ => null
            }
        };
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetWaterAsync(7, Day));
    }

    [Fact]
    public async Task GetWater_RejectsInvalidUserAndDateBeforeRepositoryCall()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetWaterAsync(0, Day));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetWaterAsync(7, default));

        Assert.Equal(0, repository.GetWaterCalls);
    }

    [Fact]
    public async Task DeleteWater_RespectsOwnerAndReportsMissingRecords()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);
        WaterEntry saved = await service.AddWaterAsync(7, Day, 250, new TimeOnly(10, 0));

        Assert.False(await service.DeleteWaterAsync(8, saved.Id));
        Assert.Single(repository.WaterEntries);
        Assert.True(await service.DeleteWaterAsync(7, saved.Id));
        Assert.False(await service.DeleteWaterAsync(7, saved.Id));
        Assert.Empty(await service.GetWaterAsync(7, Day));
    }

    [Fact]
    public async Task DeleteWater_RejectsInvalidIdsBeforeRepositoryCall()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.DeleteWaterAsync(0, 1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.DeleteWaterAsync(7, 0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.DeleteWaterAsync(7, -1));

        Assert.Equal(0, repository.DeleteWaterCalls);
    }

    [Fact]
    public async Task CancelledWaterOperations_DoNotTouchRepository()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.AddWaterAsync(7, Day, 250, cancellationToken: source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.GetWaterAsync(7, Day, source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.DeleteWaterAsync(7, 1, source.Token));

        Assert.Equal(0, repository.AddWaterCalls);
        Assert.Equal(0, repository.GetWaterCalls);
        Assert.Equal(0, repository.DeleteWaterCalls);
    }

    [Fact]
    public async Task DailySummary_SumsFoodAndWaterAndCalculatesGoalProgress()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);
        await service.AddEntryAsync(7, Day, MealType.Breakfast, CottageCheese, 150);
        await service.AddEntryAsync(7, Day, MealType.Lunch, Rice, 100);
        await service.AddWaterAsync(7, Day, 250, new TimeOnly(9, 0));
        await service.AddWaterAsync(7, Day, 500, new TimeOnly(12, 0));
        await service.AddEntryAsync(8, Day, MealType.Lunch, CottageCheese, 100);
        await service.AddWaterAsync(8, Day, 800, new TimeOnly(13, 0));
        await service.AddEntryAsync(7, Day.AddDays(1), MealType.Lunch, CottageCheese, 100);

        DailySummary result = await service.GetDailySummaryAsync(7, Day, 500);

        Assert.Equal(Day, result.Date);
        Assert.Equal(2, result.EntriesCount);
        Assert.Equal(new NutritionValues(381.5, 76, 23.5, 53.5), result.Nutrition);
        Assert.Equal(750, result.WaterMilliliters);
        Assert.Equal(0.75, result.WaterLiters, 8);
        Assert.Equal(500, result.CalorieGoal);
        Assert.Equal(118.5, result.CaloriesRemaining);
        Assert.Equal(76.3, result.GoalCompletionPercent!.Value, 8);
    }

    [Fact]
    public async Task DailySummary_EmptyDayWithoutGoalReturnsZerosAndNoProgress()
    {
        var service = new DiaryService(new RecordingDiaryRepository());

        DailySummary result = await service.GetDailySummaryAsync(7, Day);

        Assert.Equal(0, result.EntriesCount);
        Assert.Equal(NutritionValues.Zero, result.Nutrition);
        Assert.Equal(0, result.WaterMilliliters);
        Assert.Equal(0, result.WaterLiters);
        Assert.Null(result.CalorieGoal);
        Assert.Null(result.CaloriesRemaining);
        Assert.Null(result.GoalCompletionPercent);
    }

    [Fact]
    public async Task DailySummary_GoalCompletionCanExceedOneHundredPercent()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);
        await service.AddEntryAsync(7, Day, MealType.Lunch, CottageCheese, 100);

        DailySummary result = await service.GetDailySummaryAsync(7, Day, 100);

        Assert.Equal(121, result.GoalCompletionPercent);
        Assert.Equal(-21, result.CaloriesRemaining);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public async Task DailySummary_RejectsInvalidCalorieGoalBeforeRead(double goal)
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetDailySummaryAsync(7, Day, goal));

        Assert.Equal(0, repository.GetEntriesCalls);
        Assert.Equal(0, repository.GetWaterCalls);
    }

    [Fact]
    public async Task DailySummary_RejectsInvalidUserAndDateBeforeRead()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetDailySummaryAsync(0, Day));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetDailySummaryAsync(7, default));

        Assert.Equal(0, repository.GetEntriesCalls);
        Assert.Equal(0, repository.GetWaterCalls);
    }

    [Fact]
    public async Task DailySummary_RejectsNonfiniteNutritionReturnedByRepository()
    {
        var repository = new RecordingDiaryRepository();
        repository.Entries.Add(new DiaryEntry(
            1, 7, Day, MealType.Lunch, Snapshot, 100,
            new NutritionValues(121, double.PositiveInfinity, 15, 9)));
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetDailySummaryAsync(7, Day));
    }

    [Fact]
    public async Task DailySummary_RejectsOverflowInNutritionSum()
    {
        var repository = new RecordingDiaryRepository();
        repository.Entries.Add(new DiaryEntry(
            1, 7, Day, MealType.Lunch, Snapshot, 100,
            new NutritionValues(double.MaxValue, 1, 1, 1)));
        repository.Entries.Add(new DiaryEntry(
            2, 7, Day, MealType.Dinner, Snapshot, 100,
            new NutritionValues(double.MaxValue, 1, 1, 1)));
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetDailySummaryAsync(7, Day));
    }

    [Fact]
    public async Task DailySummary_RejectsNonpositiveWaterVolumeReturnedByRepository()
    {
        var repository = new RecordingDiaryRepository();
        repository.WaterEntries.Add(Water(1, 7, Day, 8, 0));
        var service = new DiaryService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetDailySummaryAsync(7, Day));
    }

    [Fact]
    public async Task DailySummary_StopsOnCancellationBeforeRepositoryRead()
    {
        var repository = new RecordingDiaryRepository();
        var service = new DiaryService(repository);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.GetDailySummaryAsync(7, Day, cancellationToken: source.Token));

        Assert.Equal(0, repository.GetEntriesCalls);
        Assert.Equal(0, repository.GetWaterCalls);
    }

    private static WaterEntry Water(int id, int userId, DateOnly date, int hour, int ml) =>
        new(id, userId, date, new TimeOnly(hour, 0), ml);

    private sealed class FixedUtcTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
