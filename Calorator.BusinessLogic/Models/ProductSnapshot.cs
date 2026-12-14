namespace Calorator.BusinessLogic.Models;

/// <summary>Values captured when an entry is added, independently of later catalog edits.</summary>
public sealed record ProductSnapshot(
    string Name,
    string? Barcode,
    double CaloriesPer100g,
    double ProteinPer100g,
    double FatPer100g,
    double CarbohydratesPer100g);
