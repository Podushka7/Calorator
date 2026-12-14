using System.Globalization;
using System.Security.Cryptography;
using Calorator.Interface.Models;
using Microsoft.Data.Sqlite;

namespace Calorator.Integration;

/// <summary>Guest session and login/password accounts; registration transfers the guest's progress.</summary>
public sealed class AccountService
{
    private const int HashIterations = 210_000;
    private readonly AppStore _store;
    private AccountStatus _activeAccount;

    public AccountService(AppStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        if (store.GuestUserId <= 0) throw new InvalidOperationException("Сначала инициализируйте базу данных.");
        _activeAccount = new AccountStatus(store.GuestUserId, null, IsGuest: true);
    }

    public int ActiveUserId => _activeAccount.UserId;
    public AccountStatus CurrentAccount => _activeAccount;

    public async Task<AccountStatus> RegisterAsync(string login, string password, CancellationToken ct = default)
    {
        if (!CurrentAccount.IsGuest)
            throw new InvalidOperationException("Для создания новой учётной записи сначала выйдите из текущей.");
        string normalizedLogin = ValidateCredentials(login, password);
        string passwordHash = HashPassword(password);

        await using SqliteConnection connection = await _store.Database.OpenConnectionAsync(ct);
        await using SqliteTransaction transaction = (SqliteTransaction)await connection.BeginTransactionAsync(ct);
        try
        {
            await using var create = connection.CreateCommand();
            create.Transaction = transaction;
            create.CommandText = """
                INSERT INTO Users
                (Login, PasswordHash, Name, Age, Gender, HeightCm, WeightKg, ActivityLevel, CreatedAt)
                VALUES (@Login, @PasswordHash, @Name, 0, 0, 0, 0, 3, @CreatedAt);
                SELECT last_insert_rowid();
                """;
            create.Parameters.AddWithValue("@Login", normalizedLogin);
            create.Parameters.AddWithValue("@PasswordHash", passwordHash);
            create.Parameters.AddWithValue("@Name", normalizedLogin);
            create.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            int newUserId = checked((int)(long)(await create.ExecuteScalarAsync(ct)
                ?? throw new InvalidOperationException("Не удалось создать учётную запись.")));

            foreach (string table in new[] { "AppDiaryEntries", "AppWaterEntries", "AppProducts" })
            {
                await using var move = connection.CreateCommand();
                move.Transaction = transaction;
                move.CommandText = $"UPDATE {table} SET UserId = @NewUserId WHERE UserId = @GuestUserId;";
                move.Parameters.AddWithValue("@NewUserId", newUserId);
                move.Parameters.AddWithValue("@GuestUserId", _store.GuestUserId);
                await move.ExecuteNonQueryAsync(ct);
            }

            await using (var moveSettings = connection.CreateCommand())
            {
                moveSettings.Transaction = transaction;
                moveSettings.CommandText = "UPDATE AppSettings SET UserId = @NewUserId WHERE UserId = @GuestUserId;";
                moveSettings.Parameters.AddWithValue("@NewUserId", newUserId);
                moveSettings.Parameters.AddWithValue("@GuestUserId", _store.GuestUserId);
                await moveSettings.ExecuteNonQueryAsync(ct);
            }

            await transaction.CommitAsync(ct);
            _activeAccount = new AccountStatus(newUserId, normalizedLogin, IsGuest: false);
            return CurrentAccount;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ArgumentException("Этот логин уже занят.", nameof(login), ex);
        }
    }

    public async Task<AccountStatus> SignInAsync(string login, string password, CancellationToken ct = default)
    {
        if (!CurrentAccount.IsGuest)
            throw new InvalidOperationException("Для смены учётной записи сначала выйдите из текущей.");
        string normalizedLogin = ValidateCredentials(login, password);
        Calorator.Database.Models.User? user = await _store.DataAccess.GetUserByLoginAsync(normalizedLogin, ct);
        if (user is null || user.Id == _store.GuestUserId || !VerifyPassword(password, user.PasswordHash))
            throw new UnauthorizedAccessException("Неверный логин или пароль.");
        bool isAdministrator = await _store.IsAdministratorAsync(user.Id, ct);
        _activeAccount = new AccountStatus(user.Id, user.Login, IsGuest: false, IsAdministrator: isAdministrator);
        return CurrentAccount;
    }

    public Task SignOutAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _activeAccount = new AccountStatus(_store.GuestUserId, null, IsGuest: true);
        return Task.CompletedTask;
    }

    private static string ValidateCredentials(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login)) throw new ArgumentException("Введите логин.", nameof(login));
        if (string.IsNullOrWhiteSpace(password)) throw new ArgumentException("Введите пароль.", nameof(password));
        string normalized = login.Trim();
        if (normalized.Equals(AppStore.GuestLogin, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Выберите другой логин.", nameof(login));
        return normalized;
    }

    private static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, HashIterations, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2-sha256${HashIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string encoded)
    {
        string[] parts = encoded.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2-sha256" ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int iterations) ||
            iterations < 1 || iterations > 1_000_000)
            return false;
        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expected = Convert.FromBase64String(parts[3]);
            if (salt.Length != 16 || expected.Length != 32) return false;
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
