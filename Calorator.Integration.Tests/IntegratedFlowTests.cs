using System.ComponentModel;
using System.Net;
using System.Security.Principal;
using Calorator.BusinessLogic.Services;
using Calorator.Interface.Models;
using Calorator.Interface.Services;
using Calorator.Interface.UI;
using System.Runtime.ExceptionServices;
using Xunit;
using ActivityLevel = Calorator.BusinessLogic.Models.ActivityLevel;

namespace Calorator.Integration.Tests;

public sealed class IntegratedFlowTests
{
    private const string ProductJson = """
        {"Name":"Творог","Barcode":"04640009499755","CaloriesPer100g":121,
         "ProteinPer100g":48,"FatPer100g":15,"CarbohydratesPer100g":9}
        """;
    private static readonly DateTime Day = new(2026, 10, 24);

    [Fact]
    public async Task BarcodeToDiary_PersistsProductSnapshotPortionAndSettingsAcrossReopen()
    {
        using var file = new TemporaryDatabase();
        var store = new AppStore(file.Path);
        await store.InitializeAsync();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.OK, ProductJson));
        var app = new IntegratedBusinessLogic(store, client);

        ProductInfo product = Assert.IsType<ProductInfo>(await app.FindByBarcodeAsync("4640009499755"));
        Assert.Equal("04640009499755", product.Barcode);
        DiaryEntry entry = await app.AddToDiaryAsync(product, 150, MealType.Lunch, Day);
        await app.SaveSettingsAsync(new AppSettings { DisplayName = "Богдан", DailyCalorieGoal = 2000 });

        Assert.Equal(181.5, entry.Calories);
        Assert.Equal(72, entry.Protein);
        Assert.Equal(22.5, entry.Fat);
        Assert.Equal(13.5, entry.Carbohydrates);

        var reopenedStore = new AppStore(file.Path);
        await reopenedStore.InitializeAsync();
        var reopened = new IntegratedBusinessLogic(reopenedStore, client);
        DiaryEntry saved = Assert.Single(await reopened.GetDiaryEntriesAsync(Day));
        Assert.Equal(entry.Id, saved.Id);
        Assert.Equal("Творог", saved.Product.Name);
        Assert.Equal("04640009499755", saved.Product.Barcode);
        Assert.Equal(181.5, (await reopened.GetStatisticsAsync(Day)).TotalCalories);
        Assert.Equal("Богдан", (await reopened.LoadSettingsAsync()).DisplayName);
        Assert.Equal(2000, (await reopened.LoadSettingsAsync()).DailyCalorieGoal);
        Assert.True(await reopened.RemoveDiaryEntryAsync(saved.Id));
        Assert.Empty(await reopened.GetDiaryEntriesAsync(Day));
    }

    [Fact]
    public async Task ReopenedDiaryEntryUsesTheSamePortionValuesAsTheDailySummary()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        var product = new ProductInfo
        {
            Name = "Дробная порция", CaloriesPer100g = 31.1,
            ProteinPer100g = 4.1, FatPer100g = 5.2, CarbohydratesPer100g = 6.3
        };
        DiaryEntry added = await app.AddToDiaryAsync(product, 1.1, MealType.Lunch, Day);

        var reopened = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        DiaryEntry saved = Assert.Single(await reopened.GetDiaryEntriesAsync(Day));
        NutritionSummary summary = await reopened.GetStatisticsAsync(Day);
        Assert.Equal(added.Nutrition, saved.Nutrition);
        Assert.Equal(summary.TotalCalories, saved.Calories);
        Assert.Equal(summary.TotalProtein, saved.Protein);
        Assert.Equal(summary.TotalFat, saved.Fat);
        Assert.Equal(summary.TotalCarbohydrates, saved.Carbohydrates);
    }

    [Fact]
    public async Task GuestAndLocalCatalogAreAvailableAfterInitialization()
    {
        using var file = new TemporaryDatabase();
        var store = new AppStore(file.Path);
        await store.InitializeAsync();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(store, client);

        Assert.True(app.ActiveUserId > 0);
        Assert.Contains(await app.SearchProductsAsync("творог"), product => product.Name.Contains("Творог"));
        Assert.Null(await app.FindByBarcodeAsync("04640009499755"));
        Assert.Equal(store.GuestUserId, (await ReopenAsync(file.Path)).GuestUserId);
    }

    [Fact]
    public async Task DiaryAndWaterRepositoryAreScopedByUserAndDate()
    {
        using var file = new TemporaryDatabase();
        var store = new AppStore(file.Path);
        await store.InitializeAsync();
        int otherUser = await store.DataAccess.CreateUserAsync(new Calorator.Database.Models.User
        {
            Login = "other", PasswordHash = "test-hash", Name = "other"
        });
        var diary = new DiaryService(new SqliteDiaryRepository(store.Database));
        DateOnly day = DateOnly.FromDateTime(Day);
        var product = new Calorator.BusinessLogic.Models.ProductData("Творог", "04640009499755", 121, 48, 15, 9);

        var food = await diary.AddEntryAsync(store.GuestUserId, day, Calorator.BusinessLogic.Models.MealType.Lunch, product, 100);
        var water = await diary.AddWaterAsync(store.GuestUserId, day, 350, new TimeOnly(12, 15));

        Assert.Empty(await diary.GetEntriesAsync(otherUser, day));
        Assert.Empty(await diary.GetWaterAsync(otherUser, day));
        Assert.Empty(await diary.GetEntriesAsync(store.GuestUserId, day.AddDays(1)));
        Assert.False(await diary.DeleteEntryAsync(otherUser, food.Id));
        Assert.False(await diary.DeleteWaterAsync(otherUser, water.Id));
        var summary = await diary.GetDailySummaryAsync(store.GuestUserId, day, 2000);
        Assert.Equal(121, summary.Nutrition.Calories);
        Assert.Equal(350, summary.WaterMilliliters);
        Assert.Equal(0.35, summary.WaterLiters);
    }

    [Fact]
    public async Task RegistrationTransfersGuestDiaryWaterSettingsAndPersonalProduct()
    {
        using var file = new TemporaryDatabase();
        var store = new AppStore(file.Path);
        await store.InitializeAsync();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(store, client);
        var product = new ProductInfo
        {
            Name = "Домашний творог", Barcode = "04640009499755", CaloriesPer100g = 121,
            ProteinPer100g = 48, FatPer100g = 15, CarbohydratesPer100g = 9
        };
        await app.SavePersonalProductAsync(product);
        await app.AddToDiaryAsync(product, 100, MealType.Breakfast, Day);
        await app.AddWaterAsync(Day, 250);
        await app.SaveSettingsAsync(new AppSettings { DisplayName = "Богдан", DailyCalorieGoal = 2000 });

        AccountStatus account = await app.RegisterAsync("student", "secret-password");
        Assert.False(account.IsGuest);
        Assert.Equal("student", account.Login);
        Assert.Single(await app.GetDiaryEntriesAsync(Day));
        Assert.Single(await app.GetWaterAsync(Day));
        Assert.Equal("Богдан", (await app.LoadSettingsAsync()).DisplayName);
        Assert.Contains(await app.SearchProductsAsync("Домашний"), item => item.Barcode == product.Barcode);
        var persistedUser = await store.DataAccess.GetUserByLoginAsync("student");
        Assert.NotNull(persistedUser);
        Assert.NotEqual("secret-password", persistedUser.PasswordHash);
        Assert.StartsWith("pbkdf2-sha256$", persistedUser.PasswordHash);

        await app.SignOutAsync();
        Assert.True(app.CurrentAccount.IsGuest);
        Assert.Empty(await app.GetDiaryEntriesAsync(Day));
        Assert.Empty(await app.GetWaterAsync(Day));
        Assert.DoesNotContain(await app.SearchProductsAsync("Домашний"), item => item.Barcode == product.Barcode);
        Assert.Equal("Пользователь", (await app.LoadSettingsAsync()).DisplayName);

        var reopenedStore = await ReopenAsync(file.Path);
        var reopened = new IntegratedBusinessLogic(reopenedStore, client);
        await reopened.SignInAsync("student", "secret-password");
        Assert.Single(await reopened.GetDiaryEntriesAsync(Day));
        Assert.Single(await reopened.GetWaterAsync(Day));
        Assert.Equal("Богдан", (await reopened.LoadSettingsAsync()).DisplayName);
    }

    [Fact]
    public async Task AccountsRejectInvalidCredentialsAndKeepSeparateProgress()
    {
        using var file = new TemporaryDatabase();
        var store = await ReopenAsync(file.Path);
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(store, client);
        await Assert.ThrowsAsync<ArgumentException>(() => app.RegisterAsync(" ", "password"));
        await Assert.ThrowsAsync<ArgumentException>(() => app.RegisterAsync("first", ""));
        await Assert.ThrowsAsync<ArgumentException>(() => app.RegisterAsync("first", "   "));
        await app.RegisterAsync("first", "first-password");
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.SignInAsync("second", "password"));
        await app.AddWaterAsync(Day, 400);
        await app.SignOutAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => app.RegisterAsync("first", "another-password"));
        await app.RegisterAsync("second", "second-password");
        Assert.Empty(await app.GetWaterAsync(Day));
        await app.SignOutAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => app.SignInAsync("first", "wrong"));
        Assert.True(app.CurrentAccount.IsGuest);
        await app.SignInAsync("first", "first-password");
        Assert.Equal(400, Assert.Single(await app.GetWaterAsync(Day)).Milliliters);
    }

    [Fact]
    public async Task PartialOneCProductRequiresSupplementBeforeSaving()
    {
        using var file = new TemporaryDatabase();
        var store = await ReopenAsync(file.Path);
        const string partial = """
            {"Name":"Творог","Barcode":"04640009499755","CaloriesPer100g":121,
             "ProteinPer100g":48,"FatPer100g":null,"CarbohydratesPer100g":9}
            """;
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.OK, partial));
        var app = new IntegratedBusinessLogic(store, client);
        var error = await Assert.ThrowsAsync<IncompleteProductException>(
            () => app.FindByBarcodeAsync("04640009499755"));
        Assert.Equal("Творог", error.Product.Name);
        Assert.Null(error.Product.FatPer100g);
        Assert.Empty(await app.GetDiaryEntriesAsync(Day));
    }

    [Fact]
    public async Task ManualProductAndWaterArePersistentAndUserControlled()
    {
        using var file = new TemporaryDatabase();
        var store = await ReopenAsync(file.Path);
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(store, client);
        var manual = new ProductInfo
        {
            Name = "Ручной продукт", CaloriesPer100g = 80,
            ProteinPer100g = 1, FatPer100g = 2, CarbohydratesPer100g = 3
        };
        Assert.DoesNotContain(await app.SearchProductsAsync("Ручной"), p => p.Name == manual.Name);
        await app.SavePersonalProductAsync(manual);
        await app.SavePersonalProductAsync(new ProductInfo
        {
            Name = "Штрихкодный продукт", Barcode = "4640009499755",
            CaloriesPer100g = 80, ProteinPer100g = 1, FatPer100g = 2, CarbohydratesPer100g = 3
        });
        WaterRecord added = await app.AddWaterAsync(Day, 1250);

        var reopened = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        Assert.Contains(await reopened.SearchProductsAsync("Ручной"), p => p.Name == manual.Name);
        Assert.Equal("04640009499755", (await reopened.FindByBarcodeAsync("4640009499755"))?.Barcode);
        Assert.Equal(1250, Assert.Single(await reopened.GetWaterAsync(Day)).Milliliters);
        Assert.True(await reopened.RemoveWaterAsync(added.Id));
        Assert.Empty(await reopened.GetWaterAsync(Day));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => reopened.AddWaterAsync(Day, 0));
        ProductInfo preserved = await reopened.SavePersonalProductAsync(new ProductInfo
        {
            Name = "Нестандартный код", Barcode = "123", CaloriesPer100g = 1
        });
        Assert.Equal("123", preserved.Barcode);
    }

    [Fact]
    public async Task EditedDiaryEntryPersistsAndRecalculatesNutritionWithoutChangingCatalog()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.OK, ProductJson));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        var controller = new InterfaceController(app);
        ProductInfo product = Assert.IsType<ProductInfo>(await controller.FindByBarcode("04640009499755"));
        await app.SavePersonalProductAsync(product);

        DiaryEntry added = await controller.AddToDiary(product, 100, MealType.Breakfast, Day);
        DiaryEntry other = await controller.AddToDiary(product, 50, MealType.Snack, Day);

        Assert.True(await controller.UpdateDiaryEntry(added.Id, " Творог домашний ", 150, MealType.Lunch));

        var reopened = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        IReadOnlyList<DiaryEntry> entries = await reopened.GetDiaryEntriesAsync(Day);
        Assert.Equal(2, entries.Count);
        DiaryEntry edited = Assert.Single(entries, entry => entry.Id == added.Id);
        Assert.Equal(Day, edited.Date);
        Assert.Equal(MealType.Lunch, edited.MealType);
        Assert.Equal("Творог домашний", edited.Product.Name);
        Assert.Equal(product.Barcode, edited.Product.Barcode);
        Assert.Equal(product.CaloriesPer100g, edited.Product.CaloriesPer100g);
        Assert.Equal(product.ProteinPer100g, edited.Product.ProteinPer100g);
        Assert.Equal(product.FatPer100g, edited.Product.FatPer100g);
        Assert.Equal(product.CarbohydratesPer100g, edited.Product.CarbohydratesPer100g);
        Assert.Equal(150, edited.Grams);
        Assert.Equal(181.5, edited.Calories);
        Assert.Equal(72, edited.Protein);
        Assert.Equal(22.5, edited.Fat);
        Assert.Equal(13.5, edited.Carbohydrates);
        Assert.Equal(50, Assert.Single(entries, entry => entry.Id == other.Id).Grams);
        Assert.Equal("Творог", (await reopened.FindByBarcodeAsync(product.Barcode))?.Name);
        Assert.Empty(await reopened.SearchProductsAsync("Творог домашний"));

        NutritionSummary summary = await reopened.GetStatisticsAsync(Day);
        Assert.Equal(242, summary.TotalCalories);
        Assert.Equal(96, summary.TotalProtein);
        Assert.Equal(30, summary.TotalFat);
        Assert.Equal(18, summary.TotalCarbohydrates);
    }

    [Fact]
    public async Task SelectingAnotherCatalogProductReplacesTheSnapshotAndRecalculatesTotals()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        var controller = new InterfaceController(app);
        ProductInfo original = Assert.Single(await controller.SearchProducts("банан"));
        DiaryEntry entry = await controller.AddToDiary(original, 100, MealType.Breakfast, Day);
        await app.SavePersonalProductAsync(new ProductInfo
        {
            Name = "Творог из личного каталога", Barcode = "04640009499755",
            CaloriesPer100g = 200, ProteinPer100g = 20, FatPer100g = 10, CarbohydratesPer100g = 4
        });
        ProductInfo selected = Assert.Single(await controller.GetCatalogProducts(),
            product => product.Barcode == "04640009499755");

        Assert.True(await controller.UpdateDiaryEntry(entry.Id, selected, 150, MealType.Lunch));

        var reopened = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        DiaryEntry edited = Assert.Single(await reopened.GetDiaryEntriesAsync(Day));
        Assert.Equal(entry.Id, edited.Id);
        Assert.Equal(entry.Date, edited.Date);
        Assert.Equal(MealType.Lunch, edited.MealType);
        Assert.Equal(150, edited.Grams);
        Assert.Equal(selected.Name, edited.Product.Name);
        Assert.Equal(selected.Barcode, edited.Product.Barcode);
        Assert.Equal(selected.CaloriesPer100g, edited.Product.CaloriesPer100g);
        Assert.Equal(selected.ProteinPer100g, edited.Product.ProteinPer100g);
        Assert.Equal(selected.FatPer100g, edited.Product.FatPer100g);
        Assert.Equal(selected.CarbohydratesPer100g, edited.Product.CarbohydratesPer100g);
        NutritionSummary summary = await reopened.GetStatisticsAsync(Day);
        Assert.Equal(300, summary.TotalCalories);
        Assert.Equal(30, summary.TotalProtein);
        Assert.Equal(15, summary.TotalFat);
        Assert.Equal(6, summary.TotalCarbohydrates);
        Assert.NotNull(await reopened.FindByBarcodeAsync(original.Barcode));
    }

    [Fact]
    public async Task EditingPortionWithoutReplacementKeepsProductThatIsMissingFromCatalog()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.OK, ProductJson));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        var controller = new InterfaceController(app);
        ProductInfo historical = Assert.IsType<ProductInfo>(await controller.FindByBarcode("04640009499755"));
        DiaryEntry entry = await controller.AddToDiary(historical, 100, MealType.Breakfast, Day);
        Assert.DoesNotContain(await controller.GetCatalogProducts(), product => product.Barcode == historical.Barcode);

        Assert.True(await controller.UpdateDiaryEntry(entry.Id, replacementProduct: null, grams: 150, mealType: MealType.Snack));
        DiaryEntry edited = Assert.Single(await controller.GetDiaryEntries(Day));
        Assert.Equal(entry.Id, edited.Id);
        Assert.Equal(historical.Name, edited.Product.Name);
        Assert.Equal(historical.Barcode, edited.Product.Barcode);
        Assert.Equal(MealType.Snack, edited.MealType);
        Assert.Equal(150, edited.Grams);
        Assert.Equal(181.5, (await controller.GetStatistics(Day)).TotalCalories);
    }

    [Fact]
    public async Task FullCatalogHasNoSearchLimitAndOnlyContainsCurrentUsersPersonalProducts()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        var controller = new InterfaceController(app);
        await app.RegisterAsync("catalog-owner", "owner-password");
        for (int i = 0; i < 52; i++)
            await app.SavePersonalProductAsync(new ProductInfo { Name = $"Каталог {i:D2}", CaloriesPer100g = i });
        await app.SavePersonalProductAsync(new ProductInfo { Name = "Каталог 51", CaloriesPer100g = 75 });

        var catalog = await controller.GetCatalogProducts();
        Assert.Contains(catalog, item => item.Name == "Банан свежий");
        Assert.Equal(53, catalog.Count(item => item.Name.StartsWith("Каталог ", StringComparison.Ordinal)));
        Assert.Equal(new double[] { 51, 75 }, catalog.Where(item => item.Name == "Каталог 51")
            .Select(item => item.CaloriesPer100g).OrderBy(value => value).ToArray());
        Assert.Equal(50, (await controller.SearchProducts("Каталог")).Count);

        await app.SignOutAsync();
        Assert.DoesNotContain(await controller.GetCatalogProducts(),
            item => item.Name.StartsWith("Каталог ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EditedWaterVolumePersistsWithoutChangingDateOrTime()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        var controller = new InterfaceController(app);
        WaterRecord entry = await controller.AddWater(Day, 250);
        await controller.AddWater(Day, 100);
        await controller.AddWater(Day.AddDays(1), 300);

        Assert.True(await controller.UpdateWater(entry.Id, 600));

        AppStore reopenedStore = await ReopenAsync(file.Path);
        var reopened = new IntegratedBusinessLogic(reopenedStore, client);
        IReadOnlyList<WaterRecord> entries = await reopened.GetWaterAsync(Day);
        Assert.Equal(2, entries.Count);
        Assert.Equal(entry with { Milliliters = 600 }, Assert.Single(entries, row => row.Id == entry.Id));
        Assert.Equal(300, Assert.Single(await reopened.GetWaterAsync(Day.AddDays(1))).Milliliters);

        var diary = new DiaryService(new SqliteDiaryRepository(reopenedStore.Database));
        var summary = await diary.GetDailySummaryAsync(reopened.ActiveUserId, DateOnly.FromDateTime(Day));
        Assert.Equal(700, summary.WaterMilliliters);
        Assert.Equal(0.7, summary.WaterLiters);
    }

    [Fact]
    public async Task EditingMissingOrAnotherAccountsEntriesDoesNotModifyThem()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        await app.RegisterAsync("owner", "owner-password");
        DiaryEntry meal = await app.AddToDiaryAsync(new ProductInfo { Name = "Обед" }, 150, MealType.Lunch, Day);
        WaterRecord water = await app.AddWaterAsync(Day, 200);

        await app.SignOutAsync();
        await app.RegisterAsync("other", "other-password");
        Assert.False(await app.UpdateDiaryEntryAsync(meal.Id, "Чужая запись", 100, MealType.Breakfast));
        var controller = new InterfaceController(app);
        ProductInfo replacement = Assert.Single(await controller.SearchProducts("банан"));
        Assert.False(await controller.UpdateDiaryEntry(meal.Id, replacement, 100, MealType.Breakfast));
        Assert.False(await app.UpdateWaterAsync(water.Id, 300));
        Assert.Empty(await app.GetDiaryEntriesAsync(Day));
        Assert.Empty(await app.GetWaterAsync(Day));

        await app.SignOutAsync();
        await app.SignInAsync("owner", "owner-password");
        Assert.Equal("Обед", Assert.Single(await app.GetDiaryEntriesAsync(Day)).Product.Name);
        Assert.Equal(water, Assert.Single(await app.GetWaterAsync(Day)));
        Assert.True(await app.RemoveDiaryEntryAsync(meal.Id));
        Assert.True(await app.RemoveWaterAsync(water.Id));
        Assert.False(await app.UpdateDiaryEntryAsync(meal.Id, "Удалённая запись", 100, MealType.Dinner));
        Assert.False(await controller.UpdateDiaryEntry(meal.Id, replacement, 100, MealType.Dinner));
        Assert.False(await app.UpdateWaterAsync(water.Id, 100));
        Assert.Empty(await app.GetDiaryEntriesAsync(Day));
        Assert.Empty(await app.GetWaterAsync(Day));
    }

    [Fact]
    public async Task InvalidEditsLeaveTheOriginalDiaryAndWaterEntriesIntact()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        DiaryEntry meal = await app.AddToDiaryAsync(new ProductInfo { Name = "Творог" }, 100, MealType.Breakfast, Day);
        WaterRecord water = await app.AddWaterAsync(Day, 200);

        await Assert.ThrowsAsync<ArgumentException>(() => app.UpdateDiaryEntryAsync(meal.Id, " ", 150, MealType.Dinner));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => app.UpdateDiaryEntryAsync(meal.Id, "Новое название", 0, MealType.Dinner));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => app.UpdateDiaryEntryAsync(meal.Id, "Новое название", double.NaN, MealType.Dinner));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => app.UpdateDiaryEntryAsync(meal.Id, "Новое название", 150, (MealType)999));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => app.UpdateWaterAsync(water.Id, 0));

        DiaryEntry unchanged = Assert.Single(await app.GetDiaryEntriesAsync(Day));
        Assert.Equal(meal.Product.Name, unchanged.Product.Name);
        Assert.Equal(meal.Grams, unchanged.Grams);
        Assert.Equal(meal.MealType, unchanged.MealType);
        Assert.Equal(water, Assert.Single(await app.GetWaterAsync(Day)));
    }

    [Fact]
    public async Task EnergyEstimateExposesMaintenanceAndManualAdjustment()
    {
        using var file = new TemporaryDatabase();
        var store = await ReopenAsync(file.Path);
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(store, client);
        EnergyGoalResult result = app.EstimateEnergyGoal(new EnergyGoalInput(
            Female: false, AgeYears: 25, HeightCm: 180, WeightKg: 75,
            ActivityLevel: ActivityLevel.Moderate, AdjustmentCalories: -200));
        Assert.Equal(1755 * 1.55, result.MaintenanceCalories, 6);
        Assert.Equal(result.MaintenanceCalories - 200, result.TargetCalories, 6);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            app.EstimateEnergyGoal(new EnergyGoalInput(false, 16, 180, 75, ActivityLevel.Moderate, 0)));
    }

    [Fact]
    public async Task ReorderingActivityOptionsDoesNotChangeTheSelectedCoefficient()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var controller = new InterfaceController(new IntegratedBusinessLogic(await ReopenAsync(file.Path), client));

        RunOnUiThread(() =>
        {
            using var dialog = new EnergyGoalDialog(controller);
            ComboBox activity = Assert.Single(FindControls<ComboBox>(dialog),
                combo => combo.AccessibleName == "Активность");
            object moderate = Assert.Single(activity.Items.Cast<object>(), item => item.ToString() == "Умеренная");
            activity.Items.Remove(moderate);
            activity.Items.Insert(0, moderate);
            activity.SelectedItem = moderate;

            Button apply = Assert.Single(FindControls<Button>(dialog), button => button.Text == "Применить цель");
            dialog.Show();
            apply.PerformClick();

            // The form defaults to a 25-year-old man at 175 cm and 70 kg, with no adjustment.
            Assert.Equal(1673.75 * 1.55, Assert.IsType<double>(dialog.TargetCalories), 6);
        });
    }

    [Fact]
    public async Task PersonalSettingsRejectInvalidGoalAndNormalizeEmptyDisplayName()
    {
        using var file = new TemporaryDatabase();
        var store = await ReopenAsync(file.Path);
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(store, client);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => app.SaveSettingsAsync(
            new AppSettings { DailyCalorieGoal = 0 }));
        await app.SaveSettingsAsync(new AppSettings { DisplayName = "  " });
        Assert.Equal("Пользователь", (await app.LoadSettingsAsync()).DisplayName);
        Assert.Null((await app.LoadSettingsAsync()).DailyCalorieGoal);
    }

    [Fact]
    public async Task AdminProvisioningRequiresAnElevatedWindowsSession()
    {
        using var file = new TemporaryDatabase();
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        var store = new AppStore(file.Path);
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => store.GrantAdministratorAsync("owner"));
            Assert.False(File.Exists(file.Path));
            return;
        }

        await store.InitializeAsync();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var controller = new InterfaceController(new IntegratedBusinessLogic(store, client));
        Assert.False((await controller.Register("owner", "owner-password")).IsAdministrator);
        await controller.SignOut();
        await store.GrantAdministratorAsync("owner");
        Assert.True((await controller.SignIn("owner", "owner-password")).IsAdministrator);
    }

    [Fact]
    public async Task OnlyAnAdministratorCanReadOrChangeTheSharedOneCSetting()
    {
        using var file = new TemporaryDatabase();
        using var handler = new ResponseHandler(HttpStatusCode.OK, ProductJson);
        using var client = new HttpClient(handler);
        AppStore store = await ReopenAsync(file.Path);
        var controller = new InterfaceController(new IntegratedBusinessLogic(store, client));
        const string template = "http://catalog.example.test/hs/get_product/{barcode}";

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => controller.GetOneCUrlTemplate());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => controller.SaveOneCUrlTemplate(template));
        AccountStatus owner = await controller.Register("admin", "local-test-password");
        Assert.False(owner.IsAdministrator);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => controller.GetOneCUrlTemplate());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => controller.SaveOneCUrlTemplate(template));

        await controller.SignOut();
        await SeedAdministratorAsync(store, owner.UserId);
        AccountStatus signedIn = await controller.SignIn("admin", "local-test-password");
        Assert.True(signedIn.IsAdministrator);
        Assert.Equal(AppSettings.DefaultOneCUrlTemplate, await controller.GetOneCUrlTemplate());
        await Assert.ThrowsAsync<ArgumentException>(() =>
            controller.SaveOneCUrlTemplate("http://localhost/no-marker"));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            controller.SaveOneCUrlTemplate("file:///catalog/{barcode}"));
        await controller.SaveOneCUrlTemplate(template);
        Assert.Equal(template, await controller.GetOneCUrlTemplate());

        var reopened = new InterfaceController(new IntegratedBusinessLogic(await ReopenAsync(file.Path), client));
        Assert.True(reopened.CurrentAccount.IsGuest);
        Assert.False(reopened.CurrentAccount.IsAdministrator);
        Assert.Equal("Творог", (await reopened.FindByBarcode("04640009499755"))?.Name);
        Assert.Equal(new Uri("http://catalog.example.test/hs/get_product/04640009499755"), handler.LastRequestUri);

        await reopened.Register("reader", "reader-password");
        await reopened.SaveSettings(new AppSettings { DisplayName = "Читатель", DailyCalorieGoal = 1700 });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => reopened.GetOneCUrlTemplate());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            reopened.SaveOneCUrlTemplate("http://other.example.test/{barcode}"));
        Assert.Equal("Творог", (await reopened.FindByBarcode("04640009499755"))?.Name);
        Assert.Equal(new Uri("http://catalog.example.test/hs/get_product/04640009499755"), handler.LastRequestUri);

        await controller.SignOut();
        Assert.False(controller.CurrentAccount.IsAdministrator);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => controller.SaveOneCUrlTemplate(template));
    }

    [Theory]
    [InlineData("http://guest.example.test/hs/{barcode}", "http://guest.example.test/hs/{barcode}")]
    [InlineData("http://invalid.example.test/no-marker", "http://account.example.test/hs/{barcode}")]
    public async Task UpgradingKeepsAnExistingValidOneCAddressAndDoesNotResetItLater(
        string guestUrl, string expectedDefault)
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        AppStore store = await ReopenAsync(file.Path);
        var app = new IntegratedBusinessLogic(store, client);
        AccountStatus user = await app.RegisterAsync("operator", "operator-password");
        await SeedAdministratorAsync(store, user.UserId);

        await using (var connection = await store.Database.OpenConnectionAsync())
        await using (var command = connection.CreateCommand())
        {
            // Model a database upgraded from the former per-account setting.
            command.CommandText = """
                DELETE FROM AppOneCSettings;
                INSERT INTO AppSettings (UserId, DisplayName, DailyCalorieGoal, OneCUrlTemplate)
                VALUES (@Guest, 'Гость', NULL, @GuestUrl),
                    (@User, 'Оператор', 1800, 'http://account.example.test/hs/{barcode}');
                """;
            command.Parameters.AddWithValue("@Guest", store.GuestUserId);
            command.Parameters.AddWithValue("@GuestUrl", guestUrl);
            command.Parameters.AddWithValue("@User", user.UserId);
            await command.ExecuteNonQueryAsync();
        }

        var migrated = new InterfaceController(new IntegratedBusinessLogic(await ReopenAsync(file.Path), client));
        Assert.True((await migrated.SignIn("operator", "operator-password")).IsAdministrator);
        Assert.Equal(expectedDefault, await migrated.GetOneCUrlTemplate());
        var personal = await migrated.LoadSettings();
        Assert.Equal("Оператор", personal.DisplayName);
        Assert.Equal(1800, personal.DailyCalorieGoal);
        const string newUrl = "http://new.example.test/hs/{barcode}";
        await migrated.SaveOneCUrlTemplate(newUrl);

        var reopened = new InterfaceController(new IntegratedBusinessLogic(await ReopenAsync(file.Path), client));
        await reopened.SignIn("operator", "operator-password");
        Assert.Equal(newUrl, await reopened.GetOneCUrlTemplate());
    }

    [Fact]
    public async Task SettingsShowsOneCAdministrationOnlyWhileAnAdministratorIsSignedIn()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        AppStore store = await ReopenAsync(file.Path);
        var controller = new InterfaceController(new IntegratedBusinessLogic(store, client));
        AccountStatus owner = await controller.Register("owner", "owner-password");
        await controller.SignOut();
        await SeedAdministratorAsync(store, owner.UserId);

        RunOnUiThread(() =>
        {
            using var page = new SettingsPage(controller) { Size = new Size(820, 650) };
            var admin = FindControls<Button>(page).Single(button => button.Text == "Администрирование 1С");
            WaitForUiTask(page.LoadSettings());
            Assert.False(admin.Visible);

            WaitForUiTask(controller.SignIn("owner", "owner-password"));
            WaitForUiTask(page.LoadSettings());
            Assert.True(admin.Visible && admin.Enabled);
            Assert.DoesNotContain(FindControls<TextBox>(page), field =>
                field.PlaceholderText.Contains("{barcode}", StringComparison.Ordinal));

            WaitForUiTask(controller.SignOut());
            WaitForUiTask(page.LoadSettings());
            Assert.False(admin.Visible);
        });
    }

    private static async Task SeedAdministratorAsync(AppStore store, int userId)
    {
        await using var connection = await store.Database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO AppAdministrators (UserId) VALUES (@UserId);";
        command.Parameters.AddWithValue("@UserId", userId);
        await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task IntegratedMainWindowCanBeConstructedOnUiThread()
    {
        using var file = new TemporaryDatabase();
        var store = await ReopenAsync(file.Path);
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(store, client);
        RunOnUiThread(() =>
        {
            using var window = new MainWindow(new InterfaceController(app));
            Assert.Equal("Calorator — дневник питания", window.Text);
            Assert.NotEmpty(window.Controls);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProductListFiltersOnTextChangesWithoutSubmitting(bool usePickerDialog)
    {
        using var file = new TemporaryDatabase();
        var store = await ReopenAsync(file.Path);
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(store, client);
        await app.SavePersonalProductAsync(new ProductInfo { Name = "Томатная паста" });
        var controller = new InterfaceController(app);

        RunOnUiThread(() =>
        {
            using Control view = usePickerDialog
                ? new ProductPickerDialog(controller)
                : new ProductSearchPage(controller, () => Task.CompletedTask);
            var input = FindControls<TextBox>(view).Single(
                field => field.PlaceholderText is "Например, яблоко" or "Название или штрихкод");
            var grid = FindControls<DataGridView>(view).Single();

            input.Text = "т";
            WaitForRows(grid, names => names.Contains("Творог 5%") && names.Contains("Томатная паста"));
            int broadResultCount = grid.Rows.Count;

            input.Text = "тв";
            WaitForRows(grid, names =>
                names.Length < broadResultCount &&
                names.Contains("Творог 5%") &&
                names.All(name => name.Contains("тв", StringComparison.CurrentCultureIgnoreCase)));
            input.Text = "нет такого продукта";
            WaitForRows(grid, names => names.Length == 0);
            input.Clear();
            WaitForRows(grid, names => names.Length > broadResultCount);

            input.Text = "т";
            input.Text = "ТВОР";
            WaitForRows(grid, names => names.SequenceEqual(new[] { "Творог 5%" }));
        });
    }

    [Fact]
    public async Task CompactWindowKeepsPageHeadingsAndProductPickerInsideTheirLayout()
    {
        using var file = new TemporaryDatabase();
        var store = await ReopenAsync(file.Path);
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var controller = new InterfaceController(new IntegratedBusinessLogic(store, client));

        RunOnUiThread(() =>
        {
            using var window = new MainWindow(controller);
            window.Size = window.MinimumSize;
            var pages = new (Action Open, UserControl Page)[]
            {
                (window.OpenDiary, FindControls<DiaryPage>(window).Single()),
                (window.OpenSearch, FindControls<ProductSearchPage>(window).Single()),
                (window.OpenWater, FindControls<WaterPage>(window).Single()),
                (window.OpenStatistics, FindControls<StatisticsPage>(window).Single()),
                (window.OpenSettings, FindControls<SettingsPage>(window).Single())
            };
            foreach (var (open, page) in pages)
            {
                open();
                var layout = Assert.IsType<TableLayoutPanel>(Assert.Single(page.Controls.Cast<Control>()));
                var heading = Assert.IsType<TableLayoutPanel>(layout.GetControlFromPosition(0, 0));
                var title = Assert.IsType<Label>(heading.GetControlFromPosition(0, 0));
                var subtitle = Assert.IsType<Label>(heading.GetControlFromPosition(0, 1));
                Assert.True(title.Height > 0 && title.Bottom <= subtitle.Top, page.GetType().Name);
                Assert.True(subtitle.Height > 0 && subtitle.Bottom <= heading.ClientSize.Height, page.GetType().Name);

                if (page is DiaryPage or WaterPage)
                {
                    var tools = Assert.IsType<FlowLayoutPanel>(layout.GetControlFromPosition(0, 1));
                    var buttons = tools.Controls.OfType<Button>().ToArray();
                    Assert.Equal(3, buttons.Length);
                    Assert.All(buttons, button =>
                        Assert.True(tools.ClientRectangle.Contains(button.Bounds), button.Text));
                }
            }

            var logo = FindControls<Label>(window).Single(label => label.Text == "Calorator");
            Assert.True(logo.Width >= logo.PreferredWidth);

            using var picker = new ProductPickerDialog(controller);
            var pickerGrid = FindControls<DataGridView>(picker).Single();
            Assert.True(pickerGrid.Width >= picker.ClientSize.Width * 0.85);
            Assert.True(pickerGrid.Height >= picker.ClientSize.Height * 0.4);
            var gramsLabel = FindControls<Label>(picker).Single(label => label.Text == "Масса порции, г");
            var grams = FindControls<NumericUpDown>(picker).Single();
            Assert.True(gramsLabel.Bottom <= grams.Top);
        });
    }

    [Fact]
    public async Task SettingsInputsKeepUsableWidthsWhenTheWindowIsResized()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        const string fullName = "Валентина Александровна Константинопольская";
        await app.SaveSettingsAsync(new AppSettings { DisplayName = fullName });

        RunOnUiThread(() =>
        {
            using var window = new MainWindow(new InterfaceController(app));
            window.OpenSettings();
            var settings = FindControls<SettingsPage>(window).Single();
            WaitForUiTask(settings.LoadSettings());
            var inputs = FindControls<TextBox>(settings).ToArray();
            var displayName = Assert.Single(inputs, input => input.AccessibleName == "Отображаемое имя");
            var login = Assert.Single(inputs, input => input.AccessibleName == "Логин");
            var password = Assert.Single(inputs, input => input.AccessibleName == "Пароль");

            void AssertInputWidths()
            {
                Assert.Equal(fullName, displayName.Text);
                Assert.Equal(displayName.Parent!.DisplayRectangle.Width, displayName.Width);
                Assert.True(displayName.Width >= TextRenderer.MeasureText(fullName, displayName.Font).Width);
                Assert.True(login.Width >= login.LogicalToDeviceUnits(200));
                Assert.Equal(login.Left, password.Left);
                Assert.Equal(login.Width, password.Width);
                Assert.True(login.Height > 0 && login.Bottom <= password.Top && password.Height > 0);
                Assert.True(login.Enabled && password.Enabled);
                Assert.Empty(login.Text);
                Assert.Empty(password.Text);
                Assert.True(password.UseSystemPasswordChar);
            }

            Size originalSize = window.Size;
            window.Size = window.MinimumSize;
            AssertInputWidths();
            int compactWidth = displayName.Width;
            window.Size = originalSize;
            AssertInputWidths();
            Assert.True(displayName.Width > compactWidth);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProductTablesSortNamesAndNumericNutritionAndRestoreSortAfterFiltering(bool usePickerDialog)
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        var controller = new InterfaceController(app);
        var products = new[]
        {
            new ProductInfo
            {
                Name = "Сортировка Яблоко", Barcode = "00301", CaloriesPer100g = 2,
                ProteinPer100g = 11, FatPer100g = 2, CarbohydratesPer100g = 12
            },
            new ProductInfo
            {
                Name = "Сортировка банан", Barcode = "00100", CaloriesPer100g = 10,
                ProteinPer100g = 2, FatPer100g = 19, CarbohydratesPer100g = 2
            },
            new ProductInfo
            {
                Name = "Сортировка арбуз", Barcode = "00202", CaloriesPer100g = 90,
                ProteinPer100g = 9, FatPer100g = 10, CarbohydratesPer100g = 11
            }
        };
        foreach (ProductInfo product in products)
            await app.SavePersonalProductAsync(product);

        RunOnUiThread(() =>
        {
            using Control view = usePickerDialog
                ? new ProductPickerDialog(controller)
                : new ProductSearchPage(controller, () => Task.CompletedTask);
            var input = FindControls<TextBox>(view).Single(
                field => field.PlaceholderText is "Например, яблоко" or "Название или штрихкод");
            var grid = FindControls<DataGridView>(view).Single();
            input.Text = "Сортировка";
            WaitForRows(grid, names => names.Length == 3);

            AssertColumnSort(grid, "name", "Сортировка арбуз", "Сортировка банан", "Сортировка Яблоко");
            if (!usePickerDialog)
                AssertColumnSort(grid, "barcode", "00100", "00202", "00301");
            AssertColumnSort(grid, "protein", 2d, 9d, 11d);
            AssertColumnSort(grid, "fat", 2d, 10d, 19d);
            AssertColumnSort(grid, "carbs", 2d, 11d, 12d);
            string calories = usePickerDialog ? "cal" : "calories";
            AssertColumnSort(grid, calories, 2d, 10d, 90d);

            input.Text = "Сортировка без совпадений";
            WaitForRows(grid, names => names.Length == 0);
            input.Text = "Сортировка";
            WaitForRows(grid, names => names.SequenceEqual(
                new[] { "Сортировка арбуз", "Сортировка банан", "Сортировка Яблоко" }));
            Assert.Equal(SortOrder.Descending, grid.SortOrder);
            Assert.All(grid.Rows.Cast<DataGridViewRow>(), row =>
            {
                var product = Assert.IsType<ProductInfo>(row.Tag);
                Assert.Equal(product.Name, row.Cells["name"].Value);
                Assert.Equal(product.CaloriesPer100g, row.Cells[calories].Value);
            });
        });
    }

    [Fact]
    public async Task DiarySortsPortionsAndDailyNutritionAndKeepsEntryIdsOnRefresh()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        var app = new IntegratedBusinessLogic(await ReopenAsync(file.Path), client);
        var controller = new InterfaceController(app);
        DiaryEntry lunch = await controller.AddToDiary(new ProductInfo { Name = "Яблоко", CaloriesPer100g = 100 },
            2, MealType.Lunch, Day);
        DiaryEntry breakfast = await controller.AddToDiary(new ProductInfo { Name = "абрикос", CaloriesPer100g = 100 },
            12, MealType.Breakfast, Day);
        DiaryEntry snack = await controller.AddToDiary(new ProductInfo { Name = "Банан", CaloriesPer100g = 100 },
            5.5, MealType.Snack, Day);

        RunOnUiThread(() =>
        {
            using var page = new DiaryPage(controller);
            var grid = FindControls<DataGridView>(page).Single();
            WaitForUiTask(page.LoadEntries(Day));
            AssertColumnSort(grid, "name", "абрикос", "Банан", "Яблоко");
            AssertColumnSort(grid, "grams", 2d, 5.5d, 12d);
            AssertColumnSort(grid, "calories", 2d, 5.5d, 12d);

            WaitForUiTask(page.LoadEntries(Day));
            Assert.Equal(SortOrder.Descending, grid.SortOrder);
            Assert.Equal(new[] { breakfast.Id, snack.Id, lunch.Id },
                grid.Rows.Cast<DataGridViewRow>().Select(row => Assert.IsType<DiaryEntry>(row.Tag).Id).ToArray());
            Assert.Equal(19.5, WaitForUiTask(controller.GetStatistics(Day)).TotalCalories);
        });
    }

    [Fact]
    public async Task WaterTableSortsByActualTimeAndNumericVolumeAndKeepsRecordIdsOnRefresh()
    {
        using var file = new TemporaryDatabase();
        using var client = new HttpClient(new ResponseHandler(HttpStatusCode.NotFound));
        AppStore store = await ReopenAsync(file.Path);
        var app = new IntegratedBusinessLogic(store, client);
        var diary = new DiaryService(new SqliteDiaryRepository(store.Database));
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        var morning = new TimeOnly(9, 15, 2);
        var beforeLunch = new TimeOnly(12, 0, 1);
        var afterLunch = new TimeOnly(12, 0, 32);
        var first = await diary.AddWaterAsync(app.ActiveUserId, today, 100, morning);
        var second = await diary.AddWaterAsync(app.ActiveUserId, today, 2, beforeLunch);
        var third = await diary.AddWaterAsync(app.ActiveUserId, today, 12, afterLunch);

        RunOnUiThread(() =>
        {
            using var page = new WaterPage(new InterfaceController(app));
            var grid = FindControls<DataGridView>(page).Single();
            WaitForUiTask(page.RefreshAsync());
            AssertColumnSort(grid, "time", morning, beforeLunch, afterLunch);
            AssertColumnSort(grid, "milliliters", 2, 12, 100);

            WaitForUiTask(page.RefreshAsync());
            Assert.Equal(SortOrder.Descending, grid.SortOrder);
            Assert.Equal(new[] { first.Id, third.Id, second.Id },
                grid.Rows.Cast<DataGridViewRow>().Select(row => Assert.IsType<WaterRecord>(row.Tag).Id).ToArray());
            Assert.Equal(114, grid.Rows.Cast<DataGridViewRow>().Sum(row => Assert.IsType<int>(row.Cells["milliliters"].Value)));
        });
    }

    private static void AssertColumnSort<T>(DataGridView grid, string columnName, params T[] ascending)
    {
        DataGridViewColumn column = grid.Columns[columnName]!;
        Assert.Equal(DataGridViewColumnSortMode.Automatic, column.SortMode);

        T[] Values() => grid.Rows.Cast<DataGridViewRow>()
            .Select(row => Assert.IsType<T>(row.Cells[column.Index].Value)).ToArray();

        grid.Sort(column, ListSortDirection.Ascending);
        Assert.Equal(ascending, Values());
        Assert.Equal(SortOrder.Ascending, column.HeaderCell.SortGlyphDirection);
        grid.Sort(column, ListSortDirection.Descending);
        Assert.Equal(ascending.Reverse().ToArray(), Values());
        Assert.Equal(SortOrder.Descending, column.HeaderCell.SortGlyphDirection);
    }

    private static void WaitForUiTask(Task task)
    {
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Application.DoEvents();
            return task.IsCompleted;
        }, TimeSpan.FromSeconds(3)), "The UI refresh did not finish.");
        task.GetAwaiter().GetResult();
    }

    private static T WaitForUiTask<T>(Task<T> task)
    {
        WaitForUiTask((Task)task);
        return task.GetAwaiter().GetResult();
    }

    private static IEnumerable<T> FindControls<T>(Control parent) where T : Control =>
        parent.Controls.Cast<Control>().SelectMany(child =>
            child is T match ? FindControls<T>(child).Prepend(match) : FindControls<T>(child));

    private static void WaitForRows(DataGridView grid, Func<string[], bool> matches)
    {
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Application.DoEvents();
            return matches(grid.Rows.Cast<DataGridViewRow>()
                .Select(row => Assert.IsType<ProductInfo>(row.Tag).Name).ToArray());
        }, TimeSpan.FromSeconds(3)), "The product grid did not update after changing the query.");
    }

    private static void RunOnUiThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            void RunTest(object? sender, EventArgs args)
            {
                Application.Idle -= RunTest;
                try { action(); }
                catch (Exception error) { failure = error; }
                finally { Application.ExitThread(); }
            }

            Application.Idle += RunTest;
            Application.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "The UI test did not finish.");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static async Task<AppStore> ReopenAsync(string path)
    {
        var store = new AppStore(path);
        await store.InitializeAsync();
        return store;
    }

    private sealed class ResponseHandler(HttpStatusCode status, string? body = null) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body ?? string.Empty)
            });
        }
    }

    private sealed class TemporaryDatabase : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
            $"calorator_integration_{Guid.NewGuid():N}.db");

        public void Dispose()
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (string suffix in new[] { "", "-wal", "-shm" })
            {
                string path = Path + suffix;
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
