using Microsoft.OpenApi;
using Microsoft.OpenApi.Reader;

namespace ContractGuard.Core;

/// <summary>Holds either a valid document or the errors that explain why there is none.</summary>
public sealed record SpecificationResult(OpenApiDocument? Document, IReadOnlyList<string> Errors);

/// <summary>Reads the text of an OpenAPI 3.x specification in JSON or YAML format.</summary>
public static class SpecificationReader
{
    public static SpecificationResult Read(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Failure("The file is empty.");
        }

        try
        {
            return ToResult(OpenApiDocument.Parse(text, settings: CreateSettings()));
        }
        catch (OpenApiUnsupportedSpecVersionException)
        {
            // The library's message can contain the whole file, so it is not shown.
            return Failure("The file is not a supported OpenAPI 3.x specification.");
        }
        catch (Exception exception)
        {
            // Uploaded files are untrusted: unexpected content must not crash the app.
            return Failure($"The file could not be read: {exception.Message}");
        }
    }

    private static OpenApiReaderSettings CreateSettings()
    {
        // Contract data must stay in the browser, so external references are never fetched.
        var settings = new OpenApiReaderSettings { LoadExternalRefs = false };
        settings.AddYamlReader();
        return settings;
    }

    private static SpecificationResult ToResult(ReadResult result)
    {
        var errors = result.Diagnostic?.Errors ?? [];

        if (result.Document is null)
        {
            return Failure(["The file could not be read as an OpenAPI specification.", .. errors.Select(error => error.Message)]);
        }

        if (result.Diagnostic?.SpecificationVersion == OpenApiSpecVersion.OpenApi2_0)
        {
            return Failure("Swagger 2.0 is not supported. Use an OpenAPI 3.x specification.");
        }

        return errors.Count > 0
            ? Failure([.. errors.Select(Describe)])
            : new SpecificationResult(result.Document, []);
    }

    private static string Describe(OpenApiError error) =>
        string.IsNullOrEmpty(error.Pointer) ? error.Message : $"{error.Message} (at {error.Pointer})";

    private static SpecificationResult Failure(params string[] errors) => new(null, errors);
}
