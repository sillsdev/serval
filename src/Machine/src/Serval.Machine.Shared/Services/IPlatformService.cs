namespace Serval.Machine.Shared.Services;

public interface IPlatformService
{
    EngineGroup EngineGroup { get; }
    Task IncrementTrainSizeAsync(string engineId, int count = 1, CancellationToken cancellationToken = default);

    Task UpdateBuildStatusAsync(
        string buildId,
        ProgressStatus progressStatus,
        int? queueDepth = null,
        IReadOnlyCollection<BuildPhase>? phases = null,
        DateTime? started = null,
        DateTime? completed = null,
        CancellationToken cancellationToken = default
    );
    Task UpdateBuildStatusAsync(string buildId, int step, CancellationToken cancellationToken = default);
    Task BuildStartedAsync(string buildId, CancellationToken cancellationToken = default);
    Task BuildCompletedAsync(
        string buildId,
        int trainSize,
        double confidence,
        CancellationToken cancellationToken = default
    );
    Task BuildCanceledAsync(string buildId, CancellationToken cancellationToken = default);
    Task BuildFaultedAsync(string buildId, string message, CancellationToken cancellationToken = default);
    Task BuildRestartingAsync(string buildId, CancellationToken cancellationToken = default);

    Task UpdateLlmBuildMetricsAsync(
        string engineId,
        string buildId,
        LlmBuildMetricsContract metrics,
        CancellationToken cancellationToken = default
    );

    Task InsertInferenceResultsAsync(
        string engineId,
        string buildId,
        Stream pretranslationsStream,
        CancellationToken cancellationToken = default
    );

    Task UpdateBuildExecutionDataAsync(
        string engineId,
        string buildId,
        BuildExecutionData executionData,
        CancellationToken cancellationToken = default
    );

    Task UpdateTargetQuoteConventionAsync(
        string engineId,
        string buildId,
        string quoteConvention,
        CancellationToken cancellationToken = default
    );
}
