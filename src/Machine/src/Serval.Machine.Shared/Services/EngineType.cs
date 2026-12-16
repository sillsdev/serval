namespace Serval.Machine.Shared.Services;

public enum EngineType
{
    Nmt,
    Echo,
    LlmRemote,
}

public enum EngineGroup
{
    Translation,
}

public static class EngineTypeExtensions
{
    public static EngineGroup ToEngineGroup(this EngineType engineType) =>
        engineType switch
        {
            EngineType.Nmt or EngineType.Echo or EngineType.LlmRemote => EngineGroup.Translation,
            _ => throw new InvalidEnumArgumentException(nameof(engineType), (int)engineType, typeof(EngineType)),
        };
}
