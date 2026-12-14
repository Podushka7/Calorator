using System.Security.Principal;
using Calorator.Database.Implementation;
using Calorator.Database.Models;
using Calorator.Interface.Models;
using Microsoft.Data.Sqlite;

namespace Calorator.Integration;

/// <summary>Initializes the shared SQLite database and the tables required by the diary contract.</summary>
public sealed class AppStore
{
    internal const string GuestLogin = "__calorator_guest__";
    internal const string AdministratorRequired = "Управлять настройками 1С может только администратор Calorator.";

    private readonly string _databasePath;

    public SqliteDatabase Database { get; }
    public SqliteDataAccess DataAccess { get; }
    public int GuestUserId { get; private set; }

    public AppStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _databasePath = Path.GetFullPath(databasePath);
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            ForeignKeys = true
        }.ToString();
        Database = new SqliteDatabase(connectionString);
        DataAccess = new SqliteDataAccess(Database);
    }

    public static string DefaultDatabasePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Calorator", "calorator.db");

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        await Database.InitializeDatabaseAsync(cancellationToken);
        await using (SqliteConnection connection = await Database.OpenConnectionAsync(cancellationToken))
        await using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS AppDiaryEntries (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId INTEGER NOT NULL REFERENCES Users(Id) ON DELETE CASCADE,
                    Date TEXT NOT NULL,
                    MealType INTEGER NOT NULL,
                    ProductName TEXT NOT NULL,
                    Barcode TEXT NULL,
                    CaloriesPer100g REAL NOT NULL,
                    ProteinPer100g REAL NOT NULL,
                    FatPer100g REAL NOT NULL,
                    CarbohydratesPer100g REAL NOT NULL,
                    Grams REAL NOT NULL,
                    Calories REAL NOT NULL,
                    Protein REAL NOT NULL,
                    Fat REAL NOT NULL,
                    Carbohydrates REAL NOT NULL
                );
                CREATE INDEX IF NOT EXISTS IX_AppDiaryEntries_UserDate ON AppDiaryEntries(UserId, Date);
                CREATE TABLE IF NOT EXISTS AppWaterEntries (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId INTEGER NOT NULL REFERENCES Users(Id) ON DELETE CASCADE,
                    Date TEXT NOT NULL,
                    Time TEXT NOT NULL,
                    Milliliters INTEGER NOT NULL
                );
                CREATE INDEX IF NOT EXISTS IX_AppWaterEntries_UserDate ON AppWaterEntries(UserId, Date);
                CREATE TABLE IF NOT EXISTS AppSettings (
                    UserId INTEGER PRIMARY KEY REFERENCES Users(Id) ON DELETE CASCADE,
                    DisplayName TEXT NOT NULL,
                    DailyCalorieGoal REAL NULL,
                    OneCUrlTemplate TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS AppAdministrators (
                    UserId INTEGER PRIMARY KEY REFERENCES Users(Id) ON DELETE CASCADE
                );
                CREATE TABLE IF NOT EXISTS AppOneCSettings (
                    Id INTEGER PRIMARY KEY CHECK(Id = 1),
                    UrlTemplate TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS AppProducts (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId INTEGER NOT NULL REFERENCES Users(Id) ON DELETE CASCADE,
                    Name TEXT NOT NULL,
                    Barcode TEXT NULL,
                    CaloriesPer100g REAL NOT NULL,
                    ProteinPer100g REAL NOT NULL,
                    FatPer100g REAL NOT NULL,
                    CarbohydratesPer100g REAL NOT NULL,
                    UNIQUE(UserId, Barcode)
                );
                CREATE INDEX IF NOT EXISTS IX_AppProducts_UserName ON AppProducts(UserId, Name);
                """;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        User? guest = await DataAccess.GetUserByLoginAsync(GuestLogin, cancellationToken);
        if (guest is null)
        {
            guest = new User { Login = GuestLogin, PasswordHash = "!guest", Name = "Гость" };
            await DataAccess.CreateUserAsync(guest, cancellationToken);
        }
        await InitializeOneCSettingsAsync(guest.Id, cancellationToken);
        GuestUserId = guest.Id;
    }

    public async Task GrantAdministratorAsync(string login, CancellationToken ct = default)
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Для назначения администратора запустите программу от имени администратора Windows.");

        ArgumentException.ThrowIfNullOrWhiteSpace(login);
        string normalized = login.Trim();
        if (normalized.Equals(GuestLogin, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Гостевому профилю нельзя назначить роль администратора.", nameof(login));

        if (GuestUserId == 0) await InitializeAsync(ct);
        await using SqliteConnection connection = await Database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AppAdministrators (UserId)
            SELECT Id FROM Users WHERE Login = @Login AND Id <> @GuestUserId
            ON CONFLICT(UserId) DO UPDATE SET UserId = excluded.UserId;
            """;
        command.Parameters.AddWithValue("@Login", normalized);
        command.Parameters.AddWithValue("@GuestUserId", GuestUserId);
        if (await command.ExecuteNonQueryAsync(ct) == 0)
            throw new InvalidOperationException("Учётная запись с таким логином не найдена.");
    }

    internal async Task<bool> IsAdministratorAsync(int userId, CancellationToken ct)
    {
        if (userId == GuestUserId) return false;
        await using SqliteConnection connection = await Database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM AppAdministrators WHERE UserId = @UserId);";
        command.Parameters.AddWithValue("@UserId", userId);
        return (long?)await command.ExecuteScalarAsync(ct) == 1;
    }

    internal async Task<string> GetOneCUrlTemplateAsync(CancellationToken ct) =>
        await ReadOneCUrlTemplateAsync(null, ct)
        ?? throw new InvalidOperationException("Общие настройки 1С не инициализированы.");

    internal async Task<string> GetOneCUrlTemplateForAdministratorAsync(int userId, CancellationToken ct) =>
        await ReadOneCUrlTemplateAsync(userId, ct)
        ?? throw new UnauthorizedAccessException(AdministratorRequired);

    private async Task<string?> ReadOneCUrlTemplateAsync(int? administratorId, CancellationToken ct)
    {
        await using SqliteConnection connection = await Database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT UrlTemplate FROM AppOneCSettings WHERE Id = 1 AND
                (@AdministratorId IS NULL OR EXISTS(
                    SELECT 1 FROM AppAdministrators WHERE UserId = @AdministratorId
                ));
            """;
        command.Parameters.AddWithValue("@AdministratorId", (object?)administratorId ?? DBNull.Value);
        return (string?)await command.ExecuteScalarAsync(ct);
    }

    internal async Task SaveOneCUrlTemplateForAdministratorAsync(int userId, string template, CancellationToken ct)
    {
        string normalized = template?.Trim() ?? string.Empty;
        if (!IsValidOneCUrlTemplate(normalized))
            throw new ArgumentException("Укажите полный HTTP-адрес 1С с маркером {barcode}.", nameof(template));

        await using SqliteConnection connection = await Database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            UPDATE AppOneCSettings SET UrlTemplate = @Template
            WHERE Id = 1 AND EXISTS(SELECT 1 FROM AppAdministrators WHERE UserId = @UserId);
            """;
        command.Parameters.AddWithValue("@Template", normalized);
        command.Parameters.AddWithValue("@UserId", userId);
        if (await command.ExecuteNonQueryAsync(ct) == 0)
            throw new UnauthorizedAccessException(AdministratorRequired);
    }

    private async Task InitializeOneCSettingsAsync(int guestUserId, CancellationToken ct)
    {
        await using SqliteConnection connection = await Database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM AppOneCSettings WHERE Id = 1;";
        if (await command.ExecuteScalarAsync(ct) is not null) return;

        string template = AppSettings.DefaultOneCUrlTemplate;
        command.CommandText = """
            SELECT OneCUrlTemplate FROM AppSettings
            ORDER BY CASE WHEN UserId = @GuestUserId THEN 0 ELSE 1 END, UserId;
            """;
        command.Parameters.AddWithValue("@GuestUserId", guestUserId);
        await using (SqliteDataReader reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                string candidate = reader.GetString(0).Trim();
                if (candidate == AppSettings.DefaultOneCUrlTemplate || !IsValidOneCUrlTemplate(candidate)) continue;
                template = candidate;
                break;
            }
        }

        command.Parameters.Clear();
        command.CommandText = """
            INSERT INTO AppOneCSettings (Id, UrlTemplate) VALUES (1, @Template)
            ON CONFLICT(Id) DO NOTHING;
            """;
        command.Parameters.AddWithValue("@Template", template);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static bool IsValidOneCUrlTemplate(string? template) =>
        !string.IsNullOrWhiteSpace(template) && template.Contains("{barcode}", StringComparison.Ordinal) &&
        Uri.TryCreate(template.Replace("{barcode}", "04640009499755", StringComparison.Ordinal),
            UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
