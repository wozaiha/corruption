using System;
using Corruption.Core;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;

namespace Corruption.Ipc;

/// SimpleHeels' tag IPC (API 2.x), adapted from CoPose. Tags on object 0, the local player, are reported to sync services
/// such as Lightless, which deliver them to players they sync with. Missing SimpleHeels reads as unavailable.
public sealed class SimpleHeelsIpc : IDisposable
{
    private const int SupportedMajorVersion = 2;
    private const int LocalPlayer = 0;

    private readonly ICallGateSubscriber<(int, int)> apiVersion;
    private readonly ICallGateSubscriber<int, string, string, object?> setTag;
    private readonly ICallGateSubscriber<int, string, string?> getTag;
    private readonly ICallGateSubscriber<int, string, object?> removeTag;

    public bool IsAvailable { get; private set; }

    /// SimpleHeels has just appeared, so the tag has to be written again.
    public event Action? BecameAvailable;

    public SimpleHeelsIpc()
    {
        var pi = Plugin.PluginInterface;
        apiVersion = pi.GetIpcSubscriber<(int, int)>("SimpleHeels.ApiVersion");
        setTag = pi.GetIpcSubscriber<int, string, string, object?>("SimpleHeels.SetTag");
        getTag = pi.GetIpcSubscriber<int, string, string?>("SimpleHeels.GetTag");
        removeTag = pi.GetIpcSubscriber<int, string, object?>("SimpleHeels.RemoveTag");
        pi.ActivePluginsChanged += OnPluginsChanged;
        Refresh();
    }

    public void Dispose()
    {
        Plugin.PluginInterface.ActivePluginsChanged -= OnPluginsChanged;
        Publish(null);
        PublishExtra(null);
        PublishBody(null);
        PublishBelly(null);
        PublishTitle(null);
        PublishPersona(null);
        PublishSignal(null);
        PublishLanding(null);
        PublishBonds(null);
        PublishStage(null);
        PublishKin(null);
        PublishBump(null);
        PublishRub(null);
        PublishInterest(null);
        PublishPing(null);
        PublishMilk(null);
        PublishClean(false, null);
        PublishClean(true, null);
    }

    private void OnPluginsChanged(IActivePluginsChangedEventArgs args) => Refresh();

    private void Refresh()
    {
        var was = IsAvailable;
        try { IsAvailable = apiVersion.InvokeFunc().Item1 == SupportedMajorVersion; }
        catch { IsAvailable = false; }
        if (IsAvailable && !was) BecameAvailable?.Invoke();
    }

    /// Writes the local player's tag, or removes it when null. False when it couldn't be written.
    public bool Publish(string? value) => Write(PresenceTag.Key, value);

    /// Writes the local player's extra tag (stars and bond request), or removes it when null.
    public bool PublishExtra(string? value) => Write(ExtraTag.Key, value);

    /// Writes the local player's body tag (pregnancy and the self-layering marker), or removes it when null.
    public bool PublishBody(string? value) => Write(BodyTag.Key, value);

    public void ClearLegacyBelly() => Write(BellyTag.LegacyKey, null);

    public bool PublishBelly(BellyTag? value) => Write(BellyTag.Key, value?.Format());

    public BellyTag? ReadBelly(int objectIndex)
    {
        if (!IsAvailable) return null;
        try
        {
            return BellyTag.Parse(getTag.InvokeFunc(objectIndex, BellyTag.Key))
                ?? BellyTag.ParseLegacy(getTag.InvokeFunc(objectIndex, BellyTag.LegacyKey));
        }
        catch { return null; }
    }

    /// Writes the local player's title tag (the equipped title's id), or removes it when null.
    public bool PublishTitle(string? value) => Write(TitleTag.Key, value);

    /// Writes the local player's persona tag (personality and traits), or removes it when null.
    public bool PublishPersona(string? value) => Write(PersonaTag.Key, value);

