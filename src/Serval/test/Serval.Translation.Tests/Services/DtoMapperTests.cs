namespace Serval.Translation.Services;

[TestFixture]
public class DtoMapperTests
{
    [TestCase(false, "edited", "draft")]
    [TestCase(true, "edited", "edited")]
    [TestCase(true, "", "draft")]
    [TestCase(true, null, "draft")]
    public void MapPretranslation_SelectsPostEditedTranslationWhenEnabled(
        bool usePostEditedTranslation,
        string? postEditedTranslation,
        string expectedTranslation
    )
    {
        Pretranslation source = new()
        {
            EngineRef = "engine",
            CorpusRef = "corpus",
            TextId = "MAT",
            SourceRefs = [],
            TargetRefs = [],
            Translation = "draft",
            PostEditedTranslation = postEditedTranslation,
        };

        PretranslationDto mapped = DtoMapper.Map(source, usePostEditedTranslation);

        Assert.That(mapped.Translation, Is.EqualTo(expectedTranslation));
    }
}
