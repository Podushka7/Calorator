using Calorator.BusinessLogic.Models;

namespace Calorator.BusinessLogic.Services;

/// <summary>Validates product data and calculates nutrients for a weighed portion.</summary>
public static class NutritionCalculator
{
    public static ProductSnapshot CompleteProduct(ProductData product)
    {
        ArgumentNullException.ThrowIfNull(product);

        string name = product.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            throw new ArgumentException("Укажите название продукта.", nameof(product));

        return new ProductSnapshot(
            name,
            string.IsNullOrWhiteSpace(product.Barcode) ? null : product.Barcode.Trim(),
            RequiredNutrient(product.CaloriesPer100g, "калорийность"),
            RequiredNutrient(product.ProteinPer100g, "белки"),
            RequiredNutrient(product.FatPer100g, "жиры"),
            RequiredNutrient(product.CarbohydratesPer100g, "углеводы"));
    }

    public static NutritionValues CalculatePortion(ProductSnapshot product, double grams)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (!double.IsFinite(grams) || grams <= 0)
            throw new ArgumentOutOfRangeException(nameof(grams), "Масса порции должна быть больше нуля.");

        // Validate snapshots received directly from a caller as well as those made by CompleteProduct.
        if (string.IsNullOrWhiteSpace(product.Name))
            throw new ArgumentException("Укажите название продукта.", nameof(product));
        ValidateNutrient(product.CaloriesPer100g, "калорийность");
        ValidateNutrient(product.ProteinPer100g, "белки");
        ValidateNutrient(product.FatPer100g, "жиры");
        ValidateNutrient(product.CarbohydratesPer100g, "углеводы");

        NutritionValues result = ScalePortion(new NutritionValues(
            product.CaloriesPer100g, product.ProteinPer100g,
            product.FatPer100g, product.CarbohydratesPer100g), grams);

        if (!double.IsFinite(result.Calories) || !double.IsFinite(result.Protein) ||
            !double.IsFinite(result.Fat) || !double.IsFinite(result.Carbohydrates))
            throw new ArgumentOutOfRangeException(nameof(grams), "Результат расчёта порции слишком велик.");

        return result;
    }

    /// <summary>Scales values per 100 g to the requested mass. Validation is handled by the caller.</summary>
    public static NutritionValues ScalePortion(NutritionValues per100Grams, double grams)
    {
        double ratio = grams / 100.0;
        return new NutritionValues(
            per100Grams.Calories * ratio,
            per100Grams.Protein * ratio,
            per100Grams.Fat * ratio,
            per100Grams.Carbohydrates * ratio);
    }

    private static double RequiredNutrient(double? value, string name)
    {
        if (value is null)
            throw new InvalidOperationException($"У продукта не указаны {name}. Дополните данные перед добавлением в дневник.");
        ValidateNutrient(value.Value, name);
        return value.Value;
    }

    private static void ValidateNutrient(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), $"Значение «{name}» должно быть конечным и неотрицательным.");
    }
}