    /// Writes the local player's signal tag (close, and finishing together), or removes it when null.
    public bool PublishSignal(string? value) => Write(SignalTag.Key, value);

    /// Another player's signal, or null when they have none.
    public SignalTag? ReadSignal(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return SignalTag.Parse(getTag.InvokeFunc(objectIndex, SignalTag.Key)); }
        catch { return null; }
    }

    public bool PublishKin(string? value) => Write(KinTag.Key, value);

    public KinTag? ReadKin(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return KinTag.Parse(getTag.InvokeFunc(objectIndex, KinTag.Key)); }
        catch { return null; }
    }

    /// Writes the local player's bump tag (kicks and belly rubs this session, and labour), or removes it when null.
    public bool PublishBump(string? value) => Write(BumpTag.Key, value);

    /// Another player's bump tag, or null when they send none.
    public BumpTag? ReadBump(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return BumpTag.Parse(getTag.InvokeFunc(objectIndex, BumpTag.Key)); }
        catch { return null; }
    }

    /// Writes that the local player has asked to rub someone's belly, or removes it when null.

    /// Writes the local player's interest tag (role and status tags), or removes it when null.
    public bool PublishInterest(string? value) => Write(InterestTag.Key, value);

    /// Another player's interest tag, or null when their client has none.
    public InterestTag? ReadInterest(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return InterestTag.Parse(getTag.InvokeFunc(objectIndex, InterestTag.Key)); }
        catch { return null; }
    }

    /// Writes that the local player has pinged someone, or removes it when null.
    public bool PublishPing(string? value) => Write(PingTag.Key, value);

    /// Another player's ping, or null when there's none.
    public PingTag? ReadPing(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return PingTag.Parse(getTag.InvokeFunc(objectIndex, PingTag.Key)); }
        catch { return null; }
    }


    public bool PublishRub(string? value) => Write(RubTag.Key, value);

    /// Another player's ask to rub a belly, or null when there's none.
    public RubTag? ReadRub(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return RubTag.Parse(getTag.InvokeFunc(objectIndex, RubTag.Key)); }
        catch { return null; }
    }

    internal bool PublishClean(bool reply, CleanTag? tag) => Write(reply ? CleanTag.ReplyKey : CleanTag.AskKey, tag?.Format());

    internal CleanTag? ReadClean(int index, bool reply, DateTime now)
    {
        if (!IsAvailable) return null;
        try { return CleanTag.Parse(getTag.InvokeFunc(index, reply ? CleanTag.ReplyKey : CleanTag.AskKey), now); }
        catch { return null; }
    }

    public bool PublishMilk(string? value) => Write(MilkTag.Key, value);

    public MilkTag? ReadMilk(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return MilkTag.Parse(getTag.InvokeFunc(objectIndex, MilkTag.Key)); }
        catch { return null; }
    }

    public bool PublishStage(string? value) => Write(StageTag.Key, value);

    public bool ReadStage(int objectIndex)
    {
        if (!IsAvailable) return false;
        try { return StageTag.Parse(getTag.InvokeFunc(objectIndex, StageTag.Key)); }
        catch { return false; }
    }

    /// Writes everyone the local player's bonds and requests name, or removes it when null.
    public bool PublishBonds(string? value) => Write(BondsTag.Key, value);

    /// Another player's bonds tag, or null when they have none.
    public BondsTag? ReadBonds(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return BondsTag.Parse(getTag.InvokeFunc(objectIndex, BondsTag.Key)); }
        catch { return null; }
    }

    /// Writes where the local player's last climax lands on their partner, or removes it when null.
    public bool PublishLanding(string? value) => Write(LandingTag.Key, value);

    /// Another player's landing tag, or null when they have none.
    public LandingTag? ReadLanding(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return LandingTag.Parse(getTag.InvokeFunc(objectIndex, LandingTag.Key)); }
        catch { return null; }
    }

    /// Another player's persona, or null when their client has none.
    public PersonaTag? ReadPersona(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return PersonaTag.Parse(getTag.InvokeFunc(objectIndex, PersonaTag.Key)); }
        catch { return null; }
    }

