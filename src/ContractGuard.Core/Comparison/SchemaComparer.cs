using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace ContractGuard.Core.Comparison;

/// <summary>
/// Compares the schemas of one parameter, request body or response.
/// Schemas are compared level by level, so a change is reported at its shortest location.
/// Each pair is compared once, so schemas that refer to themselves do not cause an endless loop.
/// </summary>
internal sealed class SchemaComparer(EndpointChanges changes, Direction direction, string place)
{
    private readonly HashSet<(IOpenApiSchema, IOpenApiSchema)> compared = [];
    private readonly Queue<(IOpenApiSchema? Old, IOpenApiSchema? New, SchemaLocation Location)> pending = [];

    public void Compare(IOpenApiSchema? oldSchema, IOpenApiSchema? newSchema)
    {
        pending.Enqueue((oldSchema, newSchema, new SchemaLocation(place)));

        while (pending.TryDequeue(out var next))
        {
            ComparePair(next.Old, next.New, next.Location);
        }
    }

    private void ComparePair(IOpenApiSchema? oldSchema, IOpenApiSchema? newSchema, SchemaLocation location)
    {
        if (oldSchema is null && newSchema is null)
        {
            return;
        }

        if (oldSchema is null || newSchema is null)
        {
            changes.AddWithoutRule(location.ToString(),
                oldSchema is null ? "A schema was added where there was none." : "The schema was removed.");
            return;
        }

        // Following a reference is slow in the browser, so it is done once per schema.
        var oldTarget = References.Follow(oldSchema) as IOpenApiSchema;
        var newTarget = References.Follow(newSchema) as IOpenApiSchema;

        if (oldTarget is null || newTarget is null)
        {
            changes.AddWithoutRule(location.ToString(), References.UnresolvedExplanation);
        }
        else if (compared.Add((oldTarget, newTarget)))
        {
            CompareContents(oldTarget, newTarget, location.InSchema(newSchema));
        }
    }

    private void CompareContents(IOpenApiSchema oldSchema, IOpenApiSchema newSchema, SchemaLocation location)
    {
        if (IsTypeChanged(oldSchema, newSchema))
        {
            changes.Add(ChangeKind.TypeChanged, direction, location.ToString(),
                $"The type changed from {Describe(TypeOf(oldSchema))} to {Describe(TypeOf(newSchema))}.");
            return;
        }

        CompareEnumValues(oldSchema, newSchema, location);
        CompareProperties(oldSchema, newSchema, location);
        CompareRequired(oldSchema, newSchema, location);
        CompareDetailsWithoutRules(oldSchema, newSchema, location);

        pending.Enqueue((oldSchema.Items, newSchema.Items, location.Items()));
        pending.Enqueue((oldSchema.AdditionalProperties, newSchema.AdditionalProperties, location.Property("*")));
        ComparePatternProperties(oldSchema, newSchema, location);
        CompareCombination("allOf", oldSchema.AllOf, newSchema.AllOf, location);
        CompareCombination("oneOf", oldSchema.OneOf, newSchema.OneOf, location);
        CompareCombination("anyOf", oldSchema.AnyOf, newSchema.AnyOf, location);
    }

    private void CompareEnumValues(IOpenApiSchema oldSchema, IOpenApiSchema newSchema, SchemaLocation location)
    {
        var oldValues = EnumValues(oldSchema);
        var newValues = EnumValues(newSchema);

        if ((oldValues.Count == 0) != (newValues.Count == 0))
        {
            changes.AddWithoutRule(location.ToString(),
                oldValues.Count == 0 ? "The value is now limited to a fixed list." : "The value is no longer limited to a fixed list.");
            return;
        }

        foreach (var value in oldValues.Except(newValues))
        {
            changes.Add(ChangeKind.EnumValueRemoved, direction, location.ToString(), $"The enum value {value} was removed.");
        }

        foreach (var value in newValues.Except(oldValues))
        {
            changes.AddWithoutRule(location.ToString(), $"The enum value {value} was added.");
        }
    }

    private void CompareProperties(IOpenApiSchema oldSchema, IOpenApiSchema newSchema, SchemaLocation location)
    {
        var oldProperties = Properties(oldSchema);
        var newProperties = Properties(newSchema);

        foreach (var (name, oldProperty) in oldProperties)
        {
            if (newProperties.TryGetValue(name, out var newProperty))
            {
                pending.Enqueue((oldProperty, newProperty, location.Property(name)));
            }
            else
            {
                changes.Add(ChangeKind.Removed, direction, location.Property(name).ToString(), direction == Direction.Request
                    ? "The property was removed. Requests that still send it may be rejected."
                    : "The property was removed. Consumers that read it will no longer receive it.");
            }
        }

        foreach (var name in newProperties.Keys.Except(oldProperties.Keys))
        {
            AddNewProperty(newSchema.Required?.Contains(name) == true, location.Property(name).ToString());
        }
    }

    private void AddNewProperty(bool required, string location)
    {
        if (!required)
        {
            changes.Add(ChangeKind.OptionalAdded, direction, location, "An optional property was added.");
            return;
        }

        changes.Add(ChangeKind.RequiredAdded, direction, location, direction == Direction.Request
            ? "A required property was added. Existing requests do not include it."
            : "A required property was added. Consumers that do not accept unknown properties may be affected.");
    }

