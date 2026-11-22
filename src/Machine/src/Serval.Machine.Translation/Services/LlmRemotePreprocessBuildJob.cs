namespace Serval.Machine.Translation.Services;

public class LlmRemotePreprocessBuildJob(
    [FromKeyedServices(EngineGroup.Translation)] IPlatformService platformService,
    IRepository<TranslationEngine> engines,
    IDataAccessContext dataAccessContext,
    ILogger<LlmRemotePreprocessBuildJob> logger,
    ILanguageTagService languageTagService,
    IBuildJobService<TranslationEngine> buildJobService,
    ISharedFileService sharedFileService,
    IParallelCorpusService parallelCorpusService,
    IBuildDiagnosticService buildDiagnosticService,
    IOptionsMonitor<BuildJobOptions> options
)
    : TranslationPreprocessBuildJob(
        platformService,
        engines,
        dataAccessContext,
        logger,
        buildJobService,
        sharedFileService,
        parallelCorpusService,
        buildDiagnosticService,
        options
    )
{
    private readonly ILanguageTagService _languageTagService = languageTagService;

    protected override BuildJobRunnerType TrainJobRunnerType => BuildJobRunnerType.ClearML;

    protected override async Task DoWorkAsync(
        string engineId,
        string buildId,
        IReadOnlyList<ParallelCorpusContract> data,
        string? buildOptions,
        string? model,
        CancellationToken cancellationToken
    )
    {
        TranslationEngine? engine = await Engines.GetAsync(e => e.EngineId == engineId, cancellationToken);
        if (engine is null)
            throw new OperationCanceledException($"Engine {engineId} does not exist. Build canceled.");

        var sourceCorpora = data.SelectMany(corpus => corpus.SourceCorpora).ToArray();
        var targetCorpora = data.SelectMany(corpus => corpus.TargetCorpora).ToArray();
        string sourceLanguageName = GetLanguageName(sourceCorpora, engine.SourceLanguage);
        string targetLanguageName = GetLanguageName(targetCorpora, engine.TargetLanguage);
        JsonObject options = buildOptions is null ? [] : JsonNode.Parse(buildOptions) as JsonObject ?? [];
        options["source_language_name"] = sourceLanguageName;
        options["target_language_name"] = targetLanguageName;

        await base.DoWorkAsync(engineId, buildId, data, options.ToJsonString(), model, cancellationToken);
    }

    private string GetLanguageName(IEnumerable<MonolingualCorpusContract> corpora, string languageTag)
    {
        foreach (
            MonolingualCorpusContract corpus in corpora.Where(c =>
                string.Equals(c.Language, languageTag, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            foreach (CorpusFileContract file in corpus.Files.Where(f => f.Format == FileFormat.Paratext))
            {
                using System.IO.Compression.ZipArchive archive = System.IO.Compression.ZipFile.OpenRead(file.Location);
                string? projectLanguage = ZipParatextProjectSettingsParser.Parse(archive).Language;
                if (!string.IsNullOrWhiteSpace(projectLanguage))
                    return projectLanguage;
            }
        }

        return _languageTagService.TryGetLanguageName(languageTag, out string? languageName)
            ? languageName
            : languageTag;
    }

    protected override async Task UpdateBuildExecutionData(
        string engineId,
        string buildId,
        PreprocessStats stats,
        string sourceLanguageTag,
        string targetLanguageTag,
        bool isNonPersistedTranslationEngine,
        string modelName,
        IReadOnlyList<ParallelCorpusContract> parallelCorpora,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<DiagnosticContract> diagnostics = GetDiagnostics(
            stats,
            sourceLanguageTag,
            targetLanguageTag,
            sourceLanguageHasNativeSupport: true,
            targetLanguageHasNativeSupport: true,
            isNonPersistedTranslationEngine,
            parallelCorpora
        );

        IReadOnlyList<string> warnings = [.. diagnostics.Select(d => d.Message)];

        int maxDiagnostics = BuildJobOptions.MaxDiagnostics;
        bool diagnosticsTruncated = false;
        if (diagnostics.Count > maxDiagnostics)
        {
            diagnosticsTruncated = true;
            diagnostics = [.. diagnostics.OrderByDescending(d => d.Severity).Take(maxDiagnostics)];
        }

        int maxWarnings = BuildJobOptions.MaxWarnings;
        if (warnings.Count > maxWarnings)
        {
            string tooManyWarningsWarning =
                $"There were {warnings.Count} warnings. Only the first {maxWarnings} are shown.";
            warnings = [tooManyWarningsWarning, .. warnings.Take(maxWarnings)];
        }

        // Log summary of build data
        var buildPreprocessSummary = new JsonObject
        {
            { "Event", "BuildPreprocess" },
            { "EngineId", engineId },
            { "BuildId", buildId },
            { "NumTrainRows", stats.TrainCount[TrainingDataType.Text] },
            { "NumKeyTermRows", stats.TrainCount[TrainingDataType.KeyTerm] },
            { "NumPretranslateRows", stats.InferenceCount },
            { "EngineSourceLanguageTag", sourceLanguageTag },
            { "EngineTargetLanguageTag", targetLanguageTag },
            { "SourceLanguageResolved", sourceLanguageTag },
            { "TargetLanguageResolved", targetLanguageTag },
            { "Warnings", new JsonArray([.. warnings.Select(w => JsonValue.Create(w))]) },
        };
        Logger.LogInformation("{summary}", buildPreprocessSummary.ToJsonString());
        var executionData = new BuildExecutionData
        {
            TrainCount = stats.TrainCount[TrainingDataType.Text],
            KeyTermCount = stats.TrainCount[TrainingDataType.KeyTerm],
            InferenceCount = stats.InferenceCount,
            IsTrainFilteredByChapter = stats.IsTrainFilteredByChapter,
            IsInferenceFilteredByChapter = stats.IsInferenceFilteredByChapter,
            TrainVerseCount = stats.TrainVerseCount,
            InferenceVerseCount = stats.InferenceVerseCount,
            Warnings = warnings,
            Diagnostics = diagnostics,
            DiagnosticsTruncated = diagnosticsTruncated,
            EngineSourceLanguageTag = sourceLanguageTag,
            EngineTargetLanguageTag = targetLanguageTag,
            ResolvedSourceLanguage = sourceLanguageTag,
            ResolvedTargetLanguage = targetLanguageTag,
            Usage = new BuildUsageContract(),
        };
        await PlatformService.UpdateBuildExecutionDataAsync(engineId, buildId, executionData, cancellationToken);
    }
}
