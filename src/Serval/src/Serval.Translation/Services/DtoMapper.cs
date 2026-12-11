namespace Serval.Translation.Services;

#pragma warning disable CS0612 // Type or member is obsolete

public class DtoMapper(IUrlService urlService)
{
    private readonly IUrlService _urlService = urlService;

    public TranslationEngineDto Map(Engine source, IEnumerable<Build> builds)
    {
        List<BuildUsage> usage = builds.Select(build => build.ExecutionData?.Usage).OfType<BuildUsage>().ToList();
        return new()
        {
            Id = source.Id,
            Url = _urlService.GetUrl(Endpoints.GetTranslationEngine, new { id = source.Id }),
            Name = source.Name,
            SourceLanguage = source.SourceLanguage,
            TargetLanguage = source.TargetLanguage,
            Type = source.Type.ToKebabCase(),
            IsModelPersisted = source.IsModelPersisted,
            IsBuilding = source.IsBuilding,
            ModelRevision = source.ModelRevision,
            Confidence = Math.Round(source.Confidence, 8),
            CorpusSize = source.CorpusSize,
            DateCreated = source.DateCreated,
            Usage =
                usage.Count == 0
                    ? null
                    : new BuildUsageDto
                    {
                        TotalCostCredits = usage.Sum(item => item.TotalCostCredits),
                        TotalInputTokens = usage.Sum(item => item.TotalInputTokens),
                        TotalOutputTokens = usage.Sum(item => item.TotalOutputTokens),
                    },
        };
    }

    public TranslationBuildDto Map(Build source)
    {
        string targetQuoteConvention = source.TargetQuoteConvention ?? "";

        return new()
        {
            Id = source.Id,
            Url = _urlService.GetUrl(Endpoints.GetTranslationBuild, new { id = source.EngineRef, buildId = source.Id }),
            Revision = source.Revision,
            Name = source.Name,
            Engine = new ResourceLinkDto
            {
                Id = source.EngineRef,
                Url = _urlService.GetUrl(Endpoints.GetTranslationEngine, new { id = source.EngineRef }),
            },
            TrainOn = source.TrainOn?.Select(s => Map(source.EngineRef, s)).ToList(),
            Pretranslate = source.Pretranslate?.Select(s => Map(source.EngineRef, s)).ToList(),
            Step = source.Step,
            Progress = source.Progress,
            Message = source.Message,
            QueueDepth = source.QueueDepth,
            State = source.State,
            DateCreated = source.DateCreated,
            DateStarted = source.DateStarted,
            DateCompleted = source.DateCompleted,
            DateFinished = source.DateFinished,
            Options = source.Options,
            Model = source.Model,
            DeploymentVersion = source.DeploymentVersion,
            ExecutionData = Map(source.ExecutionData),
            Phases = source.Phases?.Select(Map).ToList(),
            TargetQuoteConvention = targetQuoteConvention,
            CanDenormalizeQuotes = targetQuoteConvention != "",
            EngineType = source.EngineType?.ToKebabCase(),
            PostEditingOptions = source.PostEditingOptions?.Select(Map).ToList(),
        };
    }

    public TranslationCorpusDto Map(string engineId, Corpus source)
    {
        return new TranslationCorpusDto
        {
            Id = source.Id,
            Url = _urlService.GetUrl(Endpoints.GetTranslationCorpus, new { id = engineId, corpusId = source.Id }),
            Engine = new ResourceLinkDto
            {
                Id = engineId,
                Url = _urlService.GetUrl(Endpoints.GetTranslationEngine, new { id = engineId }),
            },
            Name = source.Name,
            SourceLanguage = source.SourceLanguage,
            TargetLanguage = source.TargetLanguage,
            SourceFiles = source.SourceFiles.Select(Map).ToList(),
            TargetFiles = source.TargetFiles.Select(Map).ToList(),
        };
    }

    public TranslationParallelCorpusDto Map(string engineId, ParallelCorpus source)
    {
        return new TranslationParallelCorpusDto
        {
            Id = source.Id,
            Url = _urlService.GetUrl(Endpoints.GetCorpus, new { id = engineId, corpusId = source.Id }),
            Engine = new ResourceLinkDto
            {
                Id = engineId,
                Url = _urlService.GetUrl(Endpoints.GetTranslationEngine, new { id = engineId }),
            },
            SourceCorpora = source
                .SourceCorpora.Select(c => new ResourceLinkDto
                {
                    Id = c.Id,
                    Url = _urlService.GetUrl(Endpoints.GetCorpus, new { Id = c.Id }),
                })
                .ToList(),
            TargetCorpora = source
                .TargetCorpora.Select(c => new ResourceLinkDto
                {
                    Id = c.Id,
                    Url = _urlService.GetUrl(Endpoints.GetCorpus, new { Id = c.Id }),
                })
                .ToList(),
        };
    }

    public TranslationCorpusFileDto Map(CorpusFile source)
    {
        return new TranslationCorpusFileDto
        {
            File = new ResourceLinkDto
            {
                Id = source.Id,
                Url = _urlService.GetUrl(Endpoints.GetDataFile, new { id = source.Id }),
            },
            TextId = source.TextId,
        };
    }

