using Microsoft.OpenApi;

namespace ContractGuard.Core.Comparison;

/// <summary>Follows references and recognises those that cannot be followed, such as links to other files.</summary>
internal static class References
{
    public const string UnresolvedExplanation =
        "This part refers to a definition that is missing, circular or in another file, so it could not be compared.";

    public static bool IsUnresolved(object? element) => element is not null && Follow(element) is null;

    /// <summary>Returns what a reference finally points to, or null if it cannot be followed. Other elements are returned as they are.</summary>
    public static object? Follow(object element)
    {
        try
        {
            return element switch
            {
                OpenApiSchemaReference schema => schema.RecursiveTarget,
                OpenApiParameterReference parameter => parameter.RecursiveTarget,
                OpenApiRequestBodyReference requestBody => requestBody.RecursiveTarget,
                OpenApiResponseReference response => response.RecursiveTarget,
                OpenApiMediaTypeReference mediaType => mediaType.RecursiveTarget,
                OpenApiPathItemReference pathItem => pathItem.RecursiveTarget,
                _ => element
            };
        }
        catch (InvalidOperationException)
        {
            // The OpenAPI library throws when references only point at each other.
            return null;
        }
    }
}
