namespace Serval.Machine.Translation.Services;

[TestFixture]
public class LlmRemoteBuildPipelineTests
{
    [Test]
    public async Task ClearMLFactory_CreatesScriptAndRoutesToConfiguredQueue()
    {
        var engines = CreateEngines();
        var files = Substitute.For<ISharedFileService>();
        files.GetBaseUri().Returns(new Uri("s3://bucket/folder"));
        var factory = new LlmRemoteClearMLBuildJobFactory(files, engines);
        const string Options =
            "{\"model\":\"provider/model\",\"prompt\":{\"system_message\":\"it's a test\"},\"source_language_name\":\"Spanish\",\"target_language_name\":\"English\"}";
        var clearML = Substitute.For<IClearMLService>();
        clearML.GetProjectIdAsync("engine1", Arg.Any<CancellationToken>()).Returns("project1");
        clearML
            .CreateTaskAsync(
                "build1",
                "project1",
                Arg.Any<string>(),
                "llm-image",
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("job1");
        var settings = Substitute.For<IOptionsMonitor<BuildJobOptions>>();
        settings.CurrentValue.Returns(
            new BuildJobOptions
            {
                ClearML =
                [
                    new ClearMLBuildQueue
                    {
                        EngineType = EngineType.LlmRemote,
                        ModelType = "remote_llm",
                        Queue = "llm-queue",
                        DockerImage = "llm-image",
                    },
                ],
                OpenRouterApiKey = "deployment-key",
            }
        );
        var runner = new ClearMLBuildJobRunner<TranslationEngine>(clearML, [factory], settings);
        (string jobId, _) = await runner.CreateJobAsync(
            EngineType.LlmRemote,
            "engine1",
            "build1",
            BuildStage.Train,
            buildOptions: Options
        );
        await runner.EnqueueJobAsync(jobId, EngineType.LlmRemote);
        JsonObject workerOptionsObject = JsonNode
            .Parse("{\"model\":\"provider/model\",\"prompt\":{\"system_message\":\"it's a test\"}}")!
            .AsObject();
        string workerOptions = workerOptionsObject.ToJsonString();
        string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(workerOptions));
        await clearML
            .Received(1)
            .CreateTaskAsync(
                "build1",
                "project1",
                Arg.Is<string>(script =>
                    script.Contains("from machine.jobs.build_remote_llm_engine import run")
                    && script.Contains("'src_lang': \"es\"")
                    && script.Contains("'trg_lang': \"en\"")
                    && script.Contains("'src_lang_name': \"Spanish\"")
                    && script.Contains("'trg_lang_name': \"English\"")
                    && script.Contains("'shared_file_uri': \"s3://bucket\"")
                    && script.Contains("'shared_file_folder': \"folder\"")
                    && script.Contains(encoded)
                    && script.Contains("'clearml': True")
                ),
                "llm-image",
                Arg.Is<IReadOnlyDictionary<string, string>>(environment =>
                    environment["OPENROUTER_API_KEY"] == "deployment-key"
                ),
                Arg.Any<CancellationToken>()
            );
        await clearML.Received(1).EnqueueTaskAsync("job1", "llm-queue", Arg.Any<CancellationToken>());
        await Assert.ThrowsAsync<ArgumentException>(() =>
            factory.CreateJobScriptAsync("engine1", "build1", "remote_llm", BuildStage.Postprocess)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            factory.CreateJobScriptAsync("missing", "build1", "remote_llm", BuildStage.Train)
        );
    }

