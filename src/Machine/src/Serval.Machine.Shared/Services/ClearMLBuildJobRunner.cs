namespace Serval.Machine.Shared.Services;

public class ClearMLBuildJobRunner<TEngine>(
    IClearMLService clearMLService,
    IEnumerable<IClearMLBuildJobFactory> buildJobFactories,
    IOptionsMonitor<BuildJobOptions> options
) : IBuildJobRunner<TEngine>
    where TEngine : ITrainingEngine
{
    private readonly IClearMLService _clearMLService = clearMLService;
    private readonly Dictionary<EngineType, IClearMLBuildJobFactory> _buildJobFactories =
        buildJobFactories.ToDictionary(f => f.EngineType);

    private readonly Dictionary<EngineType, ClearMLBuildQueue> _options = options.CurrentValue.ClearML.ToDictionary(o =>
        o.EngineType
    );
    private readonly string _openRouterApiKey = options.CurrentValue.OpenRouterApiKey;

    public BuildJobRunnerType Type => BuildJobRunnerType.ClearML;

    public async Task CreateEngineAsync(
        string engineId,
        string? name = null,
        CancellationToken cancellationToken = default
    )
    {
        await _clearMLService.CreateProjectAsync(engineId, name, cancellationToken);
    }

    public async Task DeleteEngineAsync(string engineId, CancellationToken cancellationToken = default)
    {
        string? projectId = await _clearMLService.GetProjectIdAsync(engineId, cancellationToken);
        if (projectId is not null)
            await _clearMLService.DeleteProjectAsync(projectId, cancellationToken);
    }

    public async Task<(string JobId, string? JobData)> CreateJobAsync(
        EngineType engineType,
        string engineId,
        string buildId,
        BuildStage stage,
        object? data = null,
        string? buildOptions = null,
        CancellationToken cancellationToken = default
    )
    {
        string? projectId = await _clearMLService.GetProjectIdAsync(engineId, cancellationToken);
        projectId ??= await _clearMLService.CreateProjectAsync(engineId, cancellationToken: cancellationToken);

        ClearMLTask? task = await _clearMLService.GetTaskByNameAsync(buildId, cancellationToken);
        if (task is not null)
            return (task.Id, null);

        IClearMLBuildJobFactory buildJobFactory = _buildJobFactories[engineType];
        string script = await buildJobFactory.CreateJobScriptAsync(
            engineId,
            buildId,
            _options[engineType].ModelType,
            stage,
            buildOptions,
            cancellationToken
        );
        bool usesOpenRouter = engineType == EngineType.LlmRemote || HasPostEditModel(buildOptions);
        string? openRouterApiKey = usesOpenRouter ? _openRouterApiKey : null;
        string jobId = await _clearMLService.CreateTaskAsync(
            buildId,
            projectId,
            script,
            _options[engineType].DockerImage,
            string.IsNullOrWhiteSpace(openRouterApiKey)
                ? null
                : new Dictionary<string, string> { ["OPENROUTER_API_KEY"] = openRouterApiKey },
            cancellationToken
        );
        return (jobId, null);
    }

    private static bool HasPostEditModel(string? buildOptions)
    {
        if (string.IsNullOrWhiteSpace(buildOptions))
            return false;

        try
        {
            return JsonNode.Parse(buildOptions) is JsonObject options
                && options["post_edit_model"] is JsonValue modelValue
                && modelValue.TryGetValue(out string? model)
                && !string.IsNullOrWhiteSpace(model);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public Task<bool> DeleteJobAsync(string jobId, CancellationToken cancellationToken = default)
    {
        return _clearMLService.DeleteTaskAsync(jobId, cancellationToken);
    }

    public Task<bool> EnqueueJobAsync(
        string jobId,
        EngineType engineType,
        CancellationToken cancellationToken = default
    )
    {
        return _clearMLService.EnqueueTaskAsync(jobId, _options[engineType].Queue, cancellationToken);
    }

    public Task<bool> StopJobAsync(string jobId, CancellationToken cancellationToken = default)
    {
        return _clearMLService.StopTaskAsync(jobId, cancellationToken);
    }
}
