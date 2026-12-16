using ContractGuard.Core.Comparison;
using ContractGuard.Core.Models;
using Microsoft.OpenApi;

namespace ContractGuard.Core.Tests;

public class ContractComparerTests
{
    private const string EmptyObject = "{type: object}";
    private const string OptionalText = "{type: object, properties: {a: {type: string}}}";
    private const string RequiredText = "{type: object, required: [a], properties: {a: {type: string}}}";

    [Fact]
    public void SameContractInJsonAndYaml_HasNoChanges()
    {
        Assert.Empty(ContractComparer.Compare(ReadSample("original-api.json"), ReadSample("original-api.yaml")));
    }

    [Fact]
    public void Samples_HaveExactlyTheExpectedChanges()
    {
        var changes = ContractComparer.Compare(ReadSample("original-api.json"), ReadSample("updated-api.json"));

        string[] expected =
        [
            "Breaking | GET /orders | Parameter limit (query)",
            "Breaking | GET /orders | Parameter customerId (query)",
            "Breaking | GET /orders | Response 200: [].quantity (schema Order)",
            "Breaking | GET /orders | Response 200: [].status (schema Order)",
            "Breaking | GET /orders | Response 200: [].note (schema Order)",
            "PotentiallyBreaking | GET /orders | Response 200: [].currency (schema Order)",
            "NonBreaking | GET /orders | Response 200: [].trackingUrl (schema Order)",
            "PotentiallyBreaking | POST /orders | Request body: note (schema NewOrder)",
            "Breaking | POST /orders | Request body: address (schema NewOrder)",
            "NonBreaking | POST /orders | Request body: giftWrap (schema NewOrder)",
            "Breaking | POST /orders | Request body: deliveryDate (schema NewOrder)",
            "Breaking | POST /orders | Response 201: quantity (schema Order)",
            "Breaking | POST /orders | Response 201: status (schema Order)",
            "Breaking | POST /orders | Response 201: note (schema Order)",
            "PotentiallyBreaking | POST /orders | Response 201: currency (schema Order)",
            "NonBreaking | POST /orders | Response 201: trackingUrl (schema Order)",
            "Breaking | GET /orders/{orderId} | Endpoint",
            "NonBreaking | GET /customers | Endpoint"
        ];
        var actual = changes.Select(change => $"{change.Classification} | {change.Method} {change.Path} | {change.Location}");
        Assert.Equal(expected.Order(), actual.Order());
    }

    [Fact]
    public void EndpointRemoved_IsBreaking()
    {
        var change = CompareSingle(Endpoint("/a") + Endpoint("/b"), Endpoint("/a"));

        Assert.Equal((Classification.Breaking, "/b", "POST"), (change.Classification, change.Path, change.Method));
    }

    [Fact]
    public void EndpointAdded_IsNonBreaking()
    {
        var change = CompareSingle(Endpoint("/a"), Endpoint("/a") + Endpoint("/b"));

        Assert.Equal((Classification.NonBreaking, "/b", "POST"), (change.Classification, change.Path, change.Method));
    }

    [Fact]
    public void MethodChangedOnSamePath_IsRemovedAndAdded()
    {
        var changes = ContractComparer.Compare(Document(Endpoint("/a")), Document(Endpoint("/a", method: "put")));

        Assert.Equal(
            [(Classification.Breaking, "POST"), (Classification.NonBreaking, "PUT")],
            changes.Select(change => (change.Classification, change.Method)));
    }

    // Columns: old schema, new schema, classification in a request, classification in a response.
    [Theory]
    [InlineData(OptionalText, "{type: object, properties: {a: {type: integer}}}", Classification.Breaking, Classification.Breaking)]
    [InlineData("{type: object, properties: {a: {enum: [x, y]}}}", "{type: object, properties: {a: {enum: [x]}}}", Classification.Breaking, Classification.Breaking)]
    [InlineData(EmptyObject, RequiredText, Classification.Breaking, Classification.PotentiallyBreaking)]
    [InlineData(EmptyObject, OptionalText, Classification.NonBreaking, Classification.NonBreaking)]
    [InlineData(OptionalText, EmptyObject, Classification.PotentiallyBreaking, Classification.Breaking)]
    [InlineData(OptionalText, RequiredText, Classification.Breaking, Classification.PotentiallyBreaking)]
    public void SchemaChange_IsClassifiedByItsRule(string oldSchema, string newSchema, Classification inRequest, Classification inResponse)
    {
        AssertSchemaChange(oldSchema, newSchema, inRequest, inResponse);
    }

