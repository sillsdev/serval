namespace Serval.Translation.Dtos;

public record PostEditingOptionDto
{
    public required string Type { get; init; }
    public string? Model { get; init; }
}