    public static PretranslationDto Map(Pretranslation source, bool usePostEditedTranslation = false)
    {
        return new PretranslationDto
        {
            TextId = source.TextId,
            SourceRefs = source.SourceRefs ?? [],
            TargetRefs = source.TargetRefs ?? [],
            Translation =
                usePostEditedTranslation && !string.IsNullOrEmpty(source.PostEditedTranslation)
                    ? source.PostEditedTranslation
                    : source.Translation,
            Confidence = source.Confidence ?? -1.0,
        };
    }

    internal static bool UsesPostEdit(Build? build) =>
        build?.PostEditingOptions?.Any(option => option.Type == "general-review") == true
        || (
            build?.Options?.TryGetValue("post_edit_model", out object? model) == true && model is string { Length: > 0 }
        );

    private PretranslateCorpusDto Map(string engineId, PretranslateCorpus source) =>
        new()
        {
            Corpus =
                source.CorpusRef != null
                    ? new ResourceLinkDto
                    {
                        Id = source.CorpusRef,
                        Url = _urlService.GetUrl(
                            Endpoints.GetTranslationCorpus,
                            new { id = engineId, corpusId = source.CorpusRef }
                        ),
                    }
                    : null,
            TextIds = source.TextIds,
            ScriptureRange = source.ScriptureRange,
            ParallelCorpus =
                source.ParallelCorpusRef != null
                    ? new ResourceLinkDto
                    {
                        Id = source.ParallelCorpusRef,
                        Url = _urlService.GetUrl(
                            Endpoints.GetParallelTranslationCorpus,
                            new { id = engineId, parallelCorpusId = source.ParallelCorpusRef }
                        ),
                    }
                    : null,
            SourceFilters = source.SourceFilters?.Select(Map).ToList(),
        };

    private TrainingCorpusDto Map(string engineId, TrainingCorpus source) =>
        new()
        {
            Corpus =
                source.CorpusRef != null
                    ? new ResourceLinkDto
                    {
                        Id = source.CorpusRef,
                        Url = _urlService.GetUrl(
                            Endpoints.GetTranslationCorpus,
                            new { id = engineId, corpusId = source.CorpusRef }
                        ),
                    }
                    : null,
            TextIds = source.TextIds,
            ScriptureRange = source.ScriptureRange,
            ParallelCorpus =
                source.ParallelCorpusRef != null
                    ? new ResourceLinkDto
                    {
                        Id = source.ParallelCorpusRef,
                        Url = _urlService.GetUrl(
                            Endpoints.GetParallelTranslationCorpus,
                            new { id = engineId, parallelCorpusId = source.ParallelCorpusRef }
                        ),
                    }
                    : null,
            SourceFilters = source.SourceFilters?.Select(Map).ToList(),
            TargetFilters = source.TargetFilters?.Select(Map).ToList(),
        };

    private ParallelCorpusFilterDto Map(ParallelCorpusFilter source) =>
        new()
        {
            Corpus = new ResourceLinkDto
            {
                Id = source.CorpusRef,
                Url = _urlService.GetUrl(Endpoints.GetCorpus, new { id = source.CorpusRef }),
            },
            TextIds = source.TextIds,
            ScriptureRange = source.ScriptureRange,
        };

    private static PhaseDto Map(Phase source) =>
        new()
        {
            Stage = source.Stage,
            Step = source.Step,
            StepCount = source.StepCount,
            Started = source.Started,
        };

    private static ExecutionDataDto Map(ExecutionData source) =>
        new()
        {
            TrainCount = source.TrainCount ?? 0,
            TrainKeyTermCount = source.TrainKeyTermCount ?? 0,
            PretranslateCount = source.PretranslateCount ?? 0,
            PretranslateVerseCount = source.PretranslateVerseCount,
            TrainVerseCount = source.TrainVerseCount,
            IsPretranslateFilteredByChapter = source.IsPretranslateFilteredByChapter ?? false,
            IsTrainFilteredByChapter = source.IsTrainFilteredByChapter ?? false,
            Warnings = source.Warnings ?? [],
            Diagnostics = source.Diagnostics?.Select(Map).ToList() ?? [],
            DiagnosticsTruncated = source.DiagnosticsTruncated,
            EngineSourceLanguageTag = source.EngineSourceLanguageTag,
            EngineTargetLanguageTag = source.EngineTargetLanguageTag,
            ResolvedSourceLanguage = source.ResolvedSourceLanguage,
            ResolvedTargetLanguage = source.ResolvedTargetLanguage,
            AveragePretranslationConfidence = source.AveragePretranslationConfidence,
            AverageAlignmentScore = source.AverageAlignmentScore,
            AverageTrainingDataAlignmentScore = source.AverageTrainingDataAlignmentScore,
            Usage = Map(source.Usage),
        };

    private static DiagnosticDto Map(Diagnostic source)
    {
        return new DiagnosticDto
        {
            Code = source.Code,
            Category = source.Category,
            Message = source.Message,
            Severity = (Shared.Dtos.DiagnosticSeverity)source.Severity,
            Data = source.Data,
        };
    }

    private static PostEditingOptionDto Map(PostEditingOption source) =>
        new() { Type = source.Type, Model = source.Model };

    private static BuildUsageDto? Map(BuildUsage? source) =>
        source == null
            ? null
            : new()
            {
                TotalCostCredits = source.TotalCostCredits,
                TotalInputTokens = source.TotalInputTokens,
                TotalOutputTokens = source.TotalOutputTokens,
            };
}

#pragma warning restore CS0612 // Type or member is obsolete
