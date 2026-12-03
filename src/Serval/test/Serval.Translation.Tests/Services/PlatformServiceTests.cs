namespace Serval.Translation.Services;

[TestFixture]
public class PlatformServiceTests
{
    [Test]
    public async Task UpdateLlmBuildMetrics_StoresTotalsInUsage()
    {
        var env = new TestEnvironment();
        await env.Builds.InsertAsync(
            new Build
            {
                Id = "b0",
                EngineRef = "e0",
                Owner = "owner1",
                ExecutionData = new()
                {
                    TrainCount = 42,
                    Warnings = ["existing"],
                    Usage = new() { TotalCostCredits = 7 },
                },
            }
        );
        var metrics = new Serval.Shared.Contracts.LlmBuildMetricsContract
        {
            ExampleCorpusSize = 12,
            Llm = new()
            {
                RequestCount = 3,
                PromptTokens = 100,
                CompletionTokens = 40,
                ReportedCostUsd = 0.01,
            },
            PostEditLlm = new()
            {
                RequestCount = 1,
                PromptTokens = 20,
                CompletionTokens = 10,
                ReportedCostUsd = 0.02,
            },
        };

        await env.PlatformService.UpdateLlmBuildMetricsAsync("wrong-engine", "b0", metrics);
        Assert.That(env.Builds.Get("b0").ExecutionData.Usage!.TotalCostCredits, Is.EqualTo(7));
        await env.PlatformService.UpdateLlmBuildMetricsAsync("e0", "b0", metrics);
        await env.PlatformService.UpdateLlmBuildMetricsAsync("e0", "b0", metrics);

        Build build = env.Builds.Get("b0");
        Assert.That(build.ExecutionData.TrainCount, Is.EqualTo(42));
        Assert.That(build.ExecutionData.Warnings, Is.EqualTo(new[] { "existing" }));
        Assert.That(build.ExecutionData.Usage!.TotalCostCredits, Is.EqualTo(0.03m));
        Assert.That(build.ExecutionData.Usage.TotalInputTokens, Is.EqualTo(120));
        Assert.That(build.ExecutionData.Usage.TotalOutputTokens, Is.EqualTo(50));
        var dto = new DtoMapper(Substitute.For<IUrlService>()).Map(build);
        Assert.That(dto.ExecutionData.Usage!.TotalCostCredits, Is.EqualTo(0.03m));
        Assert.That(dto.ExecutionData.Usage.TotalInputTokens, Is.EqualTo(120));
        Assert.That(dto.ExecutionData.Usage.TotalOutputTokens, Is.EqualTo(50));
    }

    [Test]
    public async Task UpdateLlmBuildMetrics_ReplacesUsageWithLatestPartialSnapshot()
    {
        var env = new TestEnvironment();
        await env.Builds.InsertAsync(
            new Build
            {
                Id = "b0",
                EngineRef = "e0",
                Owner = "owner1",
            }
        );
        await env.PlatformService.UpdateLlmBuildMetricsAsync(
            "e0",
            "b0",
            new()
            {
                Llm = new()
                {
                    PromptTokens = 100,
                    CompletionTokens = 30,
                    ReportedCostUsd = 0.1,
                },
            }
        );
        await env.PlatformService.UpdateLlmBuildMetricsAsync(
            "e0",
            "b0",
            new()
            {
                PostEditLlm = new()
                {
                    PromptTokens = 20,
                    ReportedCostUsd = 0.02,
                    UnpricedRequestCount = 1,
                },
            }
        );

        BuildUsage usage = env.Builds.Get("b0").ExecutionData.Usage!;
        Assert.That(usage.TotalCostCredits, Is.EqualTo(0.02m));
        Assert.That(usage.TotalInputTokens, Is.EqualTo(20));
        Assert.That(usage.TotalOutputTokens, Is.Zero);
    }

