namespace Corruption.Core;

/// The stage tag: there while a player is on stage, so people watching them can take part. Having it is the whole message.
public static class StageTag
{
    public const string Key = "CorruptionStage";

    /// What the tag holds while on stage.
    public const string Value = "S1";

    /// Anything else, a later version's included, reads as not on stage.
    public static bool Parse(string? text) => text == Value;
}
