namespace ContractGuard.Core.Models;

/// <summary>One uploaded OpenAPI specification.</summary>
public sealed class ContractVersion
{
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>The version number stated in the specification.</summary>
    public required string Number { get; init; }

    public required string FileName { get; init; }

    public DateTimeOffset UploadedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>The original file text, so saved data does not depend on the OpenAPI library.</summary>
    public required string SpecificationText { get; init; }
}