    [Test]
    public async Task UpdateLlmBuildMetrics_WithoutUsagePreservesExistingUsage()
    {
        var env = new TestEnvironment();
        await env.Builds.InsertAsync(
            new Build
            {
                Id = "b0",
                EngineRef = "e0",
                Owner = "owner1",
                ExecutionData = new()
                {
                    Usage = new() { TotalCostCredits = 7, TotalInputTokens = 4 },
                },
            }
        );

        await env.PlatformService.UpdateLlmBuildMetricsAsync("e0", "b0", new() { ExampleCorpusSize = 12 });

        BuildUsage usage = env.Builds.Get("b0").ExecutionData.Usage!;
        Assert.That(usage.TotalCostCredits, Is.EqualTo(7));
        Assert.That(usage.TotalInputTokens, Is.EqualTo(4));
    }

    [TestCase("model", "edited", "edited")]
    [TestCase("model", "", "test")]
    [TestCase("model", null, "test")]
    [TestCase("", "edited", "test")]
    [TestCase(null, "edited", "test")]
    public async Task InsertPretranslationsAsync_PostEditOption(
        string? postEditModel,
        string? postEditedTranslation,
        string expectedTranslation
    )
    {
        var env = new TestEnvironment();
        await env.Engines.InsertAsync(
            new Engine
            {
                Id = "e0",
                Owner = "owner1",
                Type = "nmt",
                SourceLanguage = "en",
                TargetLanguage = "es",
                Corpora = [],
            }
        );
        await env.Builds.InsertAsync(
            new Build
            {
                Id = "b0",
                EngineRef = "e0",
                Owner = "owner1",
                Options = postEditModel is null
                    ? null
                    : new Dictionary<string, object> { ["post_edit_model"] = postEditModel },
            }
        );

        await env.PlatformService.InsertPretranslationsAsync("e0", "b0", GetTestPretranslations(postEditedTranslation));

        Pretranslation pretranslation = (await env.Pretranslations.GetAllAsync(_ => true)).Single();
        Assert.That(pretranslation.Translation, Is.EqualTo(expectedTranslation));
        Assert.That(pretranslation.DraftTranslation, Is.EqualTo("test"));
        Assert.That(pretranslation.PostEditedTranslation, Is.EqualTo(postEditedTranslation));
        Assert.That(DtoMapper.Map(pretranslation).Translation, Is.EqualTo(expectedTranslation));
    }

