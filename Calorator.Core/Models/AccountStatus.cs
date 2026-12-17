namespace Calorator.Interface.Models;

public sealed record AccountStatus(int UserId, string? Login, bool IsGuest, bool IsAdministrator = false);
