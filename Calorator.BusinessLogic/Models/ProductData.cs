namespace Calorator.BusinessLogic.Models;

/// <summary>
/// Product data from manual entry or 1C. Null means that a nutrient is unknown;
/// zero is a known value and must not be substituted for null.
/// </summary>
public sealed record ProductData(
    string Name,
    string? Barcode,
    double? CaloriesPer100g,
    double? ProteinPer100g,
    double? FatPer100g,
    double? CarbohydratesPer100g);
