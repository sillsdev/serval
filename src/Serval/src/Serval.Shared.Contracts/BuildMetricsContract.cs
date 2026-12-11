namespace Serval.Shared.Contracts;

public record LlmUsageMetricsContract
{
    public long? RequestCount { get; init; }
    public long? PromptTokens { get; init; }
    public long? CompletionTokens { get; init; }
    public double? ReportedCostUsd { get; init; }
    public long? UnpricedRequestCount { get; init; }
}

public record BuildMetricsContract
{
    public long? ExampleCorpusSize { get; init; }
    public double? AverageTrainingDataAlignmentScore { get; init; }
    public LlmUsageMetricsContract? Llm { get; init; }
    public LlmUsageMetricsContract? PostEditLlm { get; init; }
}
