namespace Calorator.BusinessLogic.Models;

/// <summary>Calories in kcal; protein, fat and carbohydrates in grams.</summary>
public readonly record struct NutritionValues(
    double Calories,
    double Protein,
    double Fat,
    double Carbohydrates)
{
    public static NutritionValues Zero => new(0, 0, 0, 0);

    public static NutritionValues operator +(NutritionValues left, NutritionValues right) =>
        new(left.Calories + right.Calories,
            left.Protein + right.Protein,
            left.Fat + right.Fat,
            left.Carbohydrates + right.Carbohydrates);
}