    [Theory]
    [InlineData(RequiredText, OptionalText)]
    [InlineData("{properties: {a: {enum: [x]}}}", "{properties: {a: {enum: [x, y]}}}")]
    [InlineData(OptionalText, "{type: object, properties: {a: {type: string, enum: [x]}}}")]
    [InlineData(OptionalText, "{type: object, properties: {a: {type: string, format: date}}}")]
    [InlineData(OptionalText, "{type: object, properties: {a: {type: string, maxLength: 5}}}")]
    [InlineData("{properties: {a: {type: object, maxProperties: 1}}}", "{properties: {a: {type: object, maxProperties: 5}}}")]
    [InlineData("{properties: {a: {type: object}}}", "{properties: {a: {type: object, minProperties: 1}}}")]
    [InlineData(OptionalText, "{type: object, properties: {a: {type: string, nullable: true}}}")]
    [InlineData(OptionalText, "{type: object, properties: {a: {}}}")]
    [InlineData(OptionalText, "{type: object, properties: {a: {type: string, oneOf: [{minLength: 1}]}}}")]
    public void SchemaChangeWithoutRule_IsPotentiallyBreaking(string oldSchema, string newSchema)
    {
        AssertSchemaChange(oldSchema, newSchema, Classification.PotentiallyBreaking, Classification.PotentiallyBreaking);
    }

    [Theory]
    [InlineData("", "{name: p, in: query, required: true}", Classification.Breaking)]
    [InlineData("", "{name: p, in: query}", Classification.NonBreaking)]
    [InlineData("{name: p, in: query}", "", Classification.PotentiallyBreaking)]
    [InlineData("{name: p, in: query}", "{name: p, in: query, required: true}", Classification.Breaking)]
    [InlineData("{name: p, in: query, schema: {type: string}}", "{name: p, in: query, schema: {type: integer}}", Classification.Breaking)]
    [InlineData("{name: p, in: query, schema: {enum: [x, y]}}", "{name: p, in: query, schema: {enum: [x]}}", Classification.Breaking)]
    public void ParameterChange_FollowsRequestRules(string oldParameter, string newParameter, Classification expected)
    {
        var change = CompareSingle(Endpoint("/a", parameters: oldParameter), Endpoint("/a", parameters: newParameter));

        Assert.Equal((expected, "Parameter p (query)"), (change.Classification, change.Location));
    }

    [Fact]
    public void ParameterMovedFromPathToEndpoint_IsNotAChange()
    {
        const string parameter = "{name: p, in: query, schema: {type: string}}";

        Assert.Empty(ContractComparer.Compare(
            Document(Endpoint("/a") + $"    parameters: [{parameter}]\n"),
            Document(Endpoint("/a", parameters: parameter))));
    }

    [Theory]
    [InlineData("{type: array, items: {type: string}}", "{type: array, items: {type: integer}}", "Response 200: []")]
    [InlineData("{additionalProperties: {type: string}}", "{additionalProperties: {type: integer}}", "Response 200: *")]
    [InlineData("{allOf: [{properties: {a: {type: string}}}]}", "{allOf: [{properties: {a: {type: integer}}}]}", "Response 200: a")]
    public void NestedSchemas_AreCompared(string oldSchema, string newSchema, string expectedLocation)
    {
        var change = CompareSingle(Endpoint("/a", response: oldSchema), Endpoint("/a", response: newSchema));

        Assert.Equal((Classification.Breaking, expectedLocation), (change.Classification, change.Location));
    }

    [Theory]
    [InlineData("{patternProperties: {^x: {type: string}}}", "{patternProperties: {^x: {type: integer}}}", Classification.Breaking)]
    [InlineData("{type: object}", "{type: object, patternProperties: {^x: {type: string}}}", Classification.PotentiallyBreaking)]
    [InlineData("{type: object, patternProperties: {^x: {type: string}}}", "{type: object}", Classification.PotentiallyBreaking)]
    public void PatternProperties_AreCompared(string oldSchema, string newSchema, Classification expected)
    {
        var change = Assert.Single(ContractComparer.Compare(
            Document(Endpoint("/a", response: oldSchema), version: "3.1.0"),
            Document(Endpoint("/a", response: newSchema), version: "3.1.0")));

        Assert.Equal((expected, "Response 200: ^x"), (change.Classification, change.Location));
    }

    [Fact]
    public void SchemaThatRefersToItself_IsComparedOnce()
    {
        var endpoint = Endpoint("/a", response: "{$ref: '#/components/schemas/Node'}");
        string WithNode(string type) =>
            endpoint + $"components: {{schemas: {{Node: {{properties: {{next: {{$ref: '#/components/schemas/Node'}}, a: {{type: {type}}}}}}}}}}}\n";

        var change = CompareSingle(WithNode("string"), WithNode("integer"));

        Assert.Equal("Response 200: a (schema Node)", change.Location);
    }

    [Fact]
    public void SharedSchema_IsReportedAtItsShortestLocation()
    {
        var endpoint = Endpoint("/a", response: "{properties: {first: {properties: {deep: {$ref: '#/components/schemas/S'}}}, second: {$ref: '#/components/schemas/S'}}}");
        string WithSchema(string type) => endpoint + $"components: {{schemas: {{S: {{properties: {{a: {{type: {type}}}}}}}}}}}\n";

        var change = CompareSingle(WithSchema("string"), WithSchema("integer"));

        Assert.Equal("Response 200: second.a (schema S)", change.Location);
    }

