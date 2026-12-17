namespace Calorator.Interface.Models;

public sealed class AppSettings
{
    public const string DefaultOneCUrlTemplate = "http://localhost/Base/hs/catalog/get_product/{barcode}";

    public string DisplayName { get; set; } = "Пользователь";
    public double? DailyCalorieGoal { get; set; }
    public AppSettings Clone() => new()
    {
        DisplayName = DisplayName,
        DailyCalorieGoal = DailyCalorieGoal
    };
}
