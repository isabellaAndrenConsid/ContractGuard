using System.ComponentModel.DataAnnotations;

namespace ContractGuard.Core.Models;

/// <summary>A named API contract and the specification versions uploaded for it.</summary>
public sealed class Contract
{
    public Guid Id { get; init; } = Guid.NewGuid();

    [Required(ErrorMessage = "Enter a name.")]
    [StringLength(100, ErrorMessage = "The name can be at most 100 characters.")]
    public string Name { get; set; } = "";

    [StringLength(500, ErrorMessage = "The description can be at most 500 characters.")]
    public string? Description { get; set; }

    public List<ContractVersion> Versions { get; init; } = [];
}
