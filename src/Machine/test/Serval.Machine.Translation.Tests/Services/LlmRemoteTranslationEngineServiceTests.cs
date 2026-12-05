namespace Serval.Machine.Translation.Services;

[TestFixture]
public class LlmRemoteTranslationEngineServiceTests
{
    private const string EngineId1 = "engine1";
    private const string EngineId2 = "engine2";
    private const string BuildId1 = "build1";

    [Test]
    public async Task CreateAsync()
    {
        using var env = new TestEnvironment();
        await env.Service.CreateAsync(EngineId2, "en", "en", "Engine 2");
        TranslationEngine? engine = await env.Engines.GetAsync(e => e.EngineId == EngineId2);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(engine, Is.Not.Null);
            Assert.That(engine?.EngineId, Is.EqualTo(EngineId2));
            Assert.That(engine?.BuildRevision, Is.Zero);
            Assert.That(engine?.IsModelPersisted, Is.False);
        }
    }

    [Test]
    public async Task StartBuildAsync()
    {
        using var env = new TestEnvironment();
        TranslationEngine engine = env.Engines.Get(EngineId1);
        Assert.That(engine.BuildRevision, Is.EqualTo(1));
        await env.Service.StartBuildAsync(EngineId1, BuildId1, [], "{}");
        await env.WaitForTrainAsync();
        engine = env.Engines.Get(EngineId1);
        Assert.That(engine.CurrentBuild!.BuildJobRunner, Is.EqualTo(BuildJobRunnerType.ClearML));
        await env.CompleteTrainAsync();
        await env.WaitForBuildToFinishAsync();
        engine = env.Engines.Get(EngineId1);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(engine.CurrentBuild, Is.Null);
            Assert.That(engine.BuildRevision, Is.EqualTo(2));
            Assert.That(engine.IsModelPersisted, Is.True);
        }
    }

    [TestCase(null, "{}", "openai/gpt-6.1-terra")]
    [TestCase(null, "{\"model\":\"google/gemini-2.5-pro\"}", "google/gemini-2.5-pro")]
    [TestCase("openai/gpt-example", "{\"model\":\"google/gemini-2.5-pro\"}", "openai/gpt-example")]
    public async Task StartBuildAsync_SendsEffectiveModel(string? model, string options, string expected)
    {
        var jobs = Substitute.For<IBuildJobService<TranslationEngine>>();
        jobs.StartBuildJobAsync(
                Arg.Any<BuildJobRunnerType>(),
                Arg.Any<EngineType>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<BuildStage>(),
                Arg.Any<object?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var service = new LlmRemoteTranslationEngineService(
            Substitute.For<IPlatformService>(),
            new MemoryRepository<TranslationEngine>(),
            jobs
        );
        StartBuildContract result = await service.StartBuildAsync(EngineId1, BuildId1, [], options, model);
        Assert.That(result.Model, Is.EqualTo(expected));
        await jobs.Received()
            .StartBuildJobAsync(
                BuildJobRunnerType.Local,
                EngineType.LlmRemote,
                EngineId1,
                BuildId1,
                BuildStage.Preprocess,
                Arg.Any<object?>(),
                Arg.Is<string>(value => value.Contains(expected)),
                expected,
                Arg.Any<CancellationToken>()
            );
    }

    [TestCase("")]
    [TestCase("openai/")]
    [TestCase("google/gemini")]
    [TestCase("anthropic/claude")]
    public async Task StartBuildAsync_RejectsUnsupportedModel(string model)
    {
        var service = new LlmRemoteTranslationEngineService(
            Substitute.For<IPlatformService>(),
            new MemoryRepository<TranslationEngine>(),
            Substitute.For<IBuildJobService<TranslationEngine>>()
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.StartBuildAsync(EngineId1, BuildId1, [], model: model)
        );
    }

    [Test]
    public async Task CancelBuildAsync_Building()
    {
        using var env = new TestEnvironment();

        await env.Service.StartBuildAsync(EngineId1, BuildId1, [], "{}");
        await env.WaitForTrainAsync();
        await env.Service.CancelBuildAsync(EngineId1);
        await env.WaitForBuildToFinishAsync();
        TranslationEngine engine = env.Engines.Get(EngineId1);
        Assert.That(engine.CurrentBuild, Is.Null);
    }

    [Test]
    public async Task CancelBuildAsync_NotBuilding()
    {
        using var env = new TestEnvironment();
        Assert.That(await env.Service.CancelBuildAsync(EngineId1), Is.Null);
    }

    [Test]
    public async Task DeleteAsync_WhileBuilding()
    {
        using var env = new TestEnvironment();

        await env.Service.StartBuildAsync(EngineId1, BuildId1, [], "{}");
        await env.WaitForTrainAsync();
        await env.MarkTrainStartedAsync();
        TranslationEngine engine = env.Engines.Get(EngineId1);
        Assert.That(engine.CurrentBuild, Is.Not.Null);
        Assert.That(engine.CurrentBuild!.JobState, Is.EqualTo(BuildJobState.Active));
        await env.Service.DeleteAsync(EngineId1);
        await env.WaitForBuildToFinishAsync();
        Assert.That(env.Engines.Contains(EngineId1), Is.False);
    }

    [Test]
    public async Task UpdateAsync()
    {
        using var env = new TestEnvironment();
        await env.Service.UpdateAsync(EngineId1, "fr", "fr");
        TranslationEngine engine = env.Engines.Get(EngineId1);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(engine.SourceLanguage, Is.EqualTo("fr"));
            Assert.That(engine.TargetLanguage, Is.EqualTo("fr"));
        }
    }

    [Test]
    public async Task GetLanguageInfoAsync()
    {
        using var env = new TestEnvironment();
        LanguageInfoContract info = await env.Service.GetLanguageInfoAsync("en");
        Assert.That(info.InternalCode, Is.EqualTo("en"));
    }

    private class TestEnvironment : DisposableBase
    {
        private readonly ServiceProvider _serviceProvider;
        private readonly IBuildJobService<TranslationEngine>? _deferredBuildJobService;
        private readonly CancellationTokenSource _runnerCts = new();

        public TestEnvironment()
        {
            Engines = new MemoryRepository<TranslationEngine>();
            Engines.Add(
                new TranslationEngine
                {
                    Id = EngineId1,
                    EngineId = EngineId1,
                    Type = EngineType.LlmRemote,
                    SourceLanguage = "en",
                    TargetLanguage = "en",
                    BuildRevision = 1,
                    IsModelPersisted = true,
                }
            );
            var platformService = Substitute.For<IPlatformService>();
            platformService.EngineGroup.Returns(EngineGroup.Translation);

            IOptionsMonitor<BuildJobOptions> buildJobOptions = Substitute.For<IOptionsMonitor<BuildJobOptions>>();
            buildJobOptions.CurrentValue.Returns(new BuildJobOptions());

            var services = new ServiceCollection();
            services.AddScoped(_ => _deferredBuildJobService!);
            services.AddKeyedSingleton(EngineGroup.Translation, (_, _) => platformService);
            services.AddSingleton<IRepository<TranslationEngine>>(Engines);
            services.AddScoped<IDataAccessContext>(_ => new MemoryDataAccessContext());
            var sharedFiles = Substitute.For<ISharedFileService>();
            sharedFiles
                .OpenWriteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromResult<Stream>(new MemoryStream()));
            sharedFiles
                .OpenReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes("[]"))));
            services.AddSingleton(sharedFiles);
            services.AddSingleton(Substitute.For<IParallelCorpusService>());
            services.AddSingleton(Substitute.For<IBuildDiagnosticService>());
            services.AddSingleton(Substitute.For<ILanguageTagService>());
            services.AddSingleton(buildJobOptions);
            services.AddSingleton(Substitute.For<ITranslationPlatformService>());
            services.AddLogging();
            _serviceProvider = services.BuildServiceProvider();

            var jobRunner = new TranslationEngineLocalBuildJobRunner(
                [new LlmRemoteLocalBuildJobFactory()],
                _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
                _serviceProvider.GetRequiredService<ILogger<TranslationEngineLocalBuildJobRunner>>()
            );
            var clearMLRunner = Substitute.For<IBuildJobRunner<TranslationEngine>>();
            clearMLRunner.Type.Returns(BuildJobRunnerType.ClearML);
            clearMLRunner
                .CreateJobAsync(
                    EngineType.LlmRemote,
                    EngineId1,
                    BuildId1,
                    BuildStage.Train,
                    Arg.Any<object?>(),
                    Arg.Any<string?>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(("clearml-job", (string?)null));
            var buildJobService = new BuildJobService<TranslationEngine>([jobRunner, clearMLRunner], Engines);
            _deferredBuildJobService = buildJobService;
            _ = jobRunner.StartAsync(_runnerCts.Token);
            Service = new LlmRemoteTranslationEngineService(platformService, Engines, buildJobService);
        }

        public LlmRemoteTranslationEngineService Service { get; }
        public MemoryRepository<TranslationEngine> Engines { get; }

        public Task WaitForBuildToFinishAsync() => WaitForBuildState(e => e.CurrentBuild is null);

        public Task WaitForTrainAsync() => WaitForBuildState(e => e.CurrentBuild?.Stage is BuildStage.Train);

        public Task<bool> MarkTrainStartedAsync() =>
            _deferredBuildJobService!.BuildJobStartedAsync(EngineId1, BuildId1);

        public Task<bool> CompleteTrainAsync() =>
            _deferredBuildJobService!.StartBuildJobAsync(
                BuildJobRunnerType.Local,
                EngineType.LlmRemote,
                EngineId1,
                BuildId1,
                BuildStage.Postprocess,
                (0, 0.0)
            );

        private async Task WaitForBuildState(Func<TranslationEngine, bool> predicate)
        {
            using ISubscription<TranslationEngine> subscription = await Engines.SubscribeAsync(e =>
                e.EngineId == EngineId1
            );
            while (true)
            {
                TranslationEngine? engine = subscription.Change.Entity;
                if (engine is null || predicate(engine))
                    break;
                await subscription.WaitForChangeAsync();
            }
        }

        protected override void DisposeManagedResources()
        {
            _runnerCts.Cancel();
            _serviceProvider.Dispose();
            _runnerCts.Dispose();
        }
    }
}