    [Test]
    public async Task TestBuildStateTransitionsAsync()
    {
        var env = new TestEnvironment();
        await env.Engines.InsertAsync(
            new Engine()
            {
                Id = "e0",
                Owner = "owner1",
                Type = "nmt",
                SourceLanguage = "en",
                TargetLanguage = "es",
                Corpora = [],
            }
        );
        await env.Builds.InsertAsync(
            new Build()
            {
                Id = "b0",
                EngineRef = "e0",
                Owner = "owner1",
            }
        );
        await env.PlatformService.BuildStartedAsync("b0");
        Assert.That(env.Builds.Get("b0").State, Is.EqualTo(JobState.Active));
        Assert.That(env.Engines.Get("e0").IsBuilding, Is.True);

        await env.PlatformService.BuildCanceledAsync("b0");
        Assert.That(env.Builds.Get("b0").State, Is.EqualTo(JobState.Canceled));
        Assert.That(env.Engines.Get("e0").IsBuilding, Is.False);

        await env.PlatformService.BuildRestartingAsync("b0");
        Assert.That(env.Builds.Get("b0").State, Is.EqualTo(JobState.Pending));
        Assert.That(env.Engines.Get("e0").IsBuilding, Is.False);

        Assert.That(env.Pretranslations.Count(p => p.DeletedAt == null), Is.Zero);
        await env.PlatformService.InsertPretranslationsAsync("e0", "b0", GetTestPretranslations());
        Assert.That(env.Pretranslations.Count(p => p.DeletedAt == null), Is.EqualTo(1));

        await env.PlatformService.BuildFaultedAsync("b0", "");
        Assert.That(env.Pretranslations.Count(p => p.DeletedAt == null), Is.Zero);
        Assert.That(env.Builds.Get("b0").State, Is.EqualTo(JobState.Faulted));
        Assert.That(env.Engines.Get("e0").IsBuilding, Is.False);

        await env.PlatformService.BuildRestartingAsync("b0");
        await env.PlatformService.InsertPretranslationsAsync("e0", "b0", GetTestPretranslations());
        Assert.That(env.Pretranslations.Count(p => p.DeletedAt == null), Is.EqualTo(1));
        await env.PlatformService.BuildCompletedAsync("b0", 0, 0.0);
        Assert.That(env.Pretranslations.Count(p => p.DeletedAt == null), Is.EqualTo(1));

        await env.PlatformService.BuildStartedAsync("b0");
        await env.PlatformService.InsertPretranslationsAsync("e0", "b0", GetTestPretranslations());
        await env.PlatformService.BuildCompletedAsync("b0", 0, 0.0);
        Assert.That(env.Pretranslations.Count(p => p.DeletedAt == null), Is.EqualTo(1));
        ExecutionData? executionData = (await env.Builds.GetAsync(b => b.Id == "b0"))?.ExecutionData;
        Assert.That(executionData?.AveragePretranslationConfidence, Is.Null);
        Assert.That(executionData?.AverageAlignmentScore, Is.Null);

        await env.PlatformService.BuildStartedAsync("b0");
        await env.PlatformService.InsertPretranslationsAsync(
            "e0",
            "b0",
            AsyncEnumerable.Empty<PretranslationContract>()
        );
        await env.PlatformService.BuildCompletedAsync("b0", 0, 0.0);
        Assert.That(env.Pretranslations.Count(p => p.DeletedAt == null), Is.Zero);
        executionData = (await env.Builds.GetAsync(b => b.Id == "b0"))?.ExecutionData;
        Assert.That(executionData?.AveragePretranslationConfidence, Is.Null);
        Assert.That(executionData?.AverageAlignmentScore, Is.Null);
    }

    [Test]
    public async Task BuildCompletedAsync_AveragePretranslationConfidenceAndAlignmentScore()
    {
        var env = new TestEnvironment();
        await env.Engines.InsertAsync(
            new Engine()
            {
                Id = "e0",
                Owner = "owner1",
                Type = "nmt",
                SourceLanguage = "en",
                TargetLanguage = "es",
                Corpora = [],
            }
        );
        await env.Builds.InsertAsync(
            new Build()
            {
                Id = "b0",
                EngineRef = "e0",
                Owner = "owner1",
                Model = "nllb",
            }
        );

        await env.PlatformService.BuildStartedAsync("b0");
        await env.PlatformService.InsertPretranslationsAsync(
            "e0",
            "b0",
            GetTestScripturePretranslations(
                [0.25, 0.49, 0.25, 0.125],
                [
                    [
                        new AlignedWordPairContract
                        {
                            SourceIndex = 0,
                            TargetIndex = 0,
                            Score = 0.25,
                        },
                        new AlignedWordPairContract
                        {
                            SourceIndex = 1,
                            TargetIndex = 1,
                            Score = 0.75,
                        },
                    ],
                    [
                        new AlignedWordPairContract
                        {
                            SourceIndex = 0,
                            TargetIndex = 0,
                            Score = 1.0,
                        },
                    ],
                    [
                        new AlignedWordPairContract
                        {
                            SourceIndex = 0,
                            TargetIndex = 0,
                            Score = 1.0,
                        },
                    ],
                    [
                        new AlignedWordPairContract
                        {
                            SourceIndex = 0,
                            TargetIndex = 0,
                            Score = 0.5,
                        },
                    ],
                ]
            )
        );
        await env.PlatformService.BuildCompletedAsync("b0", 0, 0.0);
        ExecutionData? executionData = (await env.Builds.GetAsync(b => b.Id == "b0"))?.ExecutionData;
        Assert.That(executionData, Is.Not.Null);
        Assert.That(executionData.AveragePretranslationConfidence, Is.EqualTo(0.2487).Within(0.0001));
        Assert.That(executionData.AverageAlignmentScore, Is.EqualTo(0.75).Within(0.01));
        Assert.That(executionData.Diagnostics, Has.Count.EqualTo(1));
        Assert.That(executionData.Diagnostics[0].Code, Is.EqualTo("MODEL-0003"));
        Assert.That(
            executionData
                .Diagnostics[0]
                .Data.Keys.SequenceEqual(["bookId", "averagePretranslationConfidence", "modelName"])
        );
        Assert.That(executionData.Diagnostics[0].Data["bookId"], Is.EqualTo("MAT"));
        Assert.That(
            executionData.Diagnostics[0].Data["averagePretranslationConfidence"],
            Is.EqualTo(0.2487).Within(0.0001)
        );
        Assert.That(executionData.Diagnostics[0].Data["modelName"], Is.EqualTo("nllb"));
    }

