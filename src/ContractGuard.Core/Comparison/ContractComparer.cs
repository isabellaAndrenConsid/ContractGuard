using ContractGuard.Core.Models;
using Microsoft.OpenApi;

namespace ContractGuard.Core.Comparison;

/// <summary>Finds the differences between two versions of an OpenAPI specification.</summary>
public static class ContractComparer
{
    private const string EndpointLocation = "Endpoint";
    private const string RequestBodyLocation = "Request body";

    public static IReadOnlyList<Change> Compare(OpenApiDocument oldDocument, OpenApiDocument newDocument) =>
        [.. oldDocument.Paths.Keys.Union(newDocument.Paths.Keys).SelectMany(path =>
            ComparePath(path, oldDocument.Paths.GetValueOrDefault(path), newDocument.Paths.GetValueOrDefault(path)))];

    private static IEnumerable<Change> ComparePath(string path, IOpenApiPathItem? oldPath, IOpenApiPathItem? newPath)
    {
        if (References.IsUnresolved(oldPath) || References.IsUnresolved(newPath))
        {
            var changes = new EndpointChanges(path, "All methods");
            changes.AddWithoutRule(EndpointLocation, References.UnresolvedExplanation);
            return changes.All;
        }

        var oldOperations = oldPath?.Operations ?? [];
        var newOperations = newPath?.Operations ?? [];

        return oldOperations.Keys.Union(newOperations.Keys).SelectMany(method =>
        {
            var changes = new EndpointChanges(path, method.Method);
            CompareEndpoint(oldOperations.GetValueOrDefault(method), newOperations.GetValueOrDefault(method), oldPath, newPath, changes);
            return changes.All;
        });
    }

    private static void CompareEndpoint(
        OpenApiOperation? oldOperation, OpenApiOperation? newOperation,
        IOpenApiPathItem? oldPath, IOpenApiPathItem? newPath,
        EndpointChanges changes)
    {
        if (newOperation is null)
        {
            changes.Add(ChangeKind.EndpointRemoved, null, EndpointLocation, "The endpoint was removed. Calls to it will fail.");
            return;
        }

        if (oldOperation is null)
        {
            changes.Add(ChangeKind.EndpointAdded, null, EndpointLocation, "A new endpoint was added.");
            return;
        }

        // Parameters can be defined for a whole path as well as for one endpoint.
        CompareParameters(
            [.. oldPath?.Parameters ?? [], .. oldOperation.Parameters ?? []],
            [.. newPath?.Parameters ?? [], .. newOperation.Parameters ?? []],
            changes);
        CompareRequestBody(oldOperation.RequestBody, newOperation.RequestBody, changes);
        CompareResponses(oldOperation.Responses ?? [], newOperation.Responses ?? [], changes);
    }

    private static void CompareParameters(List<IOpenApiParameter> oldParameters, List<IOpenApiParameter> newParameters, EndpointChanges changes)
    {
        if (oldParameters.Concat(newParameters).Any(References.IsUnresolved))
        {
            changes.AddWithoutRule("Parameters", References.UnresolvedExplanation);
            return;
        }

        var oldByLocation = ByLocation(oldParameters);
        var newByLocation = ByLocation(newParameters);

        foreach (var location in oldByLocation.Keys.Union(newByLocation.Keys))
        {
            CompareParameter(location, oldByLocation.GetValueOrDefault(location), newByLocation.GetValueOrDefault(location), changes);
        }
    }

    /// <summary>Indexes parameters by name and kind. An endpoint's own parameter replaces the one from its path.</summary>
    private static Dictionary<string, IOpenApiParameter> ByLocation(List<IOpenApiParameter> parameters)
    {
        var result = new Dictionary<string, IOpenApiParameter>();
        foreach (var parameter in parameters)
        {
            result[$"Parameter {parameter.Name} ({parameter.In?.ToString().ToLowerInvariant()})"] = parameter;
        }

        return result;
    }

