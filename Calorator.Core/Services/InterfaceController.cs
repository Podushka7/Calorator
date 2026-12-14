using Calorator.Interface.Contracts;
using Calorator.Interface.Models;

namespace Calorator.Interface.Services;

/// <summary>Methods mirror the class diagram; UI never queries SQLite directly.</summary>
public sealed class InterfaceController
{
    private readonly IBusinessLogic _businessLogic;
    private readonly IUserFeatures? _userFeatures;

    public InterfaceController(IBusinessLogic businessLogic)
    {
        _businessLogic = businessLogic ?? throw new ArgumentNullException(nameof(businessLogic));
        _userFeatures = businessLogic as IUserFeatures;
    }

    public Task<IReadOnlyList<ProductInfo>> SearchProducts(string query, CancellationToken ct = default) =>
        _businessLogic.SearchProductsAsync((query ?? throw new ArgumentNullException(nameof(query))).Trim(), ct);

    public Task<IReadOnlyList<ProductInfo>> GetCatalogProducts(CancellationToken ct = default) =>
        _businessLogic.GetCatalogProductsAsync(ct);

    public Task<ProductInfo?> FindByBarcode(string code, CancellationToken ct = default) =>
        _businessLogic.FindByBarcodeAsync((code ?? throw new ArgumentNullException(nameof(code))).Trim(), ct);

    public Task<ProductInfo?> RecognizeByPhoto(string filePath, CancellationToken ct = default) =>
        _businessLogic.RecognizeByPhotoAsync(filePath, ct);

    public Task<IReadOnlyList<DiaryEntry>> GetDiaryEntries(DateTime date, CancellationToken ct = default) =>
        _businessLogic.GetDiaryEntriesAsync(date.Date, ct);

    public Task<DiaryEntry> AddToDiary(ProductInfo product, double grams, MealType mealType, DateTime date, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (grams <= 0 || double.IsNaN(grams) || double.IsInfinity(grams))
            throw new ArgumentOutOfRangeException(nameof(grams), "Масса порции должна быть положительной.");
        return _businessLogic.AddToDiaryAsync(product, grams, mealType, date.Date, ct);
    }

    public Task<bool> UpdateDiaryEntry(
        int entryId, string productName, double grams, MealType mealType, CancellationToken ct = default) =>
        _businessLogic.UpdateDiaryEntryAsync(entryId, productName, grams, mealType, ct);

    public Task<bool> UpdateDiaryEntry(
        int entryId, ProductInfo? replacementProduct, double grams, MealType mealType, CancellationToken ct = default) =>
        _businessLogic.UpdateDiaryEntryProductAsync(entryId, replacementProduct, grams, mealType, ct);

    public Task<bool> RemoveEntry(int entryId, CancellationToken ct = default) =>
        _businessLogic.RemoveDiaryEntryAsync(entryId, ct);

    public Task<NutritionSummary> GetStatistics(DateTime date, CancellationToken ct = default) =>
        _businessLogic.GetStatisticsAsync(date.Date, ct);

    public Task<AppSettings> LoadSettings(CancellationToken ct = default) =>
        _businessLogic.LoadSettingsAsync(ct);

    public Task SaveSettings(AppSettings settings, CancellationToken ct = default) =>
        _businessLogic.SaveSettingsAsync(settings ?? throw new ArgumentNullException(nameof(settings)), ct);

    private IUserFeatures UserFeatures => _userFeatures ??
        throw new NotSupportedException("Эта возможность недоступна в демонстрационном режиме.");

    public AccountStatus CurrentAccount => UserFeatures.CurrentAccount;
    public Task<AccountStatus> Register(string login, string password, CancellationToken ct = default) =>
        UserFeatures.RegisterAsync(login, password, ct);
    public Task<AccountStatus> SignIn(string login, string password, CancellationToken ct = default) =>
        UserFeatures.SignInAsync(login, password, ct);
    public Task SignOut(CancellationToken ct = default) => UserFeatures.SignOutAsync(ct);
    public Task<string> GetOneCUrlTemplate(CancellationToken ct = default) =>
        UserFeatures.GetOneCUrlTemplateAsync(ct);
    public Task SaveOneCUrlTemplate(string template, CancellationToken ct = default) =>
        UserFeatures.SaveOneCUrlTemplateAsync(template, ct);
    public Task<ProductInfo> SavePersonalProduct(ProductInfo product, CancellationToken ct = default) =>
        UserFeatures.SavePersonalProductAsync(product, ct);
    public Task<IReadOnlyList<WaterRecord>> GetWater(DateTime date, CancellationToken ct = default) =>
        UserFeatures.GetWaterAsync(date.Date, ct);
    public Task<WaterRecord> AddWater(DateTime date, int milliliters, CancellationToken ct = default) =>
        UserFeatures.AddWaterAsync(date.Date, milliliters, ct);
    public Task<bool> UpdateWater(int entryId, int milliliters, CancellationToken ct = default) =>
        UserFeatures.UpdateWaterAsync(entryId, milliliters, ct);
    public Task<bool> RemoveWater(int entryId, CancellationToken ct = default) =>
        UserFeatures.RemoveWaterAsync(entryId, ct);
    public EnergyGoalResult EstimateEnergyGoal(EnergyGoalInput input) =>
        UserFeatures.EstimateEnergyGoal(input ?? throw new ArgumentNullException(nameof(input)));
}