    [Test]
    public async Task UpdateBuildStatusAsync()
    {
        var env = new TestEnvironment();
        await env.Engines.InsertAsync(
            new Engine()
            {
                Id = "e0",
                Owner = "owner1",
                Type = "nmt",
                SourceLanguage = "en",
                TargetLanguage = "es",
                Corpora = [],
            }
        );
        await env.Builds.InsertAsync(
            new Build()
            {
                Id = "b0",
                EngineRef = "e0",
                Owner = "owner1",
            }
        );
        Assert.That(env.Builds.Get("b0").QueueDepth, Is.Null);
        Assert.That(env.Builds.Get("b0").Progress, Is.Null);
        await env.PlatformService.UpdateBuildStatusAsync(
            "b0",
            new() { Step = 0, PercentCompleted = 0.5 },
            queueDepth: 1,
            phases:
            [
                new()
                {
                    Stage = PhaseStage.Train,
                    Step = 2,
                    StepCount = 3,
                },
            ]
        );
        Assert.That(env.Builds.Get("b0").QueueDepth, Is.EqualTo(1));
        Assert.That(env.Builds.Get("b0").Progress, Is.EqualTo(0.5));
        Assert.That(env.Builds.Get("b0").Phases![0].Stage, Is.EqualTo(PhaseStage.Train));
        Assert.That(env.Builds.Get("b0").Phases![0].Step, Is.EqualTo(2));
        Assert.That(env.Builds.Get("b0").Phases![0].StepCount, Is.EqualTo(3));
    }

    [Test]
    public async Task UpdateBuildExecutionData()
    {
        var env = new TestEnvironment();

        var engine = new Engine()
        {
            Id = "e0",
            Owner = "owner1",
            Type = "nmt",
            SourceLanguage = "en",
            TargetLanguage = "es",
            Corpora = [],
        };
        await env.Engines.InsertAsync(engine);

        var build = new Build()
        {
            Id = "123",
            EngineRef = "e0",
            Owner = "owner1",
            ExecutionData = new() { TrainCount = 0, PretranslateCount = 0 },
        };
        await env.Builds.InsertAsync(build);

        Assert.That(build.ExecutionData, Is.Not.Null);

        var executionData = build.ExecutionData;

        Assert.That(executionData.TrainCount, Is.EqualTo(0));
        Assert.That(executionData.PretranslateCount, Is.EqualTo(0));

        await env.PlatformService.UpdateBuildExecutionDataAsync(
            engine.Id,
            "123",
            new()
            {
                TrainCount = 4,
                PretranslateCount = 5,
                TrainVerseCount = new Dictionary<string, Dictionary<string, int>>()
                {
                    {
                        "MAT",
                        new Dictionary<string, int>() { { "1", 4 } }
                    },
                },
                PretranslateVerseCount = new Dictionary<string, Dictionary<string, int>>()
                {
                    {
                        "MAT",
                        new Dictionary<string, int>() { { "1", 10 } }
                    },
                },
                IsTrainFilteredByChapter = false,
                IsPretranslateFilteredByChapter = true,
            }
        );

        build = await env.Builds.GetAsync(c => c.Id == build.Id);

        executionData = build?.ExecutionData;

        Assert.That(executionData, Is.Not.Null);
        Assert.That(executionData.TrainCount, Is.GreaterThan(0));
        Assert.That(executionData.PretranslateCount, Is.GreaterThan(0));

        Assert.That(executionData.TrainVerseCount, Is.Not.Null);
        Assert.That(executionData.TrainVerseCount, Has.Count.EqualTo(1));
        Assert.That(executionData.TrainVerseCount.First().Value, Has.Count.EqualTo(1));
        Assert.That(executionData.TrainVerseCount.First().Value.First().Value, Is.EqualTo(4));

        Assert.That(executionData.PretranslateVerseCount, Is.Not.Null);
        Assert.That(executionData.PretranslateVerseCount, Has.Count.EqualTo(1));
        Assert.That(executionData.PretranslateVerseCount.First().Value, Has.Count.EqualTo(1));
        Assert.That(executionData.PretranslateVerseCount.First().Value.First().Value, Is.EqualTo(10));

        Assert.That(executionData.IsTrainFilteredByChapter, Is.False);
        Assert.That(executionData.IsPretranslateFilteredByChapter, Is.True);
    }