    private static void CompareParameter(string location, IOpenApiParameter? oldParameter, IOpenApiParameter? newParameter, EndpointChanges changes)
    {
        ComparePresence("parameter", location, oldParameter?.Required, newParameter?.Required, changes);

        if (oldParameter is not null && newParameter is not null)
        {
            var schemas = new SchemaComparer(changes, Direction.Request, location);
            schemas.Compare(oldParameter.Schema, newParameter.Schema);
            CompareContent(oldParameter.Content, newParameter.Content, location, schemas, changes);
        }
    }

    private static void CompareRequestBody(IOpenApiRequestBody? oldBody, IOpenApiRequestBody? newBody, EndpointChanges changes)
    {
        if (References.IsUnresolved(oldBody) || References.IsUnresolved(newBody))
        {
            changes.AddWithoutRule(RequestBodyLocation, References.UnresolvedExplanation);
            return;
        }

        ComparePresence("request body", RequestBodyLocation, oldBody?.Required, newBody?.Required, changes);

        if (oldBody is not null && newBody is not null)
        {
            var schemas = new SchemaComparer(changes, Direction.Request, RequestBodyLocation);
            CompareContent(oldBody.Content, newBody.Content, RequestBodyLocation, schemas, changes);
        }
    }

    /// <summary>Applies the request rules to a whole parameter or request body. Null means that it does not exist.</summary>
    private static void ComparePresence(string name, string location, bool? oldRequired, bool? newRequired, EndpointChanges changes)
    {
        switch (oldRequired, newRequired)
        {
            case (null, true):
                changes.Add(ChangeKind.RequiredAdded, Direction.Request, location, $"A required {name} was added. Existing requests do not include it.");
                break;
            case (null, false):
                changes.Add(ChangeKind.OptionalAdded, Direction.Request, location, $"An optional {name} was added.");
                break;
            case (not null, null):
                changes.Add(ChangeKind.Removed, Direction.Request, location, $"The {name} was removed. Requests that still send it may be rejected.");
                break;
            case (false, true):
                changes.Add(ChangeKind.BecameRequired, Direction.Request, location, $"The {name} is now required. Existing requests may leave it out.");
                break;
            case (true, false):
                changes.AddWithoutRule(location, $"The {name} is no longer required.");
                break;
        }
    }

    private static void CompareResponses(OpenApiResponses oldResponses, OpenApiResponses newResponses, EndpointChanges changes)
    {
        foreach (var status in oldResponses.Keys.Union(newResponses.Keys))
        {
            CompareResponse($"Response {status}", oldResponses.GetValueOrDefault(status), newResponses.GetValueOrDefault(status), changes);
        }
    }

    private static void CompareResponse(string location, IOpenApiResponse? oldResponse, IOpenApiResponse? newResponse, EndpointChanges changes)
    {
        if (References.IsUnresolved(oldResponse) || References.IsUnresolved(newResponse))
        {
            changes.AddWithoutRule(location, References.UnresolvedExplanation);
        }
        else if (oldResponse is null || newResponse is null)
        {
            changes.AddWithoutRule(location, oldResponse is null ? "The response was added." : "The response was removed.");
        }
        else
        {
            var schemas = new SchemaComparer(changes, Direction.Response, location);
            CompareContent(oldResponse.Content, newResponse.Content, location, schemas, changes);
        }
    }

    private static void CompareContent(
        IDictionary<string, IOpenApiMediaType>? oldContent, IDictionary<string, IOpenApiMediaType>? newContent,
        string location, SchemaComparer schemas, EndpointChanges changes)
    {
        oldContent ??= new Dictionary<string, IOpenApiMediaType>();
        newContent ??= new Dictionary<string, IOpenApiMediaType>();

        foreach (var contentType in oldContent.Keys.Union(newContent.Keys))
        {
            if (!newContent.TryGetValue(contentType, out var newMediaType))
            {
                changes.AddWithoutRule(location, $"The content type {contentType} was removed.");
            }
            else if (!oldContent.TryGetValue(contentType, out var oldMediaType))
            {
                changes.AddWithoutRule(location, $"The content type {contentType} was added.");
            }
            else if (References.IsUnresolved(oldMediaType) || References.IsUnresolved(newMediaType))
            {
                changes.AddWithoutRule(location, References.UnresolvedExplanation);
            }
            else
            {
                schemas.Compare(oldMediaType.Schema, newMediaType.Schema);
            }
        }
    }
}
