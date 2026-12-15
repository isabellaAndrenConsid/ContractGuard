using System.Net;
using System.Net.Sockets;

namespace ContractGuard.Core.Tests;

public class SpecificationReaderTests
{
    [Theory]
    [InlineData("original-api.json")]
    [InlineData("original-api.yaml")]
    public void Read_ValidSpecification_ReturnsDocument(string fileName)
    {
        var result = SpecificationReader.Read(ReadSample(fileName));

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Document);
        Assert.Equal("Order API", result.Document.Info.Title);
        Assert.Equal(["/orders", "/orders/{orderId}"], result.Document.Paths.Keys);
    }

    [Theory]
    [InlineData("3.1.0")]
    [InlineData("3.2.0")]
    public void Read_NewerOpenApi3Version_ReturnsDocument(string version)
    {
        var result = SpecificationReader.Read(MinimalSpecification(version));

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Document);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n")]
    public void Read_EmptyFile_ReturnsError(string text)
    {
        AssertFailure(SpecificationReader.Read(text), "The file is empty.");
    }

    [Theory]
    [InlineData("{ \"openapi\": ")]
    [InlineData("openapi: 3.0.3\n  info: [x\n")]
    [InlineData("[1]")]
    [InlineData("{ \"name\": \"not a specification\" }")]
    public void Read_InvalidContent_ReturnsError(string text)
    {
        AssertFailure(SpecificationReader.Read(text), "The file could not be read as an OpenAPI specification.");
    }

    [Theory]
    [InlineData("just some text")]
    [InlineData("openapi: 4.0.0\ninfo:\n  title: Test\n  version: '1'\npaths: {}\n")]
    public void Read_UnsupportedVersion_ReturnsError(string text)
    {
        AssertFailure(SpecificationReader.Read(text), "The file is not a supported OpenAPI 3.x specification.");
    }

    [Fact]
    public void Read_Swagger2_ReturnsError()
    {
        const string text = "swagger: '2.0'\ninfo:\n  title: Test\n  version: '1'\npaths: {}\n";

        AssertFailure(SpecificationReader.Read(text), "Swagger 2.0 is not supported. Use an OpenAPI 3.x specification.");
    }

    [Fact]
    public void Read_MissingRequiredField_ReturnsErrorWithLocation()
    {
        var result = SpecificationReader.Read("openapi: 3.0.3\ninfo:\n  version: '1'\npaths: {}\n");

        Assert.Null(result.Document);
        Assert.Contains("#/info/title", Assert.Single(result.Errors));
    }

    [Fact]
    public void Read_ExternalReference_DoesNotContactServer()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var port = ((IPEndPoint)server.LocalEndpoint).Port;

        var result = SpecificationReader.Read(MinimalSpecification("3.0.3") + $$"""
            components:
              schemas:
                Order:
                  type: object
                  properties:
                    customer:
                      $ref: 'http://127.0.0.1:{{port}}/customer.yaml#/Customer'
            """);

        Assert.NotNull(result.Document);
        Assert.False(server.Pending());
    }

    private static void AssertFailure(SpecificationResult result, string expectedFirstError)
    {
        Assert.Null(result.Document);
        Assert.Equal(expectedFirstError, result.Errors[0]);
    }

    private static string MinimalSpecification(string version) =>
        $"openapi: {version}\ninfo:\n  title: Test\n  version: '1'\npaths: {{}}\n";

    private static string ReadSample(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", fileName));
}
