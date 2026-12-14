using Calorator.BusinessLogic.Models;
using Calorator.BusinessLogic.Services;

namespace Calorator.Interface.Models;

/// <summary>A displayable diary record, independent of the persistence layer.</summary>
public sealed class DiaryEntry
{
    private readonly NutritionValues? _savedNutrition;

    public int Id { get; init; }
    public DateTime Date { get; init; }
    public MealType MealType { get; init; }
    public ProductInfo Product { get; init; } = new();
    public double Grams { get; init; }

    public NutritionValues Nutrition
    {
        get => _savedNutrition ?? NutritionCalculator.ScalePortion(new NutritionValues(
            Product.CaloriesPer100g, Product.ProteinPer100g,
            Product.FatPer100g, Product.CarbohydratesPer100g), Grams);
        init => _savedNutrition = value;
    }

    public double Calories => Nutrition.Calories;
    public double Protein => Nutrition.Protein;
    public double Fat => Nutrition.Fat;
    public double Carbohydrates => Nutrition.Carbohydrates;
}
