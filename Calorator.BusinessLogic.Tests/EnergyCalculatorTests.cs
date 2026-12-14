using Calorator.BusinessLogic.Models;
using Calorator.BusinessLogic.Services;

namespace Calorator.BusinessLogic.Tests;

public sealed class EnergyCalculatorTests
{
    private static EnergyProfile Male => new(FormulaSex.Male, 30, 175, 70, ActivityLevel.Sedentary);

    [Theory]
    [InlineData(FormulaSex.Male, 1648.75, 1978.5)]
    [InlineData(FormulaSex.Female, 1482.75, 1779.3)]
    public void Estimate_UsesMifflinStJeorEquation(
        FormulaSex sex, double expectedResting, double expectedMaintenance)
    {
        EnergyEstimate result = EnergyCalculator.Estimate(Male with { Sex = sex });

        Assert.Equal(expectedResting, result.RestingCalories, 8);
        Assert.Equal(1.2, result.ActivityMultiplier, 8);
        Assert.Equal(expectedMaintenance, result.MaintenanceCalories, 8);
        Assert.Equal(0, result.ManualAdjustmentCalories);
        Assert.Equal(expectedMaintenance, result.TargetCalories, 8);
    }

    [Theory]
    [InlineData(ActivityLevel.Sedentary, 1.2)]
    [InlineData(ActivityLevel.Light, 1.375)]
    [InlineData(ActivityLevel.Moderate, 1.55)]
    [InlineData(ActivityLevel.High, 1.725)]
    [InlineData(ActivityLevel.VeryHigh, 1.9)]
    public void Estimate_AppliesSelectedActivityFactor(ActivityLevel activity, double multiplier)
    {
        EnergyEstimate result = EnergyCalculator.Estimate(Male with { Activity = activity });

        Assert.Equal(multiplier, result.ActivityMultiplier, 8);
        Assert.Equal(1648.75 * multiplier, result.MaintenanceCalories, 8);
    }

    [Theory]
    [InlineData(-250, 1728.5)]
    [InlineData(300, 2278.5)]
    public void Estimate_AppliesOnlyUserSpecifiedAdjustment(double adjustment, double expectedTarget)
    {
        EnergyEstimate result = EnergyCalculator.Estimate(Male, adjustment);

        Assert.Equal(1978.5, result.MaintenanceCalories, 8);
        Assert.Equal(adjustment, result.ManualAdjustmentCalories);
        Assert.Equal(expectedTarget, result.TargetCalories, 8);
    }

    [Fact]
    public void Estimate_RejectsNullProfile()
    {
        Assert.Throws<ArgumentNullException>(() => EnergyCalculator.Estimate(null!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void Estimate_RejectsUsersBelowAdultAge(int age)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EnergyCalculator.Estimate(Male with { AgeYears = age }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Estimate_RejectsInvalidHeightAndWeight(double invalidValue)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EnergyCalculator.Estimate(Male with { HeightCm = invalidValue }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EnergyCalculator.Estimate(Male with { WeightKg = invalidValue }));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Estimate_RejectsNonfiniteManualAdjustment(double adjustment)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EnergyCalculator.Estimate(Male, adjustment));
    }

    [Fact]
    public void Estimate_RejectsUnknownSexAndActivity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EnergyCalculator.Estimate(Male with { Sex = (FormulaSex)99 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EnergyCalculator.Estimate(Male with { Activity = (ActivityLevel)99 }));
    }

    [Fact]
    public void Estimate_RejectsNonpositiveTargetAndRestingEnergy()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EnergyCalculator.Estimate(Male, -1978.5));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EnergyCalculator.Estimate(Male with { AgeYears = 1000 }));
    }

    [Fact]
    public void Estimate_RejectsOverflow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EnergyCalculator.Estimate(Male with { WeightKg = double.MaxValue }));
    }
}