#if DEBUG
    internal string DebugTags(int index)
    {
        if (!IsAvailable) return "SimpleHeels 不可用";
        var lines = new System.Text.StringBuilder();
        ReadTag(PresenceTag.Key, PresenceTag.Parse);
        ReadTag(ExtraTag.Key, ExtraTag.Parse);
        ReadTag(BodyTag.Key, BodyTag.Parse);
        ReadTag(BellyTag.Key, BellyTag.Parse);
        ReadTag(BellyTag.LegacyKey, BellyTag.ParseLegacy);
        ReadTag(TitleTag.Key, TitleTag.Parse);
        ReadTag(PersonaTag.Key, PersonaTag.Parse);
        ReadTag(SignalTag.Key, SignalTag.Parse);
        ReadTag(LandingTag.Key, LandingTag.Parse);
        ReadTag(BondsTag.Key, BondsTag.Parse);
        ReadTag(KinTag.Key, KinTag.Parse);
        ReadTag(BumpTag.Key, BumpTag.Parse);
        ReadTag(InterestTag.Key, InterestTag.Parse);
        ReadTag(PingTag.Key, PingTag.Parse);
        ReadTag(RubTag.Key, RubTag.Parse);
        ReadTag(MilkTag.Key, MilkTag.Parse);
        ReadTag<CleanTag>(CleanTag.AskKey, raw => CleanTag.Parse(raw, DateTime.UtcNow));
        ReadTag<CleanTag>(CleanTag.ReplyKey, raw => CleanTag.Parse(raw, DateTime.UtcNow));
        ReadTag<bool>(StageTag.Key, raw => StageTag.Parse(raw) ? true : null);
        return lines.ToString();

        void ReadTag<T>(string key, Func<string?, T?> parse) where T : struct
        {
            try
            {
                var raw = getTag.InvokeFunc(index, key);
                var decoded = parse(raw);
                var text = (object?)decoded switch
                {
                    PersonaTag persona => $"{persona.Personality} · {string.Join(", ", persona.Traits)}",
                    BondsTag bonds => string.Join(", ", bonds.Hashes),
                    null => raw == null ? "" : "解析失败",
                    _ => decoded.ToString(),
                };
                lines.AppendLine($"{key}  {raw ?? "无"}  {text}");
            }
            catch (Exception ex) { lines.AppendLine($"{key}  {ex.Message}"); }
        }
    }
#endif

    private bool Write(string key, string? value)
    {
        if (!IsAvailable) return false;
        try
        {
            if (value is null) removeTag.InvokeAction(LocalPlayer, key);
            else setTag.InvokeAction(LocalPlayer, key, value);
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug($"SimpleHeels tag write failed: {ex.Message}");
            return false;
        }
    }

    /// Another player's tag, or null when they have none.
    public PresenceTag? Read(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return PresenceTag.Parse(getTag.InvokeFunc(objectIndex, PresenceTag.Key)); }
        catch { return null; }
    }

    /// Another player's body tag, or null when their client has none.
    public BodyTag? ReadBody(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return BodyTag.Parse(getTag.InvokeFunc(objectIndex, BodyTag.Key)); }
        catch { return null; }
    }

    /// Another player's title id, or null when they have none or their client has no titles.
    public string? ReadTitle(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return TitleTag.Parse(getTag.InvokeFunc(objectIndex, TitleTag.Key))?.Id; }
        catch { return null; }
    }

    /// Another player's extra tag, or null when they have none, such as a client without prestige and bonds.
    public ExtraTag? ReadExtra(int objectIndex)
    {
        if (!IsAvailable) return null;
        try { return ExtraTag.Parse(getTag.InvokeFunc(objectIndex, ExtraTag.Key)); }
        catch { return null; }
    }
}
