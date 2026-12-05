namespace Serval.Machine.Translation.Utils;

public partial class LanguageTagParser
{
    private static readonly Dictionary<string, string> StandardLanguages = new()
    {
        { "ar", "arb" },
        { "ms", "zsm" },
        { "lv", "lvs" },
        { "ne", "npi" },
        { "sw", "swh" },
        { "cmn", "zh" },
        { "pes", "fa-IR" },
    };

    private static readonly Dictionary<string, string> StandardScripts = new() { { "Kore", "Hang" } };

    private readonly Dictionary<string, string> _defaultScripts;
    private readonly Dictionary<string, string> _languageNames;

    [GeneratedRegex("(?'language'[a-zA-Z]{2,8})([_-](?'script'[a-zA-Z]{4}))?", RegexOptions.ExplicitCapture)]
    private static partial Regex LangTagPattern();

    public LanguageTagParser()
    {
        // initialize SLDR language tags to retrieve latest langtags.json file
        (_defaultScripts, _languageNames) = InitializeLanguageData();
    }

    private static (
        Dictionary<string, string> DefaultScripts,
        Dictionary<string, string> LanguageNames
    ) InitializeLanguageData()
    {
        Sldr.InitializeLanguageTags();
        string cachedAllTagsPath = Path.Combine(Sldr.SldrCachePath, "langtags.json");

        if (!File.Exists(cachedAllTagsPath))
        {
            using HttpClient client = new();
            using HttpResponseMessage response = client.Send(
                new HttpRequestMessage(HttpMethod.Get, "https://ldml.api.sil.org/langtags.json")
            );
            response.EnsureSuccessStatusCode();
            using Stream responseStream = response.Content.ReadAsStream();
            using FileStream fileStream = new(cachedAllTagsPath, FileMode.Create);
            responseStream.CopyTo(fileStream);
        }
        using FileStream stream = new(cachedAllTagsPath, FileMode.Open);
        var json = JsonNode.Parse(stream);

        Dictionary<string, string> defaultScripts = [];
        Dictionary<string, string> languageNames = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonNode? entry in json!.AsArray())
        {
            if (entry is null)
                continue;

            string? languageName = (string?)entry["name"];
            if (!string.IsNullOrWhiteSpace(languageName))
            {
                string? languageTagKey = (string?)entry["tag"];
                if (languageTagKey is not null)
                    languageNames.TryAdd(languageTagKey, languageName);

                string? iso639_3 = (string?)entry["iso639_3"];
                if (iso639_3 is not null)
                    languageNames.TryAdd(iso639_3, languageName);

                if (entry["tags"] is JsonArray languageTags)
                {
                    foreach (string? languageTag in languageTags.Select(value => (string?)value))
                    {
                        if (languageTag is not null)
                            languageNames.TryAdd(languageTag, languageName);
                    }
                }
            }

            var script = (string?)entry["script"];
            if (script is null)
                continue;

            JsonNode? tags = entry["tags"];
            if (tags is not null)
            {
                foreach (var t in tags.AsArray().Select(v => (string?)v))
                {
                    if (
                        t is not null
                        && IetfLanguageTag.TryGetParts(t, out _, out string? s, out _, out _)
                        && s is null
                    )
                    {
                        defaultScripts[t] = script;
                    }
                }
            }

            var tag = (string?)entry["tag"];
            if (tag is not null)
                defaultScripts[tag] = script;
        }
        return (defaultScripts, languageNames);
    }

    public bool TryGetLanguageName(string languageTag, [MaybeNullWhen(false)] out string languageName)
    {
        string normalizedTag = languageTag.Replace('_', '-');
        if (_languageNames.TryGetValue(normalizedTag, out languageName))
            return true;

        string primaryLanguage = normalizedTag.Split('-')[0];
        return _languageNames.TryGetValue(primaryLanguage, out languageName);
    }

    public bool TryParse(
        string languageTag,
        [MaybeNullWhen(false)] out string languageCode,
        [MaybeNullWhen(false)] out string scriptCode
    )
    {
        languageCode = null;
        scriptCode = null;

        // Try to find a pattern of {language code}_{script}
        Match langTagMatch = LangTagPattern().Match(languageTag);
        if (!langTagMatch.Success)
            return false;

        string parsedLanguage = langTagMatch.Groups["language"].Value;
        string languageSubtag = parsedLanguage;
        languageCode = parsedLanguage;

        // Best attempt to convert language to a registered ISO 639-3 code
        // Uses https://www.iana.org/assignments/language-subtag-registry/language-subtag-registry for mapping

        // If they gave us the ISO code, revert it to the 2 character code
        if (StandardSubtags.TryGetLanguageFromIso3Code(languageSubtag, out LanguageSubtag tempSubtag))
            languageSubtag = tempSubtag.Code;

        // There are a few extra conversions not in SIL Writing Systems that we need to handle
        if (StandardLanguages.TryGetValue(languageSubtag, out string? tempName))
            languageSubtag = tempName;

        if (StandardSubtags.RegisteredLanguages.TryGet(languageSubtag, out LanguageSubtag? languageSubtagObj))
            languageCode = languageSubtagObj.Iso3Code;

        // Use default script unless there is one parsed out of the language tag
        Group scriptGroup = langTagMatch.Groups["script"];

        if (scriptGroup.Success)
            scriptCode = scriptGroup.Value;
        else if (_defaultScripts.TryGetValue(languageTag, out string? tempScript2))
            scriptCode = tempScript2;
        else if (_defaultScripts.TryGetValue(languageSubtag, out string? tempScript))
            scriptCode = tempScript;

        // There are a few extra conversions not in SIL Writing Systems that we need to handle
        if (scriptCode is not null && StandardScripts.TryGetValue(scriptCode, out string? tempScript3))
            scriptCode = tempScript3;

        return scriptCode is not null;
    }
}
