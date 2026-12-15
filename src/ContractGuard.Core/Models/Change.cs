namespace ContractGuard.Core.Models;

public enum Classification
{
    Breaking,
    PotentiallyBreaking,
    NonBreaking
}

/// <summary>One difference between two versions of a contract.</summary>
public sealed record Change(Classification Classification, string Path, string Method, string Location, string Explanation);
