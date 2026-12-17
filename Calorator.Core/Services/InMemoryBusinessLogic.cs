using Calorator.Interface.Contracts;
using Calorator.Interface.Models;

namespace Calorator.Interface.Services;

/// <summary>
/// Implements the application contract using an in-memory product catalog and diary.
/// State is not persisted between application sessions.
/// </summary>
public sealed class InMemoryBusinessLogic : IBusinessLogic
{
    private readonly List<ProductInfo> _products =
    [
        new() { Name = "Яблоко", Barcode = "2000000000001", CaloriesPer100g = 52, ProteinPer100g = 0.3, FatPer100g = 0.2, CarbohydratesPer100g = 13.8 },
        new() { Name = "Банан", Barcode = "2000000000002", CaloriesPer100g = 89, ProteinPer100g = 1.1, FatPer100g = 0.3, CarbohydratesPer100g = 22.8 },
        new() { Name = "Овсяные хлопья", Barcode = "2000000000003", CaloriesPer100g = 370, ProteinPer100g = 13, FatPer100g = 7, CarbohydratesPer100g = 62 },
        new() { Name = "Гречка", Barcode = "2000000000004", CaloriesPer100g = 343, ProteinPer100g = 13.3, FatPer100g = 3.4, CarbohydratesPer100g = 71.5 },
        new() { Name = "Рис", Barcode = "2000000000005", CaloriesPer100g = 360, ProteinPer100g = 7, FatPer100g = 1, CarbohydratesPer100g = 79 },
        new() { Name = "Натуральный йогурт", Barcode = "2000000000006", CaloriesPer100g = 62, ProteinPer100g = 3.5, FatPer100g = 3.3, CarbohydratesPer100g = 4.7 },
        new() { Name = "Творог", Barcode = "2000000000007", CaloriesPer100g = 121, ProteinPer100g = 17, FatPer100g = 5, CarbohydratesPer100g = 2 },
        new() { Name = "Помидор", Barcode = "2000000000008", CaloriesPer100g = 18, ProteinPer100g = 0.9, FatPer100g = 0.2, CarbohydratesPer100g = 3.9 },
        new() { Name = "Огурец", Barcode = "2000000000009", CaloriesPer100g = 15, ProteinPer100g = 0.7, FatPer100g = 0.1, CarbohydratesPer100g = 3.6 },
        new() { Name = "Хлеб цельнозерновой", Barcode = "2000000000010", CaloriesPer100g = 247, ProteinPer100g = 13, FatPer100g = 4.2, CarbohydratesPer100g = 41 }
    ];

    private readonly List<DiaryEntry> _entries = [];
    private AppSettings _settings = new();
    private int _nextId = 1;

    public InMemoryBusinessLogic()
    {
        _entries.Add(new DiaryEntry { Id = _nextId++, Date = DateTime.Today, MealType = MealType.Breakfast, Product = _products[2], Grams = 75 });
        _entries.Add(new DiaryEntry { Id = _nextId++, Date = DateTime.Today, MealType = MealType.Snack, Product = _products[0], Grams = 140 });
    }

    public Task<IReadOnlyList<ProductInfo>> SearchProductsAsync(string query, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(query);
        IReadOnlyList<ProductInfo> result = _products.Where(p =>
            string.IsNullOrWhiteSpace(query) ||
            p.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            p.Barcode.Contains(query, StringComparison.Ordinal)).ToList();
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<ProductInfo>> GetCatalogProductsAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<ProductInfo> products = _products
            .OrderBy(product => product.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(product => product.Barcode, StringComparer.Ordinal).ToArray();
        return Task.FromResult(products);
    }

    public Task<ProductInfo?> FindByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(barcode);
        return Task.FromResult(_products.FirstOrDefault(p => p.Barcode == barcode));
    }

    public Task<ProductInfo?> RecognizeByPhotoAsync(string filePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        throw new NotSupportedException("Распознавание фотографии недоступно: сервис не подключён.");
    }

    public Task<IReadOnlyList<DiaryEntry>> GetDiaryEntriesAsync(DateTime date, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<DiaryEntry> result = _entries.Where(e => e.Date.Date == date.Date).OrderBy(e => e.MealType).ThenBy(e => e.Id).ToList();
        return Task.FromResult(result);
    }

