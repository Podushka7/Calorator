using Calorator.BusinessLogic.Models;
using Calorator.Database.Implementation;
using Calorator.Interface.Models;
using Microsoft.Data.Sqlite;

namespace Calorator.Integration;

/// <summary>Products deliberately saved by a user for later selection.</summary>
public sealed class PersonalProductStore
{
    private readonly SqliteDatabase _database;

    public PersonalProductStore(SqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task<ProductInfo> SaveAsync(int userId, ProductSnapshot product, CancellationToken ct = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AppProducts
            (UserId, Name, Barcode, CaloriesPer100g, ProteinPer100g, FatPer100g, CarbohydratesPer100g)
            VALUES (@UserId, @Name, @Barcode, @CaloriesPer100g, @ProteinPer100g, @FatPer100g, @CarbohydratesPer100g)
            ON CONFLICT(UserId, Barcode) DO UPDATE SET
                Name = excluded.Name,
                CaloriesPer100g = excluded.CaloriesPer100g,
                ProteinPer100g = excluded.ProteinPer100g,
                FatPer100g = excluded.FatPer100g,
                CarbohydratesPer100g = excluded.CarbohydratesPer100g;
            """;
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Name", product.Name);
        command.Parameters.AddWithValue("@Barcode", (object?)product.Barcode ?? DBNull.Value);
        command.Parameters.AddWithValue("@CaloriesPer100g", product.CaloriesPer100g);
        command.Parameters.AddWithValue("@ProteinPer100g", product.ProteinPer100g);
        command.Parameters.AddWithValue("@FatPer100g", product.FatPer100g);
        command.Parameters.AddWithValue("@CarbohydratesPer100g", product.CarbohydratesPer100g);
        await command.ExecuteNonQueryAsync(ct);
        return Map(product);
    }

    public async Task<IReadOnlyList<ProductInfo>> GetAllAsync(int userId, CancellationToken ct = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT Name, Barcode, CaloriesPer100g, ProteinPer100g, FatPer100g, CarbohydratesPer100g
            FROM AppProducts WHERE UserId = @UserId ORDER BY Name;
            """;
        command.Parameters.AddWithValue("@UserId", userId);
        var result = new List<ProductInfo>();
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) result.Add(Map(reader));
        return result;
    }

    public async Task<ProductInfo?> GetByBarcodeAsync(int userId, string barcode, CancellationToken ct = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(ct);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT Name, Barcode, CaloriesPer100g, ProteinPer100g, FatPer100g, CarbohydratesPer100g
            FROM AppProducts WHERE UserId = @UserId AND Barcode = @Barcode LIMIT 1;
            """;
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Barcode", barcode);
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Map(reader) : null;
    }

    private static ProductInfo Map(SqliteDataReader reader) => new()
    {
        Name = reader.GetString(0), Barcode = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
        CaloriesPer100g = reader.GetDouble(2), ProteinPer100g = reader.GetDouble(3),
        FatPer100g = reader.GetDouble(4), CarbohydratesPer100g = reader.GetDouble(5)
    };

    private static ProductInfo Map(ProductSnapshot product) => new()
    {
        Name = product.Name, Barcode = product.Barcode ?? string.Empty,
        CaloriesPer100g = product.CaloriesPer100g, ProteinPer100g = product.ProteinPer100g,
        FatPer100g = product.FatPer100g, CarbohydratesPer100g = product.CarbohydratesPer100g
    };
}
