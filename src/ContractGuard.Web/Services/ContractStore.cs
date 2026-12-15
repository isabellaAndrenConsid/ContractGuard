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

    public async Task<List<Contract>> GetAllAsync()
    {
        try
        {
            var json = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
            return json is null ? [] : JsonSerializer.Deserialize<List<Contract>>(json) ?? [];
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
        UpdateAsync(contracts => contracts.Find(contract => contract.Id == contractId)?.Versions.Add(version));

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
}
