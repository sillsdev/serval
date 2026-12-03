namespace Serval.Translation.Contracts;

public static class LlmModelName
{
    private const string OpenAiPrefix = "openai/";
    private const string GeminiPrefix = "google/gemini";

    public static bool IsSupported(string? model) =>
        !string.IsNullOrWhiteSpace(model)
        && (
            model.StartsWith(OpenAiPrefix, StringComparison.OrdinalIgnoreCase)
                && model.Length > OpenAiPrefix.Length
            || model.StartsWith(GeminiPrefix, StringComparison.OrdinalIgnoreCase)
                && model.Length > GeminiPrefix.Length
        );
}