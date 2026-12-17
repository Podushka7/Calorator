using Calorator.BusinessLogic.Models;

namespace Calorator.Interface.Models;

/// <summary>Optional inputs for an adult maintenance estimate, separate from registration.</summary>
public sealed record EnergyGoalInput(bool Female, int AgeYears, double HeightCm,
    double WeightKg, ActivityLevel ActivityLevel, double AdjustmentCalories);

public sealed record EnergyGoalResult(double MaintenanceCalories, double TargetCalories);
