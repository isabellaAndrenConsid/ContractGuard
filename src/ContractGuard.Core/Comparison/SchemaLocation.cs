using Microsoft.OpenApi;

namespace ContractGuard.Core.Comparison;

/// <summary>Describes where in an endpoint a schema is, such as "Response 200: items[].price (schema Order)".</summary>
internal sealed record SchemaLocation(string Place, string PropertyPath = "", string? SchemaName = null)
{
    public SchemaLocation Property(string name) =>
        this with { PropertyPath = PropertyPath.Length == 0 ? name : $"{PropertyPath}.{name}" };

    public SchemaLocation Items() => this with { PropertyPath = $"{PropertyPath}[]" };

    public SchemaLocation InSchema(IOpenApiSchema schema) =>
        schema is OpenApiSchemaReference reference ? this with { SchemaName = reference.Reference.Id } : this;

    public override string ToString() =>
        Place
        + (PropertyPath.Length == 0 ? "" : $": {PropertyPath}")
        + (SchemaName is null ? "" : $" (schema {SchemaName})");
}
