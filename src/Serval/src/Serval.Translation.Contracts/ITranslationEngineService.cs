namespace Serval.Translation.Contracts;

public interface ITranslationEngineService
{
    Task CreateAsync(
        string engineId,
        string sourceLanguage,
        string targetLanguage,
        string? engineName = null,
        bool? isModelPersisted = null,
        CancellationToken cancellationToken = default
    );
    Task DeleteAsync(string engineId, CancellationToken cancellationToken = default);
    Task UpdateAsync(
        string engineId,
        string? sourceLanguage,
        string? targetLanguage,
        CancellationToken cancellationToken = default
    );
    Task<ModelDownloadUrlContract> GetModelDownloadUrlAsync(
        string engineId,
        CancellationToken cancellationToken = default
    );

    Task<StartBuildContract> StartBuildAsync(
        string engineId,
        string buildId,
        IReadOnlyList<ParallelCorpusContract> corpora,
        string? options = null,
        string? model = null,
        CancellationToken cancellationToken = default
    );

    Task<string?> CancelBuildAsync(string engineId, CancellationToken cancellationToken = default);

    Task<int> GetQueueSizeAsync(CancellationToken cancellationToken = default);
    Task<LanguageInfoContract> GetLanguageInfoAsync(string language, CancellationToken cancellationToken = default);
    void ValidateConfiguration(string sourceLanguage, string targetLanguage);
}