    private void CompareRequired(IOpenApiSchema oldSchema, IOpenApiSchema newSchema, SchemaLocation location)
    {
        var oldRequired = oldSchema.Required ?? new HashSet<string>();
        var newRequired = newSchema.Required ?? new HashSet<string>();

        // Added and removed properties are already reported by CompareProperties.
        var added = Properties(newSchema).Keys.Except(Properties(oldSchema).Keys);
        var removed = Properties(oldSchema).Keys.Except(Properties(newSchema).Keys);

        foreach (var name in newRequired.Except(oldRequired).Except(added))
        {
            AddBecameRequired(location.Property(name).ToString());
        }

        foreach (var name in oldRequired.Except(newRequired).Except(removed))
        {
            changes.AddWithoutRule(location.Property(name).ToString(), "The property is no longer required.");
        }
    }

    private void AddBecameRequired(string location)
    {
        if (direction == Direction.Request)
        {
            changes.Add(ChangeKind.BecameRequired, direction, location, "The property is now required. Existing requests may leave it out.");
        }
        else
        {
            changes.AddWithoutRule(location, "The property is now required.");
        }
    }

    private void CompareDetailsWithoutRules(IOpenApiSchema oldSchema, IOpenApiSchema newSchema, SchemaLocation location)
    {
        (string Name, object? Old, object? New)[] details =
        [
            ("type", TypeOf(oldSchema), TypeOf(newSchema)),
            ("nullable", IsNullable(oldSchema), IsNullable(newSchema)),
            ("format", oldSchema.Format, newSchema.Format),
            ("pattern", oldSchema.Pattern, newSchema.Pattern),
            ("const", oldSchema.Const, newSchema.Const),
            ("minimum", oldSchema.Minimum, newSchema.Minimum),
            ("maximum", oldSchema.Maximum, newSchema.Maximum),
            ("exclusiveMinimum", oldSchema.ExclusiveMinimum, newSchema.ExclusiveMinimum),
            ("exclusiveMaximum", oldSchema.ExclusiveMaximum, newSchema.ExclusiveMaximum),
            ("multipleOf", oldSchema.MultipleOf, newSchema.MultipleOf),
            ("minLength", oldSchema.MinLength, newSchema.MinLength),
            ("maxLength", oldSchema.MaxLength, newSchema.MaxLength),
            ("minItems", oldSchema.MinItems, newSchema.MinItems),
            ("maxItems", oldSchema.MaxItems, newSchema.MaxItems),
            ("minProperties", oldSchema.MinProperties, newSchema.MinProperties),
            ("maxProperties", oldSchema.MaxProperties, newSchema.MaxProperties),
            ("uniqueItems", oldSchema.UniqueItems ?? false, newSchema.UniqueItems ?? false),
            ("additionalProperties allowed", oldSchema.AdditionalPropertiesAllowed, newSchema.AdditionalPropertiesAllowed)
        ];

        foreach (var (name, oldValue, newValue) in details.Where(detail => !Equals(detail.Old, detail.New)))
        {
            changes.AddWithoutRule(location.ToString(), $"'{name}' changed from {Describe(oldValue)} to {Describe(newValue)}.");
        }
    }

    private void ComparePatternProperties(IOpenApiSchema oldSchema, IOpenApiSchema newSchema, SchemaLocation location)
    {
        var oldPatterns = oldSchema.PatternProperties ?? new Dictionary<string, IOpenApiSchema>();
        var newPatterns = newSchema.PatternProperties ?? new Dictionary<string, IOpenApiSchema>();

        // A pattern that was added or removed has no counterpart, which ComparePair reports.
        foreach (var pattern in oldPatterns.Keys.Union(newPatterns.Keys))
        {
            oldPatterns.TryGetValue(pattern, out var oldProperty);
            newPatterns.TryGetValue(pattern, out var newProperty);
            pending.Enqueue((oldProperty, newProperty, location.Property(pattern)));
        }
    }

    private void CompareCombination(string name, IList<IOpenApiSchema>? oldSchemas, IList<IOpenApiSchema>? newSchemas, SchemaLocation location)
    {
        oldSchemas ??= [];
        newSchemas ??= [];

        if (oldSchemas.Count != newSchemas.Count)
        {
            changes.AddWithoutRule(location.ToString(),
                $"The number of schemas in '{name}' changed from {oldSchemas.Count} to {newSchemas.Count}.");
            return;
        }

        foreach (var (oldSchema, newSchema) in oldSchemas.Zip(newSchemas))
        {
            pending.Enqueue((oldSchema, newSchema, location));
        }
    }

    private static bool IsTypeChanged(IOpenApiSchema oldSchema, IOpenApiSchema newSchema) =>
        TypeOf(oldSchema) is { } oldType && TypeOf(newSchema) is { } newType && oldType != newType;

    /// <summary>The type without "null", because OpenAPI 3.0 and 3.1 describe nullable values differently.</summary>
    private static JsonSchemaType? TypeOf(IOpenApiSchema schema) => schema.Type & ~JsonSchemaType.Null;

    private static bool IsNullable(IOpenApiSchema schema) => schema.Type?.HasFlag(JsonSchemaType.Null) == true;

    private static IDictionary<string, IOpenApiSchema> Properties(IOpenApiSchema schema) =>
        schema.Properties ?? new Dictionary<string, IOpenApiSchema>();

    private static HashSet<string> EnumValues(IOpenApiSchema schema) => [.. (schema.Enum ?? []).Select(DescribeEnumValue)];

    private static string DescribeEnumValue(JsonNode? value) =>
        value is JsonValue json && json.TryGetValue<string>(out var text) ? $"\"{text}\"" : value?.ToJsonString() ?? "null";

    private static string Describe(object? value) => value switch
    {
        null => "not set",
        JsonSchemaType type => type == 0 ? "null" : type.ToString().ToLowerInvariant(),
        bool flag => flag ? "true" : "false",
        _ => $"{value}"
    };
}
