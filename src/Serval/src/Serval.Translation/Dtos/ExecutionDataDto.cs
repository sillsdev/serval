namespace Serval.Translation.Dtos;

public record ExecutionDataDto
{
    public int TrainCount { get; init; }
    public int TrainKeyTermCount { get; init; }
    public int PretranslateCount { get; init; }
    public bool? IsTrainFilteredByChapter { get; init; }
    public bool? IsPretranslateFilteredByChapter { get; init; }
    public IReadOnlyDictionary<string, Dictionary<string, int>>? TrainVerseCount { get; init; }
    public IReadOnlyDictionary<string, Dictionary<string, int>>? PretranslateVerseCount { get; init; }

    [Obsolete]
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public IReadOnlyList<DiagnosticDto>? Diagnostics { get; init; }
    public bool? DiagnosticsTruncated { get; init; }
    public string? EngineSourceLanguageTag { get; init; }
    public string? EngineTargetLanguageTag { get; init; }
    public string? ResolvedSourceLanguage { get; init; }
    public string? ResolvedTargetLanguage { get; init; }
    public double? AveragePretranslationConfidence { get; init; }
    public double? AverageAlignmentScore { get; init; }
    public double? AverageTrainingDataAlignmentScore { get; init; }
    public BuildUsageDto? Usage { get; init; }
}
