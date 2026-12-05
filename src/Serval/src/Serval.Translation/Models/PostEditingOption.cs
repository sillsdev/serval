namespace Serval.Translation.Models;

public record PostEditingOption
{
    public required string Type { get; init; }
    public string? Model { get; init; }
}
