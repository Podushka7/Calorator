using System.Windows.Automation;
using Xunit;

namespace Calorator.EndToEnd.Tests;

public sealed class ManualProductFlowTests
{
    [Fact]
    [Trait("Category", "E2E")]
    public void ManualProductKeepsAllFourNutritionValuesAfterRestart()
    {
        const string productName = "КБЖУ ручного продукта";
        using var desktop = new CaloratorDesktop();
        AutomationElement main = desktop.Start();
        desktop.Click(main, "Поиск продуктов");
        desktop.Click(main, "Создать продукт");
        AutomationElement dialog = desktop.WaitForWindow("Создать продукт");
        FillField(desktop, dialog, "Название", productName);
        FillField(desktop, dialog, "Ккал / 100 г", "321");
        FillField(desktop, dialog, "Белки, г / 100 г", "13.5");
        FillField(desktop, dialog, "Жиры, г / 100 г", "24.6");
        FillField(desktop, dialog, "Углеводы, г / 100 г", "42.7");
        desktop.Click(dialog, "Готово");
        desktop.WaitForText(main, "Продукт создан и сохранён в личном каталоге.");
        AssertNutrition(desktop, main, productName);

        desktop.Close();
        main = desktop.Start();
        desktop.Click(main, "Поиск продуктов");
        AssertNutrition(desktop, main, productName);
        desktop.Close();
    }

    private static void FillField(CaloratorDesktop desktop, AutomationElement dialog, string name, string value)
    {
        AutomationElement field = desktop.WaitFor(dialog,
            element => element.Current.ControlType == ControlType.Edit && element.Current.Name == name,
            $"поле «{name}»");
        Assert.Equal("", desktop.ReadValue(field));
        desktop.SetText(field, value);
    }

    private static void AssertNutrition(CaloratorDesktop desktop, AutomationElement main, string productName)
    {
        desktop.Select(desktop.WaitForText(main, productName));
        desktop.WaitForText(main,
            $"{productName}: 321 ккал · Б {13.5m:F1} г · Ж {24.6m:F1} г · У {42.7m:F1} г на 100 г");
    }
}
