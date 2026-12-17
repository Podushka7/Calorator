namespace Calorator.BusinessLogic.Models;

public sealed record NewWaterEntry(int UserId, DateOnly Date, TimeOnly Time, int Milliliters);

public sealed record WaterEntry(int Id, int UserId, DateOnly Date, TimeOnly Time, int Milliliters);