    [Test]
    public async Task UpdateTargetQuoteConventionAsync()
    {
        var env = new TestEnvironment();

        var engine = new Engine
        {
            Id = "e0",
            Owner = "owner1",
            Type = "nmt",
            SourceLanguage = "en",
            TargetLanguage = "es",
            ParallelCorpora =
            [
                new()
                {
                    Id = "parallelCorpus01",
                    SourceCorpora = [],
                    TargetCorpora = [],
                },
            ],
        };
        await env.Engines.InsertAsync(engine);

        var build = new Build
        {
            Id = "123",
            EngineRef = "e0",
            Owner = "owner1",
        };
        await env.Builds.InsertAsync(build);

        string expected = "typewriter_english";

        await env.PlatformService.UpdateTargetQuoteConventionAsync(engine.Id, "123", "typewriter_english");

        build = await env.Builds.GetAsync(c => c.Id == build.Id);

        Assert.That(build?.TargetQuoteConvention, Is.EqualTo(expected));
    }

    [Test]
    public async Task UpdateTargetQuoteConventionAsync_NoEngine()
    {
        var env = new TestEnvironment();

        var build = new Build
        {
            Id = "123",
            EngineRef = "e0",
            Owner = "owner1",
        };
        await env.Builds.InsertAsync(build);

        await env.PlatformService.UpdateTargetQuoteConventionAsync("e0", "123", "");

        build = await env.Builds.GetAsync(c => c.Id == build.Id);

        Assert.That(build?.TargetQuoteConvention, Is.Null);
    }

    [Test]
    public async Task UpdateTargetQuoteConventionAsync_NoParallelCorpora()
    {
        var env = new TestEnvironment();

        var engine = new Engine
        {
            Id = "e0",
            Owner = "owner1",
            Type = "nmt",
            SourceLanguage = "en",
            TargetLanguage = "es",
            ParallelCorpora = [],
        };
        await env.Engines.InsertAsync(engine);

        var build = new Build
        {
            Id = "123",
            EngineRef = "e0",
            Owner = "owner1",
        };
        await env.Builds.InsertAsync(build);

        await env.PlatformService.UpdateTargetQuoteConventionAsync(engine.Id, "123", "");

        build = await env.Builds.GetAsync(c => c.Id == build.Id);

        Assert.That(build?.TargetQuoteConvention, Is.Empty);
    }

