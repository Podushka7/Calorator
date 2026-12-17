namespace Calorator.BusinessLogic.Models;

/// <summary>New entry awaiting a repository-assigned identifier.</summary>
public sealed record NewDiaryEntry(
    int UserId,
    DateOnly Date,
    MealType MealType,
    ProductSnapshot Product,
    double Grams,
    NutritionValues Nutrition);

/// <summary>Stored diary entry with a snapshot of its product and calculated portion.</summary>
public sealed record DiaryEntry(
    int Id,
    int UserId,
    DateOnly Date,
    MealType MealType,
    ProductSnapshot Product,
    double Grams,
    NutritionValues Nutrition);
