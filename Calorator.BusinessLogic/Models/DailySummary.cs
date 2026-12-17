namespace Calorator.BusinessLogic.Models;

public sealed record DailySummary(
    DateOnly Date,
    int EntriesCount,
    NutritionValues Nutrition,
    long WaterMilliliters,
    double? CalorieGoal)
{
    public double WaterLiters => WaterMilliliters / 1000.0;

    public double? CaloriesRemaining => CalorieGoal - Nutrition.Calories;

    /// <summary>Can exceed 100% if the goal has been exceeded.</summary>
    public double? GoalCompletionPercent => CalorieGoal is double goal
        ? Nutrition.Calories / goal * 100.0
        : null;
}
