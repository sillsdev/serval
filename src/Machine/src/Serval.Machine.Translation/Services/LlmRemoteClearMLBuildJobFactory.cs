namespace Serval.Machine.Translation.Services;

public class LlmRemoteClearMLBuildJobFactory(
    ISharedFileService sharedFileService,
    IRepository<TranslationEngine> engines
) : IClearMLBuildJobFactory
{
    public EngineType EngineType => EngineType.LlmRemote;

    public async Task<string> CreateJobScriptAsync(
        string engineId,
        string buildId,
        string modelType,
        BuildStage stage,
        string? buildOptions = null,
        CancellationToken cancellationToken = default
    )
    {
        if (stage != BuildStage.Train)
            throw new ArgumentException("Unknown build stage.", nameof(stage));

        TranslationEngine? engine = await engines.GetAsync(e => e.EngineId == engineId, cancellationToken);
        if (engine is null)
            throw new InvalidOperationException("The engine does not exist.");

        string sourceLanguageName = engine.SourceLanguage;
        string targetLanguageName = engine.TargetLanguage;
        if (buildOptions is not null)
        {
            JsonObject workerOptions =
                JsonNode.Parse(buildOptions) as JsonObject
                ?? throw new InvalidOperationException("Build options must be a JSON object.");
            sourceLanguageName = (string?)workerOptions["source_language_name"] ?? sourceLanguageName;
            targetLanguageName = (string?)workerOptions["target_language_name"] ?? targetLanguageName;
            bool optionsChanged = workerOptions.Remove("source_language_name");
            optionsChanged |= workerOptions.Remove("target_language_name");
            optionsChanged |= workerOptions.Remove("use_key_terms");
            if (optionsChanged)
                buildOptions = workerOptions.ToJsonString();
        }

        Uri sharedFileUri = sharedFileService.GetBaseUri();
        string baseUri = sharedFileUri.GetComponents(UriComponents.SchemeAndServer, UriFormat.Unescaped);
        string folder = sharedFileUri.GetComponents(UriComponents.Path, UriFormat.Unescaped);
        return "from machine.jobs.build_remote_llm_engine import run\n"
            + "args = {\n"
            + $"    'model_type': {JsonSerializer.Serialize(modelType)},\n"
            + $"    'engine_id': {JsonSerializer.Serialize(engineId)},\n"
            + $"    'build_id': {JsonSerializer.Serialize(buildId)},\n"
            + $"    'src_lang': {JsonSerializer.Serialize(engine.SourceLanguage)},\n"
            + $"    'trg_lang': {JsonSerializer.Serialize(engine.TargetLanguage)},\n"
            + $"    'src_lang_name': {JsonSerializer.Serialize(sourceLanguageName)},\n"
            + $"    'trg_lang_name': {JsonSerializer.Serialize(targetLanguageName)},\n"
            + $"    'shared_file_uri': {JsonSerializer.Serialize(baseUri)},\n"
            + $"    'shared_file_folder': {JsonSerializer.Serialize(folder)},\n"
            + (
                buildOptions is not null
                    ? $"    'build_options': '{Convert.ToBase64String(Encoding.UTF8.GetBytes(buildOptions))}',\n"
                    : ""
            )
            + "    'clearml': True\n"
            + "}\n"
            + "run(args)\n";
    }
}
