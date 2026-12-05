namespace Serval.Translation.Models;

public record Build : IOwnedEntity
{
    public string Id { get; set; } = "";
    public int Revision { get; set; } = 1;
    public string? Name { get; init; }
    public required string EngineRef { get; init; }
    public required string Owner { get; init; }
    public IReadOnlyList<TrainingCorpus>? TrainOn { get; init; }
    public IReadOnlyList<PretranslateCorpus>? Pretranslate { get; init; }
    public int Step { get; init; }
    public double? Progress { get; init; }
    public string? Message { get; init; }
    public int? QueueDepth { get; init; }
    public JobState State { get; init; } = JobState.Pending;
    public DateTime? DateFinished { get; init; }
    public IReadOnlyDictionary<string, object>? Options { get; init; }
    public string? Model { get; init; }
    public string? DeploymentVersion { get; init; }
    public ExecutionData ExecutionData { get; init; } = new ExecutionData();
    public DateTime? DateCreated { get; set; }
    public DateTime? DateStarted { get; set; }
    public DateTime? DateCompleted { get; set; }
    public IReadOnlyList<Phase>? Phases { get; init; }
    public string? TargetQuoteConvention { get; init; }
    public string? EngineType { get; init; }
    public IReadOnlyList<PostEditingOption>? PostEditingOptions { get; init; }
}
