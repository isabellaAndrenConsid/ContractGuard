using System.Text.Json;
using ContractGuard.Core.Models;
using Microsoft.JSInterop;

namespace ContractGuard.Web.Services;

/// <summary>
/// The only class that accesses localStorage. Every change starts from the currently saved data,
/// so unreadable data is never overwritten.
/// </summary>
public sealed class ContractStore(IJSRuntime js)
{
    private const string StorageKey = "contractguard.contracts";

    // Missing values are read as damaged data instead of crashing the page later.
    private static readonly JsonSerializerOptions ReadOptions = new() { RespectNullableAnnotations = true };

    public async Task<List<Contract>> GetAllAsync()
    {
        try
        {
            var json = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
            return json is null ? [] : Deserialize(json);
        }
        catch (JsonException exception)
        {
            throw new ContractStoreException("The saved contracts could not be read because the data is damaged. Nothing has been changed.", exception);
        }
        catch (JSException exception)
        {
            throw new ContractStoreException("The browser's storage is not available. Check that the browser allows this site to store data.", exception);
        }
    }

    public Task AddContractAsync(Contract contract) =>
        UpdateAsync(contracts => contracts.Add(contract));

    public Task DeleteContractAsync(Guid contractId) =>
        UpdateAsync(contracts => contracts.RemoveAll(contract => contract.Id == contractId));

    public Task AddVersionAsync(Guid contractId, ContractVersion version) =>
        UpdateAsync(contracts =>
        {
            var contract = contracts.Find(contract => contract.Id == contractId)
                ?? throw new ContractStoreException("The version was not saved because the contract no longer exists. It may have been deleted in another tab. Refresh the page to see your current contracts.");
            contract.Versions.Add(version);
        });

    public Task DeleteVersionAsync(Guid contractId, Guid versionId) =>
        UpdateAsync(contracts => contracts.Find(contract => contract.Id == contractId)?.Versions.RemoveAll(version => version.Id == versionId));

    private async Task UpdateAsync(Action<List<Contract>> change)
    {
        var contracts = await GetAllAsync();
        change(contracts);
        await SaveAsync(contracts);
    }

    private async Task SaveAsync(List<Contract> contracts)
    {
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(contracts));
        }
        catch (JSException exception)
        {
            throw new ContractStoreException("The change could not be saved. The browser's storage may be full: delete versions you no longer need and try again.", exception);
        }
    }

    private static List<Contract> Deserialize(string json)
    {
        var contracts = JsonSerializer.Deserialize<List<Contract>>(json, ReadOptions) ?? [];

        return AreComplete(contracts, contract => contract.Id)
            && contracts.All(contract => AreComplete(contract.Versions, version => version.Id))
            ? contracts
            : throw new JsonException("An item is missing or has the same id as another item.");
    }

    private static bool AreComplete<T>(List<T> items, Func<T, Guid> getId) where T : class =>
        items.All(item => item is not null) && items.DistinctBy(getId).Count() == items.Count;
}