    [Fact]
    public void ReferenceToAnotherFile_IsReportedForReview()
    {
        var endpoint = Endpoint("/a", response: "{properties: {a: {$ref: 'other.yaml#/A'}}}");

        var change = CompareSingle(endpoint, endpoint);

        Assert.Equal((Classification.PotentiallyBreaking, "Response 200: a"), (change.Classification, change.Location));
        Assert.Contains("could not be compared", change.Explanation);
    }

    [Theory]
    [InlineData("schemas: {A: {$ref: '#/components/schemas/B'}, B: {$ref: '#/components/schemas/A'}}", "Response 200")]
    [InlineData("schemas: {A: {$ref: '#/components/schemas/A'}}", "Response 200")]
    [InlineData("parameters: {A: {$ref: '#/components/parameters/B'}, B: {$ref: '#/components/parameters/A'}}", "Parameters")]
    [InlineData("requestBodies: {A: {$ref: '#/components/requestBodies/B'}, B: {$ref: '#/components/requestBodies/A'}}", "Request body")]
    [InlineData("responses: {A: {$ref: '#/components/responses/B'}, B: {$ref: '#/components/responses/A'}}", "Response 200")]
    public void ReferencesThatOnlyPointAtEachOther_AreReportedForReview(string components, string expectedLocation)
    {
        var kind = components[..components.IndexOf(':')];
        var reference = $"{{$ref: '#/components/{kind}/A'}}";
        var paths = "  /a:\n    post:\n"
            + (kind == "parameters" ? $"      parameters: [{reference}]\n" : "")
            + (kind == "requestBodies" ? $"      requestBody: {reference}\n" : "")
            + "      responses:\n        '200': "
            + (kind == "responses" ? reference
                : kind == "schemas" ? $"{{description: OK, content: {{application/json: {{schema: {reference}}}}}}}"
                : "{description: OK}")
            + $"\ncomponents: {{{components}}}\n";

        var change = CompareSingle(paths, paths);

        Assert.Equal((Classification.PotentiallyBreaking, expectedLocation), (change.Classification, change.Location));
        Assert.Contains("could not be compared", change.Explanation);
    }

    [Fact]
    public void NullableInOpenApi30And31_IsEquivalent()
    {
        Assert.Empty(ContractComparer.Compare(
            Document(Endpoint("/a", response: "{type: string, nullable: true}")),
            Document(Endpoint("/a", response: "{type: [string, 'null']}"), version: "3.1.0")));
    }

    [Fact]
    public void ResponseRemoved_IsPotentiallyBreaking()
    {
        var change = CompareSingle(Endpoint("/a") + "        '404': {description: Not found}\n", Endpoint("/a"));

        Assert.Equal((Classification.PotentiallyBreaking, "Response 404"), (change.Classification, change.Location));
    }

    [Fact]
    public void SameChangeInSeveralContentTypes_IsReportedOnce()
    {
        static string WithType(string type) =>
            "  /a:\n    get:\n      responses:\n        '200':\n          description: OK\n          content:\n"
            + $"            application/json: {{schema: {{type: {type}}}}}\n"
            + $"            text/json: {{schema: {{type: {type}}}}}\n";

        CompareSingle(WithType("string"), WithType("integer"));
    }

    private static void AssertSchemaChange(string oldSchema, string newSchema, Classification inRequest, Classification inResponse)
    {
        var request = CompareSingle(Endpoint("/a", request: oldSchema), Endpoint("/a", request: newSchema));
        var response = CompareSingle(Endpoint("/a", response: oldSchema), Endpoint("/a", response: newSchema));

        Assert.Equal((inRequest, "Request body: a"), (request.Classification, request.Location));
        Assert.Equal((inResponse, "Response 200: a"), (response.Classification, response.Location));
    }

    private static Change CompareSingle(string oldPaths, string newPaths) =>
        Assert.Single(ContractComparer.Compare(Document(oldPaths), Document(newPaths)));

    private static string Endpoint(
        string path, string method = "post", string parameters = "", string request = EmptyObject, string response = EmptyObject) =>
        $"  {path}:\n"
        + $"    {method}:\n"
        + $"      parameters: [{parameters}]\n"
        + $"      requestBody: {{content: {{application/json: {{schema: {request}}}}}}}\n"
        + "      responses:\n"
        + $"        '200': {{description: OK, content: {{application/json: {{schema: {response}}}}}}}\n";

    private static OpenApiDocument Document(string paths, string version = "3.0.3") =>
        Read($"openapi: {version}\ninfo:\n  title: Test\n  version: '1'\npaths:\n{paths}");

    private static OpenApiDocument ReadSample(string fileName) =>
        Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", fileName)));

    private static OpenApiDocument Read(string text)
    {
        var result = SpecificationReader.Read(text);

        Assert.Empty(result.Errors);
        return result.Document!;
    }
}
