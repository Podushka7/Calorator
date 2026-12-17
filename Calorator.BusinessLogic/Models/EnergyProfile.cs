namespace Calorator.BusinessLogic.Models;

/// <summary>Parameters supplied separately from registration for an adult energy estimate.</summary>
public sealed record EnergyProfile(
    FormulaSex Sex,
    int AgeYears,
    double HeightCm,
    double WeightKg,
    ActivityLevel Activity);

public enum FormulaSex
{
    Male = 0,
    Female = 1
}

/// <summary>Matches the activity levels already defined by the database module.</summary>
public enum ActivityLevel
{
    Sedentary = 1,
    Light = 2,
    Moderate = 3,
    High = 4,
    VeryHigh = 5
}

public sealed record EnergyEstimate(
    double RestingCalories,
    double ActivityMultiplier,
    double MaintenanceCalories,
    double ManualAdjustmentCalories,
    double TargetCalories);
