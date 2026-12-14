using System.Globalization;
using Calorator.BusinessLogic.Contracts;
using Calorator.BusinessLogic.Models;
using Calorator.Database.Implementation;
using Microsoft.Data.Sqlite;

namespace Calorator.Integration;

/// <summary>Stores product snapshots and user-scoped diary and water entries.</summary>
public sealed class SqliteDiaryRepository : IDiaryRepository
{
    private const string DiaryEntryColumns = """
        Id, UserId, Date, MealType, ProductName, Barcode, CaloriesPer100g,
        ProteinPer100g, FatPer100g, CarbohydratesPer100g, Grams,
        Calories, Protein, Fat, Carbohydrates
        """;

    private readonly SqliteDatabase _database;

    public SqliteDiaryRepository(SqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task<DiaryEntry> AddEntryAsync(NewDiaryEntry entry, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AppDiaryEntries
            (UserId, Date, MealType, ProductName, Barcode, CaloriesPer100g, ProteinPer100g,
             FatPer100g, CarbohydratesPer100g, Grams, Calories, Protein, Fat, Carbohydrates)
            VALUES (@UserId, @Date, @MealType, @ProductName, @Barcode, @CaloriesPer100g,
                    @ProteinPer100g, @FatPer100g, @CarbohydratesPer100g, @Grams,
                    @Calories, @Protein, @Fat, @Carbohydrates);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("@UserId", entry.UserId);
        command.Parameters.AddWithValue("@Date", FormatDate(entry.Date));
        command.Parameters.AddWithValue("@MealType", (int)entry.MealType);
        command.Parameters.AddWithValue("@ProductName", entry.Product.Name);
        command.Parameters.AddWithValue("@Barcode", (object?)entry.Product.Barcode ?? DBNull.Value);
        command.Parameters.AddWithValue("@CaloriesPer100g", entry.Product.CaloriesPer100g);
        command.Parameters.AddWithValue("@ProteinPer100g", entry.Product.ProteinPer100g);
        command.Parameters.AddWithValue("@FatPer100g", entry.Product.FatPer100g);
        command.Parameters.AddWithValue("@CarbohydratesPer100g", entry.Product.CarbohydratesPer100g);
        command.Parameters.AddWithValue("@Grams", entry.Grams);
        command.Parameters.AddWithValue("@Calories", entry.Nutrition.Calories);
        command.Parameters.AddWithValue("@Protein", entry.Nutrition.Protein);
        command.Parameters.AddWithValue("@Fat", entry.Nutrition.Fat);
        command.Parameters.AddWithValue("@Carbohydrates", entry.Nutrition.Carbohydrates);
        int id = checked((int)(long)(await command.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("Не удалось сохранить запись дневника.")));
        return new DiaryEntry(id, entry.UserId, entry.Date, entry.MealType,
            entry.Product, entry.Grams, entry.Nutrition);
    }

    public async Task<IReadOnlyList<DiaryEntry>> GetEntriesAsync(
        int userId, DateOnly date, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {DiaryEntryColumns}
            FROM AppDiaryEntries WHERE UserId = @UserId AND Date = @Date;
            """;
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Date", FormatDate(date));
        var result = new List<DiaryEntry>();
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            result.Add(ReadDiaryEntry(reader));
        return result;
    }

    public async Task<DiaryEntry?> GetEntryAsync(
        int userId, int entryId, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {DiaryEntryColumns}
            FROM AppDiaryEntries WHERE Id = @Id AND UserId = @UserId;
            """;
        command.Parameters.AddWithValue("@Id", entryId);
        command.Parameters.AddWithValue("@UserId", userId);
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadDiaryEntry(reader) : null;
    }

    public async Task<bool> UpdateEntryAsync(
        DiaryEntryUpdate update, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            UPDATE AppDiaryEntries
            SET ProductName = @ProductName, Barcode = @Barcode, Grams = @Grams, MealType = @MealType,
                CaloriesPer100g = @CaloriesPer100g, ProteinPer100g = @ProteinPer100g,
                FatPer100g = @FatPer100g, CarbohydratesPer100g = @CarbohydratesPer100g,
                Calories = @Calories, Protein = @Protein, Fat = @Fat, Carbohydrates = @Carbohydrates
            WHERE Id = @Id AND UserId = @UserId
                AND ProductName = @CurrentProductName AND Barcode IS @CurrentBarcode
                AND CaloriesPer100g = @CurrentCaloriesPer100g AND ProteinPer100g = @CurrentProteinPer100g
                AND FatPer100g = @CurrentFatPer100g AND CarbohydratesPer100g = @CurrentCarbohydratesPer100g;
            """;
        command.Parameters.AddWithValue("@Id", update.EntryId);
        command.Parameters.AddWithValue("@UserId", update.UserId);
        command.Parameters.AddWithValue("@ProductName", update.UpdatedProduct.Name);
        command.Parameters.AddWithValue("@Barcode", (object?)update.UpdatedProduct.Barcode ?? DBNull.Value);
        command.Parameters.AddWithValue("@CaloriesPer100g", update.UpdatedProduct.CaloriesPer100g);
        command.Parameters.AddWithValue("@ProteinPer100g", update.UpdatedProduct.ProteinPer100g);
        command.Parameters.AddWithValue("@FatPer100g", update.UpdatedProduct.FatPer100g);
        command.Parameters.AddWithValue("@CarbohydratesPer100g", update.UpdatedProduct.CarbohydratesPer100g);
        command.Parameters.AddWithValue("@CurrentProductName", update.ExpectedProduct.Name);
        command.Parameters.AddWithValue("@CurrentBarcode", (object?)update.ExpectedProduct.Barcode ?? DBNull.Value);
        command.Parameters.AddWithValue("@CurrentCaloriesPer100g", update.ExpectedProduct.CaloriesPer100g);
        command.Parameters.AddWithValue("@CurrentProteinPer100g", update.ExpectedProduct.ProteinPer100g);
        command.Parameters.AddWithValue("@CurrentFatPer100g", update.ExpectedProduct.FatPer100g);
        command.Parameters.AddWithValue("@CurrentCarbohydratesPer100g", update.ExpectedProduct.CarbohydratesPer100g);
        command.Parameters.AddWithValue("@Grams", update.Grams);
        command.Parameters.AddWithValue("@MealType", (int)update.MealType);
        command.Parameters.AddWithValue("@Calories", update.Nutrition.Calories);
        command.Parameters.AddWithValue("@Protein", update.Nutrition.Protein);
        command.Parameters.AddWithValue("@Fat", update.Nutrition.Fat);
        command.Parameters.AddWithValue("@Carbohydrates", update.Nutrition.Carbohydrates);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeleteEntryAsync(int userId, int entryId, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM AppDiaryEntries WHERE Id = @Id AND UserId = @UserId;";
        command.Parameters.AddWithValue("@Id", entryId);
        command.Parameters.AddWithValue("@UserId", userId);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<WaterEntry> AddWaterAsync(NewWaterEntry entry, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AppWaterEntries (UserId, Date, Time, Milliliters)
            VALUES (@UserId, @Date, @Time, @Milliliters);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("@UserId", entry.UserId);
        command.Parameters.AddWithValue("@Date", FormatDate(entry.Date));
        command.Parameters.AddWithValue("@Time", entry.Time.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("@Milliliters", entry.Milliliters);
        int id = checked((int)(long)(await command.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("Не удалось сохранить запись о воде.")));
        return new WaterEntry(id, entry.UserId, entry.Date, entry.Time, entry.Milliliters);
    }

    public async Task<IReadOnlyList<WaterEntry>> GetWaterAsync(
        int userId, DateOnly date, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, UserId, Date, Time, Milliliters
            FROM AppWaterEntries WHERE UserId = @UserId AND Date = @Date;
            """;
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Date", FormatDate(date));
        var result = new List<WaterEntry>();
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            result.Add(new WaterEntry(reader.GetInt32(0), reader.GetInt32(1), ParseDate(reader.GetString(2)),
                TimeOnly.ParseExact(reader.GetString(3), "HH:mm:ss.fffffff", CultureInfo.InvariantCulture), reader.GetInt32(4)));
        return result;
    }

    public async Task<bool> UpdateWaterAsync(
        int userId, int entryId, int milliliters, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE AppWaterEntries SET Milliliters = @Milliliters WHERE Id = @Id AND UserId = @UserId;";
        command.Parameters.AddWithValue("@Id", entryId);
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Milliliters", milliliters);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeleteWaterAsync(int userId, int entryId, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM AppWaterEntries WHERE Id = @Id AND UserId = @UserId;";
        command.Parameters.AddWithValue("@Id", entryId);
        command.Parameters.AddWithValue("@UserId", userId);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static DiaryEntry ReadDiaryEntry(SqliteDataReader reader)
    {
        var product = new ProductSnapshot(reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5),
            reader.GetDouble(6), reader.GetDouble(7), reader.GetDouble(8), reader.GetDouble(9));
        var nutrition = new NutritionValues(reader.GetDouble(11), reader.GetDouble(12),
            reader.GetDouble(13), reader.GetDouble(14));
        return new DiaryEntry(reader.GetInt32(0), reader.GetInt32(1), ParseDate(reader.GetString(2)),
            (MealType)reader.GetInt32(3), product, reader.GetDouble(10), nutrition);
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static DateOnly ParseDate(string date) => DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
