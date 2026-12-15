using ContractGuard.Core.Models;

namespace ContractGuard.Core.Comparison;

/// <summary>Collects the changes found in one endpoint.</summary>
internal sealed class EndpointChanges(string path, string method)
{
    private readonly List<Change> changes = [];

    /// <summary>The same change can be found once per content type, but is only reported once.</summary>
    public IEnumerable<Change> All => changes.Distinct();

    public void Add(ChangeKind kind, Direction? direction, string location, string explanation) =>
        changes.Add(new Change(ChangeClassifier.Classify(kind, direction), path, method, location, explanation));

    public void AddWithoutRule(string location, string explanation) =>
        Add(ChangeKind.Other, null, location, $"{explanation} There is no specific rule for this, so review it manually.");
}
