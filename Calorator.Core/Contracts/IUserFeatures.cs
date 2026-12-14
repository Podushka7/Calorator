using Calorator.Interface.Models;

namespace Calorator.Interface.Contracts;

/// <summary>Account, personal product and water actions used by the integrated application.</summary>
public interface IUserFeatures
{
    AccountStatus CurrentAccount { get; }
    Task<AccountStatus> RegisterAsync(string login, string password, CancellationToken ct = default);
    Task<AccountStatus> SignInAsync(string login, string password, CancellationToken ct = default);
    Task SignOutAsync(CancellationToken ct = default);
    Task<string> GetOneCUrlTemplateAsync(CancellationToken ct = default);
    Task SaveOneCUrlTemplateAsync(string template, CancellationToken ct = default);
    Task<ProductInfo> SavePersonalProductAsync(ProductInfo product, CancellationToken ct = default);
    Task<IReadOnlyList<WaterRecord>> GetWaterAsync(DateTime date, CancellationToken ct = default);
    Task<WaterRecord> AddWaterAsync(DateTime date, int milliliters, CancellationToken ct = default);
    Task<bool> UpdateWaterAsync(int entryId, int milliliters, CancellationToken ct = default);
    Task<bool> RemoveWaterAsync(int entryId, CancellationToken ct = default);
    EnergyGoalResult EstimateEnergyGoal(EnergyGoalInput input);
}
