namespace Microsoft.Extensions.DependencyInjection;

public static class IServalConfiguratorExtensions
{
    public static IServalConfigurator AddMachineTranslation(this IServalConfigurator configurator)
    {
        configurator.Services.AddSingleton<ILanguageTagService, LanguageTagService>();
        configurator.Services.AddHostedService<ModelCleanupService>();

        configurator.AddTranslationEngineBuildJobService();
        configurator.AddTranslationEngineDataAccess();
        configurator.AddTranslationEngines();

        return configurator;
    }

    private static IServalConfigurator AddTranslationEngines(this IServalConfigurator configurator)
    {
        configurator.Services.AddKeyedScoped<IPlatformService, ServalTranslationPlatformService>(
            EngineGroup.Translation
        );

        // NMT Engine
        configurator.AddTranslationEngine<NmtEngineService>(nameof(EngineType.Nmt));

        // Echo Engine
        configurator.AddTranslationEngine<EchoTranslationEngineService>(nameof(EngineType.Echo));

        // LLM Remote Engine
        configurator.AddTranslationEngine<LlmRemoteTranslationEngineService>(nameof(EngineType.LlmRemote));

        return configurator;
    }

    private static IServalConfigurator AddTranslationEngineBuildJobService(this IServalConfigurator configurator)
    {
        configurator.Services.AddScoped<IBuildJobRunner<TranslationEngine>, ClearMLBuildJobRunner<TranslationEngine>>();
        configurator.Services.AddScoped<IBuildJobService<TranslationEngine>, TranslationBuildJobService>();

        configurator.Services.AddScoped<IClearMLBuildJobFactory, NmtClearMLBuildJobFactory>();
        configurator.Services.AddScoped<IClearMLBuildJobFactory, LlmRemoteClearMLBuildJobFactory>();

        configurator.Services.AddSingleton<TranslationEngineClearMLMonitorService>();
        configurator.Services.AddSingleton<IClearMLQueueService<TranslationEngine>>(x =>
            x.GetRequiredService<TranslationEngineClearMLMonitorService>()
        );
        configurator.Services.AddHostedService(p => p.GetRequiredService<TranslationEngineClearMLMonitorService>());

        configurator.Services.AddSingleton<TranslationEngineLocalBuildJobRunner>();
        configurator.Services.AddSingleton<IBuildJobRunner<TranslationEngine>>(sp =>
            sp.GetRequiredService<TranslationEngineLocalBuildJobRunner>()
        );
        configurator.Services.AddHostedService(sp => sp.GetRequiredService<TranslationEngineLocalBuildJobRunner>());
        configurator.Services.AddSingleton<ILocalBuildJobFactory, NmtLocalBuildJobFactory>();
        configurator.Services.AddSingleton<ILocalBuildJobFactory, EchoLocalBuildJobFactory>();
        configurator.Services.AddSingleton<ILocalBuildJobFactory, LlmRemoteLocalBuildJobFactory>();
        return configurator;
    }

    public static IServalConfigurator AddTranslationEngineDataAccess(this IServalConfigurator configurator)
    {
        configurator.DataAccess.AddRepository<TranslationEngine>(
            "machine.translation_engines",
            init:
            [
                c =>
                    c.Indexes.CreateOrUpdateAsync(
                        new CreateIndexModel<TranslationEngine>(
                            Builders<TranslationEngine>.IndexKeys.Ascending(e => e.EngineId)
                        )
                    ),
                c =>
                    c.Indexes.CreateOrUpdateAsync(
                        new CreateIndexModel<TranslationEngine>(
                            Builders<TranslationEngine>.IndexKeys.Ascending(e => e.CurrentBuild!.BuildJobRunner)
                        )
                    ),
                // Remove the collect train segment pairs property
                c =>
                    c.UpdateManyAsync(
                        Builders<TranslationEngine>.Filter.Exists("collectTrainSegmentPairs"),
                        Builders<TranslationEngine>.Update.Unset("collectTrainSegmentPairs")
                    ),
            ]
        );
        return configurator;
    }
}
