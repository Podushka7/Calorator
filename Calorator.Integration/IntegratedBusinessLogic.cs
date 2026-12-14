using System.Drawing;
using Calorator.BusinessLogic.Models;
using Calorator.BusinessLogic.Services;
using Calorator.Database.Models;
using Calorator.Interface.Contracts;
using Calorator.Interface.Models;
using Microsoft.Data.Sqlite;
using NutritionApp.BarcodeRecognition;
using UiEntry = Calorator.Interface.Models.DiaryEntry;
using UiMealType = Calorator.Interface.Models.MealType;
using UiProduct = Calorator.Interface.Models.ProductInfo;
using UiSummary = Calorator.Interface.Models.NutritionSummary;
using LogicMealType = Calorator.BusinessLogic.Models.MealType;

namespace Calorator.Integration;

/// <summary>Bridges the WinForms contract to SQLite, diary calculations and the 1C barcode service.</summary>
public sealed class IntegratedBusinessLogic : IBusinessLogic, IUserFeatures
{
    private readonly AppStore _store;
    private readonly DiaryService _diary;
    private readonly AccountService _accounts;
    private readonly PersonalProductStore _personalProducts;
    private readonly HttpClient _httpClient;

    public IntegratedBusinessLogic(AppStore store, HttpClient httpClient)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        if (store.GuestUserId <= 0)
            throw new InvalidOperationException("Сначала инициализируйте базу данных.");
        _diary = new DiaryService(new SqliteDiaryRepository(store.Database));
        _accounts = new AccountService(store);
        _personalProducts = new PersonalProductStore(store.Database);
    }

    public int ActiveUserId => _accounts.ActiveUserId;
    public AccountStatus CurrentAccount => _accounts.CurrentAccount;
    public Task<AccountStatus> RegisterAsync(string login, string password, CancellationToken ct = default) =>
        _accounts.RegisterAsync(login, password, ct);
    public Task<AccountStatus> SignInAsync(string login, string password, CancellationToken ct = default) =>
        _accounts.SignInAsync(login, password, ct);
    public Task SignOutAsync(CancellationToken ct = default) => _accounts.SignOutAsync(ct);

    public Task<string> GetOneCUrlTemplateAsync(CancellationToken ct = default) =>
        _store.GetOneCUrlTemplateForAdministratorAsync(RequireAdministrator(), ct);

    public Task SaveOneCUrlTemplateAsync(string template, CancellationToken ct = default) =>
        _store.SaveOneCUrlTemplateForAdministratorAsync(RequireAdministrator(), template, ct);

    private int RequireAdministrator()
    {
        AccountStatus account = CurrentAccount;
        if (account.IsGuest || !account.IsAdministrator)
            throw new UnauthorizedAccessException(AppStore.AdministratorRequired);
        return account.UserId;
    }

    public async Task<UiProduct> SavePersonalProductAsync(UiProduct product, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(product);
        string? barcode = string.IsNullOrWhiteSpace(product.Barcode) ? null : product.Barcode.Trim();
        if (barcode is not null && GtinBarcodeValidator.IsValid(barcode))
            barcode = GtinBarcodeValidator.ToGtin14(barcode);
        ProductSnapshot snapshot = NutritionCalculator.CompleteProduct(new ProductData(
            product.Name, barcode, product.CaloriesPer100g, product.ProteinPer100g,
            product.FatPer100g, product.CarbohydratesPer100g));
        return await _personalProducts.SaveAsync(ActiveUserId, snapshot, ct);
    }

    public async Task<IReadOnlyList<WaterRecord>> GetWaterAsync(DateTime date, CancellationToken ct = default) =>
        (await _diary.GetWaterAsync(ActiveUserId, DateOnly.FromDateTime(date), ct))
        .Select(MapWater).ToArray();

    public async Task<WaterRecord> AddWaterAsync(DateTime date, int milliliters, CancellationToken ct = default) =>
        MapWater(await _diary.AddWaterAsync(ActiveUserId, DateOnly.FromDateTime(date), milliliters,
            cancellationToken: ct));

    public Task<bool> UpdateWaterAsync(int entryId, int milliliters, CancellationToken ct = default) =>
        _diary.UpdateWaterAsync(ActiveUserId, entryId, milliliters, ct);

    public Task<bool> RemoveWaterAsync(int entryId, CancellationToken ct = default) =>
        _diary.DeleteWaterAsync(ActiveUserId, entryId, ct);

    public EnergyGoalResult EstimateEnergyGoal(EnergyGoalInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        EnergyEstimate estimate = EnergyCalculator.Estimate(new EnergyProfile(
            input.Female ? FormulaSex.Female : FormulaSex.Male, input.AgeYears,
            input.HeightCm, input.WeightKg, input.ActivityLevel),
            input.AdjustmentCalories);
        return new EnergyGoalResult(estimate.MaintenanceCalories, estimate.TargetCalories);
    }

    public async Task<IReadOnlyList<UiProduct>> SearchProductsAsync(string query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        IEnumerable<UiProduct> products = await ReadCatalogProductsAsync(ActiveUserId, ct);
        string term = query.Trim();
        return products
            .Where(product => term.Length == 0 ||
                product.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
                product.Barcode.Contains(term, StringComparison.Ordinal))
            .DistinctBy(product => product.Barcode.Length > 0 ? "barcode:" + product.Barcode : "name:" + product.Name)
            .Take(50).ToArray();
    }

    public async Task<IReadOnlyList<UiProduct>> GetCatalogProductsAsync(CancellationToken ct = default)
    {
        IEnumerable<UiProduct> products = await ReadCatalogProductsAsync(ActiveUserId, ct);
        return products.OrderBy(product => product.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(product => product.Barcode, StringComparer.Ordinal).ToArray();
    }

    private async Task<IEnumerable<UiProduct>> ReadCatalogProductsAsync(int userId, CancellationToken ct)
    {
        IReadOnlyList<Product> shared = await _store.DataAccess.GetAllProductsAsync(ct);
        IReadOnlyList<UiProduct> personal = await _personalProducts.GetAllAsync(userId, ct);
        return personal.Concat(shared.Select(MapProduct));
    }

    public async Task<UiProduct?> FindByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);
        string code = barcode.Trim();
        UiProduct? personal = await _personalProducts.GetByBarcodeAsync(ActiveUserId, code, ct);
        string? normalized = GtinBarcodeValidator.IsValid(code) ? GtinBarcodeValidator.ToGtin14(code) : null;
        if (personal is null && normalized is not null && normalized != code)
            personal = await _personalProducts.GetByBarcodeAsync(ActiveUserId, normalized, ct);
        if (personal is not null) return personal;
        Product? local = await _store.DataAccess.GetProductByBarcodeAsync(code, ct);
        if (local is null && normalized is not null && normalized != code)
            local = await _store.DataAccess.GetProductByBarcodeAsync(normalized, ct);
        if (local is not null) return MapProduct(local);

        ProductRecognitionService recognition = await CreateRecognitionServiceAsync(ct);
        NutritionApp.BarcodeRecognition.ProductInfo? found = await recognition.RecognizeProductAsync(code, ct);
        return found is null ? null : MapProduct(found);
    }

    public async Task<UiProduct?> RecognizeByPhotoAsync(string filePath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ProductRecognitionService recognition = await CreateRecognitionServiceAsync(ct);
        BarcodeScanResult result = await Task.Run(async () =>
        {
            using var bitmap = new Bitmap(filePath);
            return await recognition.RecognizeFromImageAsync(bitmap, ct);
        }, ct);
        if (result.Status == BarcodeScanStatus.NoCode)
            throw new InvalidOperationException("На изображении не удалось прочитать штрихкод.");
        return result.Product is null ? null : MapProduct(result.Product);
    }

    public async Task<IReadOnlyList<UiEntry>> GetDiaryEntriesAsync(DateTime date, CancellationToken ct = default)
    {
        IReadOnlyList<Calorator.BusinessLogic.Models.DiaryEntry> entries =
            await _diary.GetEntriesAsync(ActiveUserId, DateOnly.FromDateTime(date), ct);
        return entries.Select(MapEntry).ToArray();
    }

    public async Task<UiEntry> AddToDiaryAsync(
        UiProduct product, double grams, UiMealType mealType, DateTime date, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(product);
        ProductData data = ToProductData(product);
        Calorator.BusinessLogic.Models.DiaryEntry saved = await _diary.AddEntryAsync(
            ActiveUserId, DateOnly.FromDateTime(date), (LogicMealType)mealType, data, grams, ct);
        return MapEntry(saved);
    }

    public Task<bool> RemoveDiaryEntryAsync(int entryId, CancellationToken ct = default) =>
        _diary.DeleteEntryAsync(ActiveUserId, entryId, ct);

    public Task<bool> UpdateDiaryEntryAsync(
        int entryId, string productName, double grams, UiMealType mealType, CancellationToken ct = default) =>
        _diary.UpdateEntryAsync(ActiveUserId, entryId, productName, grams, (LogicMealType)mealType, ct);

    public Task<bool> UpdateDiaryEntryProductAsync(
        int entryId, UiProduct? replacementProduct, double grams, UiMealType mealType, CancellationToken ct = default) =>
        _diary.UpdateEntryProductAsync(ActiveUserId, entryId,
            replacementProduct is null ? null : ToProductData(replacementProduct), grams, (LogicMealType)mealType, ct);

    public async Task<UiSummary> GetStatisticsAsync(DateTime date, CancellationToken ct = default)
    {
        AppSettings settings = await LoadSettingsAsync(ct);
        DailySummary summary = await _diary.GetDailySummaryAsync(
            ActiveUserId, DateOnly.FromDateTime(date), settings.DailyCalorieGoal, ct);
        return new UiSummary
        {
            TotalCalories = summary.Nutrition.Calories,
            TotalProtein = summary.Nutrition.Protein,
            TotalFat = summary.Nutrition.Fat,
            TotalCarbohydrates = summary.Nutrition.Carbohydrates,
            EntriesCount = summary.EntriesCount
        };
    }

    public async Task<AppSettings> LoadSettingsAsync(CancellationToken ct = default)
    {
        await using SqliteConnection connection = await _store.Database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT DisplayName, DailyCalorieGoal FROM AppSettings WHERE UserId = @UserId;";
        command.Parameters.AddWithValue("@UserId", ActiveUserId);
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return new AppSettings();
        return new AppSettings
        {
            DisplayName = reader.GetString(0),
            DailyCalorieGoal = reader.IsDBNull(1) ? null : reader.GetDouble(1)
        };
    }

    public async Task SaveSettingsAsync(AppSettings settings, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.DailyCalorieGoal is double goal && (!double.IsFinite(goal) || goal <= 0))
            throw new ArgumentOutOfRangeException(nameof(settings), "Цель должна быть положительной.");
        await using SqliteConnection connection = await _store.Database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AppSettings (UserId, DisplayName, DailyCalorieGoal, OneCUrlTemplate)
            VALUES (@UserId, @DisplayName, @DailyCalorieGoal, @LegacyDefaultUrl)
            ON CONFLICT(UserId) DO UPDATE SET
                DisplayName = excluded.DisplayName,
                DailyCalorieGoal = excluded.DailyCalorieGoal;
            """;
        command.Parameters.AddWithValue("@UserId", ActiveUserId);
        command.Parameters.AddWithValue("@DisplayName", string.IsNullOrWhiteSpace(settings.DisplayName)
            ? "Пользователь" : settings.DisplayName.Trim());
        command.Parameters.AddWithValue("@DailyCalorieGoal", (object?)settings.DailyCalorieGoal ?? DBNull.Value);
        command.Parameters.AddWithValue("@LegacyDefaultUrl", AppSettings.DefaultOneCUrlTemplate);
        await command.ExecuteNonQueryAsync(ct);
    }

    private async Task<ProductRecognitionService> CreateRecognitionServiceAsync(CancellationToken ct)
    {
        string template = await _store.GetOneCUrlTemplateAsync(ct);
        return new ProductRecognitionService(
            new OneCProductClient(_httpClient, new OneCProductClientOptions
            {
                ProductByBarcodeUriTemplate = template
            }),
            new NormalizedProductJsonParser(),
            new ZxingBarcodeImageDecoder());
    }

    private static ProductData ToProductData(UiProduct product) =>
        new(product.Name, product.Barcode, product.CaloriesPer100g,
            product.ProteinPer100g, product.FatPer100g, product.CarbohydratesPer100g);

    private static UiProduct MapProduct(Product product) => new()
    {
        Name = product.Name, Barcode = product.Barcode ?? string.Empty,
        CaloriesPer100g = product.CaloriesPer100g, ProteinPer100g = product.ProteinPer100g,
        FatPer100g = product.FatPer100g, CarbohydratesPer100g = product.CarbohydratesPer100g
    };

    private static UiProduct MapProduct(NutritionApp.BarcodeRecognition.ProductInfo product)
    {
        if (product.CaloriesPer100g is null || product.ProteinPer100g is null ||
            product.FatPer100g is null || product.CarbohydratesPer100g is null)
            throw new IncompleteProductException(product);
        var snapshot = NutritionCalculator.CompleteProduct(new ProductData(
            product.Name, product.Barcode, product.CaloriesPer100g, product.ProteinPer100g,
            product.FatPer100g, product.CarbohydratesPer100g));
        return new UiProduct
        {
            Name = snapshot.Name, Barcode = snapshot.Barcode ?? string.Empty,
            CaloriesPer100g = snapshot.CaloriesPer100g, ProteinPer100g = snapshot.ProteinPer100g,
            FatPer100g = snapshot.FatPer100g, CarbohydratesPer100g = snapshot.CarbohydratesPer100g
        };
    }

    private static UiEntry MapEntry(Calorator.BusinessLogic.Models.DiaryEntry entry) => new()
    {
        Id = entry.Id,
        Date = entry.Date.ToDateTime(TimeOnly.MinValue),
        MealType = (UiMealType)entry.MealType,
        Grams = entry.Grams,
        Nutrition = entry.Nutrition,
        Product = new UiProduct
        {
            Name = entry.Product.Name, Barcode = entry.Product.Barcode ?? string.Empty,
            CaloriesPer100g = entry.Product.CaloriesPer100g,
            ProteinPer100g = entry.Product.ProteinPer100g,
            FatPer100g = entry.Product.FatPer100g,
            CarbohydratesPer100g = entry.Product.CarbohydratesPer100g
        }
    };

    private static WaterRecord MapWater(Calorator.BusinessLogic.Models.WaterEntry entry) =>
        new(entry.Id, entry.Date.ToDateTime(TimeOnly.MinValue), entry.Time, entry.Milliliters);
}