    [Test]
    public async Task ClearMLRunner_PassesOpenRouterKeyForPostEditedNmtBuild()
    {
        var clearML = Substitute.For<IClearMLService>();
        clearML.GetProjectIdAsync("engine1", Arg.Any<CancellationToken>()).Returns("project1");
        clearML
            .CreateTaskAsync(
                "build1",
                "project1",
                "script",
                "nmt-image",
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("job1");

        var nmtFactory = Substitute.For<IClearMLBuildJobFactory>();
        nmtFactory.EngineType.Returns(EngineType.Nmt);
        nmtFactory
            .CreateJobScriptAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<BuildStage>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("script");
        var llmFactory = Substitute.For<IClearMLBuildJobFactory>();
        llmFactory.EngineType.Returns(EngineType.LlmRemote);

        var settings = Substitute.For<IOptionsMonitor<BuildJobOptions>>();
        settings.CurrentValue.Returns(
            new BuildJobOptions
            {
                OpenRouterApiKey = "deployment-key",
                ClearML =
                [
                    new ClearMLBuildQueue
                    {
                        EngineType = EngineType.Nmt,
                        ModelType = "huggingface",
                        DockerImage = "nmt-image",
                    },
                    new ClearMLBuildQueue
                    {
                        EngineType = EngineType.LlmRemote,
                        ModelType = "remote_llm",
                        DockerImage = "llm-image",
                    },
                ],
            }
        );
        var runner = new ClearMLBuildJobRunner<TranslationEngine>(clearML, [nmtFactory, llmFactory], settings);

        await runner.CreateJobAsync(
            EngineType.Nmt,
            "engine1",
            "build1",
            BuildStage.Train,
            buildOptions: "{\"post_edit_model\":\"openai/model\"}"
        );

        await clearML
            .Received(1)
            .CreateTaskAsync(
                "build1",
                "project1",
                "script",
                "nmt-image",
                Arg.Is<IReadOnlyDictionary<string, string>>(environment =>
                    environment["OPENROUTER_API_KEY"] == "deployment-key"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Test]
    public async Task ClearMLFactory_RemovesPreprocessingOnlyOption()
    {
        var files = Substitute.For<ISharedFileService>();
        files.GetBaseUri().Returns(new Uri("s3://bucket/folder"));
        var factory = new LlmRemoteClearMLBuildJobFactory(files, CreateEngines());
        string script = await factory.CreateJobScriptAsync(
            "engine1",
            "build1",
            "remote_llm",
            BuildStage.Train,
            "{\"model\":\"openai/test\",\"use_key_terms\":false}"
        );
        string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"model\":\"openai/test\"}"));
        Assert.That(script, Does.Contain(encoded));
    }

    [Test]
    public async Task Preprocess_WritesCorporaAndSchedulesClearML()
    {
        var engines = CreateEngines();
        var platform = Substitute.For<IPlatformService>();
        var jobs = Substitute.For<IBuildJobService<TranslationEngine>>();
        jobs.BuildJobStartedAsync("engine1", "build1", Arg.Any<CancellationToken>()).Returns(true);
        jobs.StartBuildJobAsync(
                BuildJobRunnerType.ClearML,
                EngineType.LlmRemote,
                "engine1",
                "build1",
                BuildStage.Train,
                Arg.Any<object?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var files = Substitute.For<ISharedFileService>();
        var written = new Dictionary<string, MemoryStream>();
        files
            .OpenWriteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var stream = new MemoryStream();
                written.Add(call.ArgAt<string>(0), stream);
                return Task.FromResult<Stream>(stream);
            });
        var corpora = Substitute.For<IParallelCorpusService>();
        corpora
            .PreprocessAsync(
                Arg.Any<IEnumerable<ParallelCorpusContract>>(),
                Arg.Any<Func<ParallelRowContract, TrainingDataType, Task>>(),
                Arg.Any<Func<ParallelRowContract, bool, string, Task>>(),
                Arg.Any<bool>(),
                Arg.Any<HashSet<string>>()
            )
            .Returns(async call =>
            {
                var row = new ParallelRowContract("text1", ["src-ref"], ["trg-ref"], "source", "target", 1);
                await call.ArgAt<Func<ParallelRowContract, TrainingDataType, Task>>(1)(row, TrainingDataType.Text);
                await call.ArgAt<Func<ParallelRowContract, bool, string, Task>>(2)(row, false, "corpus1");
            });
        var options = Substitute.For<IOptionsMonitor<BuildJobOptions>>();
        options.CurrentValue.Returns(new BuildJobOptions());
        var job = new LlmRemotePreprocessBuildJob(
            platform,
            engines,
            new MemoryDataAccessContext(),
            Substitute.For<ILogger<LlmRemotePreprocessBuildJob>>(),
            new TestLanguageTagService(),
            jobs,
            files,
            corpora,
            Substitute.For<IBuildDiagnosticService>(),
            options
        );

        await job.RunAsync("engine1", "build1", [], "{\"model\":\"provider/model\"}", null, CancellationToken.None);

        Assert.That(written.Keys, Has.Count.EqualTo(5));
        Assert.That(
            Encoding.UTF8.GetString(written["builds/build1/train.src.txt"].ToArray()).TrimStart('\uFEFF'),
            Is.EqualTo("source\n")
        );
        Assert.That(
            Encoding.UTF8.GetString(written["builds/build1/train.trg.txt"].ToArray()).TrimStart('\uFEFF'),
            Is.EqualTo("target\n")
        );
        Assert.That(written["builds/build1/train.key-terms.src.txt"].ToArray(), Is.Empty);
        Assert.That(written["builds/build1/train.key-terms.trg.txt"].ToArray(), Is.Empty);
        JsonNode? pretranslations = JsonNode.Parse(written["builds/build1/pretranslate.src.json"].ToArray());
        Assert.That((string?)pretranslations![0]!["translation"], Is.EqualTo("source"));
        Assert.That((string?)pretranslations[0]!["corpusId"], Is.EqualTo("corpus1"));
        await jobs.Received(1)
            .StartBuildJobAsync(
                BuildJobRunnerType.ClearML,
                EngineType.LlmRemote,
                "engine1",
                "build1",
                BuildStage.Train,
                Arg.Any<object?>(),
                Arg.Is<string>(value =>
                    value.Contains("\"source_language_name\":\"Spanish\"")
                    && value.Contains("\"target_language_name\":\"English\"")
                ),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Test]
    public async Task Postprocess_IngestsOutputBeforeCompletion()
    {
        var platform = Substitute.For<IPlatformService>();
        var jobs = Substitute.For<IBuildJobService<TranslationEngine>>();
        jobs.BuildJobStartedAsync("engine1", "build1", Arg.Any<CancellationToken>()).Returns(true);
        var files = Substitute.For<ISharedFileService>();
        files
            .OpenReadAsync("builds/build1/pretranslate.trg.json", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes("[]"))));
        var options = Substitute.For<IOptionsMonitor<BuildJobOptions>>();
        options.CurrentValue.Returns(new BuildJobOptions());
        var job = new LlmRemotePostprocessBuildJob(
            platform,
            CreateEngines(),
            new MemoryDataAccessContext(),
            jobs,
            Substitute.For<ILogger<LlmRemotePostprocessBuildJob>>(),
            files,
            options
        );

