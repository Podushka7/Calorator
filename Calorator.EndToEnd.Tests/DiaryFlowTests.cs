using System.Windows.Automation;
using Xunit;

namespace Calorator.EndToEnd.Tests;

public sealed class DiaryFlowTests
{
    [Fact]
    [Trait("Category", "E2E")]
    public void GuestCanAddProductAndReadDiaryAfterRestart()
    {
        using var desktop = new CaloratorDesktop();
        AutomationElement main = desktop.Start();
        desktop.WaitForText(main, "Записей пока нет — добавьте первый продукт.");

        desktop.Click(main, "+ Добавить продукт");
        AutomationElement picker = desktop.WaitForWindow("Добавить продукт в дневник");
        AutomationElement product = desktop.WaitForText(picker, "Арахис жареный");
        desktop.Select(product);
        desktop.Click(picker, "Добавить");
        WaitForSavedDiary(desktop, main);

        desktop.Close();
        main = desktop.Start();
        WaitForSavedDiary(desktop, main);
        desktop.Close();
    }

    private static void WaitForSavedDiary(CaloratorDesktop desktop, AutomationElement main)
    {
        desktop.WaitForText(main, "Арахис жареный");
        string expectedTotal = $"Итого за день: {567m:F1} ккал";
        desktop.WaitFor(main,
            element => element.Current.ControlType == ControlType.Text && !element.Current.IsOffscreen &&
                element.Current.Name.StartsWith(expectedTotal, StringComparison.Ordinal),
            "дневной итог 567 ккал за порцию 100 г");
    }
}