    [Test]
    public async Task IncrementCorpusSizeAsync()
    {
        var env = new TestEnvironment();
        await env.Engines.InsertAsync(
            new Engine()
            {
                Id = "e0",
                Owner = "owner1",
                Type = "nmt",
                SourceLanguage = "en",
                TargetLanguage = "es",
                Corpora = [],
            }
        );
        Assert.That(env.Engines.Get("e0").CorpusSize, Is.EqualTo(0));
        await env.PlatformService.IncrementEngineCorpusSizeAsync("e0", 1);
        Assert.That(env.Engines.Get("e0").CorpusSize, Is.EqualTo(1));
    }

    private static async IAsyncEnumerable<PretranslationContract> GetTestPretranslations(
        string? postEditedTranslation = null
    )
    {
        yield return new PretranslationContract
        {
            CorpusId = "e0",
            TextId = "text1",
            SourceRefs = ["ref1"],
            TargetRefs = ["ref1"],
            Translation = "test",
            PostEditedTranslation = postEditedTranslation,
            SourceTokens = [],
            TranslationTokens = [],
            Alignment = [],
        };
        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<PretranslationContract> GetTestScripturePretranslations(
        IReadOnlyList<double> confidences,
        IReadOnlyList<IReadOnlyList<AlignedWordPairContract>> alignments
    )
    {
        if (confidences.Count != alignments.Count)
            throw new ArgumentException($"{nameof(confidences)} and {nameof(alignments)} must be of same length.");

        yield return new PretranslationContract
        {
            CorpusId = "e0",
            TextId = "MAT",
            SourceRefs = [$"MAT 1:0/0:s"],
            TargetRefs = [$"MAT 1:0/0:s"],
            Translation = "test",
            SourceTokens = [],
            TranslationTokens = [],
            Alignment =
            [
                new AlignedWordPairContract
                {
                    SourceIndex = -1,
                    TargetIndex = -1,
                    Score = 0.0,
                },
            ],
            Confidence = 0.1,
        };

        for (int index = 0; index < confidences.Count; index++)
        {
            yield return new PretranslationContract
            {
                CorpusId = "e0",
                TextId = "MAT",
                SourceRefs = [$"MAT 1:{index + 1}"],
                TargetRefs = [$"MAT 1:{index + 1}"],
                Translation = "test",
                SourceTokens = [],
                TranslationTokens = [],
                Alignment = alignments[index],
                Confidence = confidences[index],
            };
        }

        await Task.CompletedTask;
    }

    private class TestEnvironment
    {
        public TestEnvironment()
        {
            Builds = new MemoryRepository<Build>();
            Engines = new MemoryRepository<Engine>();
            Pretranslations = new MemoryRepository<Pretranslation>();
            DataAccessContext = Substitute.For<IDataAccessContext>();

            DataAccessContext
                .WithTransactionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
                .Returns(x =>
                {
                    return ((Func<CancellationToken, Task>)x[0])((CancellationToken)x[1]);
                });
            DataAccessContext
                .WithTransactionAsync(Arg.Any<Func<CancellationToken, Task<bool>>>(), Arg.Any<CancellationToken>())
                .Returns(x =>
                {
                    return ((Func<CancellationToken, Task>)x[0])((CancellationToken)x[1]);
                });

            var buildDiagnosticService = Substitute.For<IBuildDiagnosticService>();
            buildDiagnosticService
                .CreateDiagnostic(Arg.Any<string>(), Arg.Any<Dictionary<string, object>>())
                .Returns(ci => new DiagnosticContract
                {
                    Code = ci.ArgAt<string>(0),
                    Category = "",
                    Severity = Shared.Contracts.DiagnosticSeverity.Info,
                    Message = "",
                    Data = ci.ArgAt<Dictionary<string, object>>(1),
                });

            PlatformService = new PlatformService(
                Builds,
                Engines,
                Pretranslations,
                DataAccessContext,
                Substitute.For<IEventRouter>(),
                buildDiagnosticService
            );
        }

        public MemoryRepository<Build> Builds { get; }
        public MemoryRepository<Engine> Engines { get; }
        public MemoryRepository<Pretranslation> Pretranslations { get; }
        public IDataAccessContext DataAccessContext { get; }
        public PlatformService PlatformService { get; }
    }
}
