using Calorator.BusinessLogic.Models;

namespace Calorator.BusinessLogic.Services;

/// <summary>
/// Estimates adult resting expenditure with the Mifflin-St Jeor equation, then
/// applies an activity multiplier and a user-provided kcal adjustment.
/// Source: https://pubmed.ncbi.nlm.nih.gov/2305711/
/// </summary>
public static class EnergyCalculator
{
    public static EnergyEstimate Estimate(EnergyProfile profile, double manualAdjustmentCalories = 0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.AgeYears < 18)
            throw new ArgumentOutOfRangeException(nameof(profile), "Оценка предназначена для взрослых пользователей.");
        if (!double.IsFinite(profile.HeightCm) || profile.HeightCm <= 0 ||
            !double.IsFinite(profile.WeightKg) || profile.WeightKg <= 0)
            throw new ArgumentOutOfRangeException(nameof(profile), "Рост и масса тела должны быть положительными.");
        if (!double.IsFinite(manualAdjustmentCalories))
            throw new ArgumentOutOfRangeException(nameof(manualAdjustmentCalories));

        double sexTerm = profile.Sex switch
        {
            FormulaSex.Male => 5,
            FormulaSex.Female => -161,
            _ => throw new ArgumentOutOfRangeException(nameof(profile), "Неизвестный коэффициент пола для формулы.")
        };

        double activityMultiplier = profile.Activity switch
        {
            ActivityLevel.Sedentary => 1.2,
            ActivityLevel.Light => 1.375,
            ActivityLevel.Moderate => 1.55,
            ActivityLevel.High => 1.725,
            ActivityLevel.VeryHigh => 1.9,
            _ => throw new ArgumentOutOfRangeException(nameof(profile), "Неизвестный уровень активности.")
        };

        double resting = 10 * profile.WeightKg + 6.25 * profile.HeightCm - 5 * profile.AgeYears + sexTerm;
        double maintenance = resting * activityMultiplier;
        double target = maintenance + manualAdjustmentCalories;

        if (!double.IsFinite(resting) || !double.IsFinite(maintenance) ||
            !double.IsFinite(target) || resting <= 0 || target <= 0)
            throw new ArgumentOutOfRangeException(nameof(profile), "Не удалось получить положительную суточную норму.");

        return new EnergyEstimate(resting, activityMultiplier, maintenance, manualAdjustmentCalories, target);
    }
}
