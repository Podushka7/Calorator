namespace Calorator.BusinessLogic.Models;

/// <summary>Changes to save if the entry still belongs to the user and has the expected product.</summary>
public sealed class DiaryEntryUpdate
{
    public required int UserId { get; init; }
    public required int EntryId { get; init; }
    public required ProductSnapshot ExpectedProduct { get; init; }
    public required ProductSnapshot UpdatedProduct { get; init; }
    public required double Grams { get; init; }
    public required MealType MealType { get; init; }
    public required NutritionValues Nutrition { get; init; }
}
