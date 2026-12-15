using Microsoft.OpenApi;

namespace ContractGuard.Core.Comparison;

/// <summary>Recognises references that could not be followed, such as links to other files.</summary>
internal static class References
{
    public const string UnresolvedExplanation =
        "This part refers to a definition that is missing or in another file, so it could not be compared.";

    public static bool IsUnresolved(object? element) =>
        element is IOpenApiReferenceHolder { UnresolvedReference: true };
}