    public Task<DiaryEntry> AddToDiaryAsync(ProductInfo product, double grams, MealType mealType, DateTime date, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(product);
        ValidateGrams(grams);
        var entry = new DiaryEntry { Id = _nextId++, Date = date.Date, MealType = mealType, Product = product, Grams = grams };
        _entries.Add(entry);
        return Task.FromResult(entry);
    }

    public Task<bool> UpdateDiaryEntryAsync(
        int entryId, string productName, double grams, MealType mealType, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(productName))
            throw new ArgumentException("Укажите название продукта.", nameof(productName));
        return UpdateDiaryEntryCore(entryId, grams, mealType, productName.Trim(), null, ct);
    }

    public Task<bool> UpdateDiaryEntryProductAsync(
        int entryId, ProductInfo? replacementProduct, double grams, MealType mealType, CancellationToken ct = default) =>
        UpdateDiaryEntryCore(entryId, grams, mealType, null, replacementProduct, ct);

    private Task<bool> UpdateDiaryEntryCore(
        int entryId, double grams, MealType mealType, string? productName, ProductInfo? replacementProduct, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (entryId <= 0) throw new ArgumentOutOfRangeException(nameof(entryId));
        ValidateGrams(grams);
        if (!Enum.IsDefined(mealType))
            throw new ArgumentOutOfRangeException(nameof(mealType), "Выберите приём пищи.");

        int index = _entries.FindIndex(entry => entry.Id == entryId);
        if (index < 0) return Task.FromResult(false);

        DiaryEntry entry = _entries[index];
        ProductInfo product = replacementProduct ?? entry.Product;
        if (replacementProduct is not null)
            ValidateReplacementProduct(replacementProduct);
        var snapshot = new ProductInfo
        {
            Name = productName ?? (replacementProduct is null ? product.Name : product.Name.Trim()),
            Barcode = product.Barcode,
            CaloriesPer100g = product.CaloriesPer100g,
            ProteinPer100g = product.ProteinPer100g,
            FatPer100g = product.FatPer100g,
            CarbohydratesPer100g = product.CarbohydratesPer100g
        };
        var updatedEntry = new DiaryEntry
        {
            Id = entry.Id, Date = entry.Date, MealType = mealType, Product = snapshot, Grams = grams
        };
        if (!double.IsFinite(updatedEntry.Calories) || !double.IsFinite(updatedEntry.Protein) ||
            !double.IsFinite(updatedEntry.Fat) || !double.IsFinite(updatedEntry.Carbohydrates))
            throw new ArgumentOutOfRangeException(nameof(grams), "Результат расчёта порции слишком велик.");
        _entries[index] = updatedEntry;
        return Task.FromResult(true);
    }

    public Task<bool> RemoveDiaryEntryAsync(int entryId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var removed = _entries.RemoveAll(e => e.Id == entryId) > 0;
        return Task.FromResult(removed);
    }

    public Task<NutritionSummary> GetStatisticsAsync(DateTime date, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var values = _entries.Where(e => e.Date.Date == date.Date).ToList();
        return Task.FromResult(new NutritionSummary
        {
            TotalCalories = values.Sum(e => e.Calories),
            TotalProtein = values.Sum(e => e.Protein),
            TotalFat = values.Sum(e => e.Fat),
            TotalCarbohydrates = values.Sum(e => e.Carbohydrates),
            EntriesCount = values.Count
        });
    }

    public Task<AppSettings> LoadSettingsAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_settings.Clone());
    }

    public Task SaveSettingsAsync(AppSettings settings, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings.Clone();
        return Task.CompletedTask;
    }

    private static void ValidateGrams(double grams)
    {
        if (!double.IsFinite(grams) || grams <= 0)
            throw new ArgumentOutOfRangeException(nameof(grams), "Масса порции должна быть положительной.");
    }

    private static void ValidateReplacementProduct(ProductInfo product)
    {
        if (string.IsNullOrWhiteSpace(product.Name))
            throw new ArgumentException("Укажите название продукта.", nameof(product));

        double[] nutrients = [product.CaloriesPer100g, product.ProteinPer100g, product.FatPer100g, product.CarbohydratesPer100g];
        if (nutrients.Any(value => !double.IsFinite(value) || value < 0))
            throw new ArgumentException("КБЖУ должны быть конечными и неотрицательными.", nameof(product));
    }
}
