using System.Windows.Automation;
using Xunit;

namespace Calorator.EndToEnd.Tests;

public sealed class WaterFlowTests
{
    [Fact]
    [Trait("Category", "E2E")]
    public void WaterVolumeCanBeAddedEditedAndReadAfterRestart()
    {
        using var desktop = new CaloratorDesktop();
        AutomationElement main = desktop.Start();
        desktop.Click(main, "Вода");
        desktop.Click(main, "+ Добавить");
        AutomationElement addedVolume = WaitForVolume(desktop, main, "250");
        desktop.WaitForText(main, $"Итого за день: {0.250m:F3} л");

        desktop.Select(addedVolume);
        desktop.Click(main, "Изменить объём");
        AutomationElement dialog = desktop.WaitForWindow("Изменить объём воды");
        AutomationElement amount = desktop.WaitFor(dialog,
            element => element.Current.ControlType == ControlType.Edit && element.Current.Name == "Объём, мл",
            "поле объёма воды");
        Assert.Equal("250", desktop.ReadValue(amount));
        desktop.SetText(amount, "500");
        desktop.Click(dialog, "Сохранить");
        WaitForVolume(desktop, main, "500");
        desktop.WaitForText(main, $"Итого за день: {0.500m:F3} л");

        desktop.Close();
        main = desktop.Start();
        desktop.Click(main, "Вода");
        WaitForVolume(desktop, main, "500");
        desktop.WaitForText(main, $"Итого за день: {0.500m:F3} л");
        desktop.Close();
    }

    private static AutomationElement WaitForVolume(CaloratorDesktop desktop, AutomationElement main, string value) =>
        desktop.WaitFor(main,
            element => IsVolumeCell(element) && desktop.ReadValue(element) == value,
            $"запись воды объёмом {value} мл");

    private static bool IsVolumeCell(AutomationElement element)
    {
        if (element.TryGetCurrentPattern(GridItemPattern.Pattern, out object pattern))
            return ((GridItemPattern)pattern).Current.Column == 1;

        return element.Current.ControlType == ControlType.DataItem &&
               element.Current.Name.StartsWith("Объём, мл", StringComparison.Ordinal);
    }
}