        await job.RunAsync("engine1", "build1", (12, 0.756), null, null, CancellationToken.None);

        Received.InOrder(() =>
        {
            platform.InsertInferenceResultsAsync("engine1", "build1", Arg.Any<Stream>(), Arg.Any<CancellationToken>());
            platform.BuildCompletedAsync("build1", 12, 0.76, Arg.Any<CancellationToken>());
            jobs.BuildJobFinishedAsync("engine1", "build1", true, Arg.Any<CancellationToken>());
        });
        await files.Received(1).DeleteAsync("builds/build1/", Arg.Any<CancellationToken>());
    }

    private static MemoryRepository<TranslationEngine> CreateEngines()
    {
        var engines = new MemoryRepository<TranslationEngine>();
        engines.Add(
            new TranslationEngine
            {
                Id = "engine1",
                EngineId = "engine1",
                Type = EngineType.LlmRemote,
                SourceLanguage = "es",
                TargetLanguage = "en",
                IsModelPersisted = true,
            }
        );
        return engines;
    }

    private sealed class TestLanguageTagService : ILanguageTagService
    {
        public Flores200Support ConvertToFlores200Code(string languageTag, out string flores200Code)
        {
            flores200Code = languageTag;
            return Flores200Support.None;
        }

        public bool TryGetLanguageName(
            string languageTag,
            [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out string languageName
        )
        {
            string? name = languageTag switch
            {
                "es" => "Spanish",
                "en" => "English",
                _ => null,
            };
            if (name is null)
            {
                languageName = null!;
                return false;
            }

            languageName = name;
            return true;
        }
    }
}
