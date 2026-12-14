using System.Windows.Automation;
using Xunit;

namespace Calorator.EndToEnd.Tests;

public sealed class AccountFlowTests
{
    [Fact]
    [Trait("Category", "E2E")]
    public void RegistrationTransfersGuestWaterAndSignInRestoresItAfterRestart()
    {
        using var desktop = new CaloratorDesktop();
        AutomationElement main = desktop.Start();
        desktop.Click(main, "Вода");
        desktop.Click(main, "+ Добавить");
        desktop.WaitForText(main, $"Итого за день: {0.250m:F3} л");

        desktop.Click(main, "Настройки");
        SetCredentials(desktop, main);
        desktop.Click(main, "Регистрация");
        desktop.WaitForText(main, "Вы вошли как e2e-user.");
        desktop.Click(main, "Вода");
        desktop.WaitForText(main, $"Итого за день: {0.250m:F3} л");

        desktop.Close();
        main = desktop.Start();
        desktop.Click(main, "Вода");
        desktop.WaitForText(main, $"Итого за день: {0m:F3} л");
        desktop.Click(main, "Настройки");
        desktop.WaitForText(main, "Сейчас вы работаете как гость.");
        SetCredentials(desktop, main);
        desktop.Click(main, "Войти");
        desktop.WaitForText(main, "Вы вошли как e2e-user.");
        desktop.Click(main, "Вода");
        desktop.WaitForText(main, $"Итого за день: {0.250m:F3} л");
        desktop.Close();
    }

    private static void SetCredentials(CaloratorDesktop desktop, AutomationElement main)
    {
        AutomationElement login = desktop.WaitFor(main,
            element => element.Current.ControlType == ControlType.Edit && element.Current.Name == "Логин" &&
                element.Current.IsEnabled,
            "поле «Логин»");
        AutomationElement password = desktop.WaitFor(main,
            element => element.Current.IsPassword && element.Current.IsEnabled,
            "доступное поле пароля");

        desktop.SetText(login, "e2e-user");
        desktop.SetText(password, "test-password-2026");
    }
}
