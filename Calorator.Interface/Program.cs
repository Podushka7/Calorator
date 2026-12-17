using Calorator.Interface.Contracts;
using Calorator.Interface.Services;
using Calorator.Interface.UI;
using Calorator.Integration;

namespace Calorator.Interface;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length != 0 && args[0] != "--database")
            return RunCommand(args);

        try
        {
            var store = new AppStore(GetDatabasePath(args));
            store.InitializeAsync().GetAwaiter().GetResult();
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            IBusinessLogic businessLogic = new IntegratedBusinessLogic(store, httpClient);
            var controller = new InterfaceController(businessLogic);
            Application.Run(new MainWindow(controller));
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось запустить Calorator: {ex.Message}",
                "Ошибка запуска", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static string GetDatabasePath(string[] args)
    {
        if (args.Length == 0)
            return AppStore.DefaultDatabasePath;

        if (args.Length != 2 || string.IsNullOrWhiteSpace(args[1]) || !Path.IsPathFullyQualified(args[1]))
            throw new ArgumentException("Укажите абсолютный путь к файлу SQLite после параметра --database.");

        string path = Path.GetFullPath(args[1]);
        if (string.IsNullOrWhiteSpace(Path.GetFileName(path)) || Directory.Exists(path))
            throw new ArgumentException("Параметр --database должен указывать на файл SQLite.");

        return path;
    }

    private static int RunCommand(string[] args)
    {
        const string title = "Calorator — назначение администратора";
        if (args.Length != 2 || args[0] != "--grant-admin" || string.IsNullOrWhiteSpace(args[1]))
        {
            MessageBox.Show("Неверные параметры запуска. Используйте команду:\n\n"
                + "Calorator.Interface.exe --grant-admin \"existing-login\"",
                title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 2;
        }

        try
        {
            var store = new AppStore(AppStore.DefaultDatabasePath);
            store.GrantAdministratorAsync(args[1]).GetAwaiter().GetResult();
            MessageBox.Show("Роль администратора назначена. Запустите Calorator и войдите в эту учётную запись.",
                title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось назначить администратора.\n\n{ex.Message}",
                title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
