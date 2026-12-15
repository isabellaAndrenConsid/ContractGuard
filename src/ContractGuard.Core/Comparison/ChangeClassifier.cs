using ContractGuard.Core.Models;

namespace ContractGuard.Core.Comparison;

internal enum ChangeKind
{
    EndpointRemoved,
    EndpointAdded,
    TypeChanged,
    EnumValueRemoved,
    RequiredAdded,
    OptionalAdded,
    Removed,
    BecameRequired,

    /// <summary>A detected change that has no rule of its own.</summary>
    Other
}

internal enum Direction
{
    Request,
    Response
}

/// <summary>The comparison rules, seen from an existing API consumer's perspective.</summary>
internal static class ChangeClassifier
{
    public static Classification Classify(ChangeKind kind, Direction? direction) => (kind, direction) switch
    {
        (ChangeKind.EndpointRemoved, _) => Classification.Breaking,
        (ChangeKind.EndpointAdded, _) => Classification.NonBreaking,
        (ChangeKind.TypeChanged, _) => Classification.Breaking,
        (ChangeKind.EnumValueRemoved, _) => Classification.Breaking,
        (ChangeKind.OptionalAdded, _) => Classification.NonBreaking,
        (ChangeKind.RequiredAdded, Direction.Request) => Classification.Breaking,
        (ChangeKind.RequiredAdded, Direction.Response) => Classification.PotentiallyBreaking,
        (ChangeKind.Removed, Direction.Request) => Classification.PotentiallyBreaking,
        (ChangeKind.Removed, Direction.Response) => Classification.Breaking,
        (ChangeKind.BecameRequired, Direction.Request) => Classification.Breaking,

        // Never assume that a change without a rule is safe.
        _ => Classification.PotentiallyBreaking
    };
}
