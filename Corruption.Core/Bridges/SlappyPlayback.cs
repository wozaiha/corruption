using System.Reflection;

namespace Corruption.Core;

/// Snapshot of the leading animation as rendered on this client. Never keep a Havok pointer.
public readonly record struct SlappyFrame(string Key, string File, float Time, float Length, bool Eligible)
{
    public static SlappyFrame? Read(object plugin, nint actor)
    {
        if (actor == 0) return null;
        try
        {
            var type = plugin.GetType();
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            if (type.GetMethod("TimelineNowOf", instance)?.Invoke(plugin, [actor])
                is not ValueTuple<string, string, string> paths) return null;
            var (key, path, file) = paths;
            if (string.IsNullOrEmpty(key)) return null;
            var redirected = !string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(file)
                && !string.Equals(path, file.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
            var held = key == "resident/idle" && type.GetMethod("AnimHeld", instance)?.Invoke(plugin, [actor]) is true;
            if (!IsAnimation(key, redirected, held)) return new(key, file, 0, 0, false);

            // TimelineBase returns a native pointer. Only use its two out parameters.
            object?[] args = [actor, null, null];
            type.GetMethod("TimelineBase", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, args);
            if (args[1] is not float time || args[2] is not float length || !float.IsFinite(time)
                || !float.IsFinite(length) || length <= 0 || time < 0 || time > length) return null;
            return new(key, file, time, length, true);
        }
        catch (Exception)
        {
            // Slappy's private methods are optional and can change between versions.
            return null;
        }
    }

    internal static bool IsAnimation(string key, bool redirected, bool held)
    {
        // Idle and seated poses have ticking timelines even when nobody is playing an animation.
        if (key == "resident/idle") return held && redirected;
        if (!key.StartsWith("emote/", StringComparison.Ordinal) && !key.StartsWith("emote_sp/", StringComparison.Ordinal))
            return false;
        var name = key[(key.LastIndexOf('/') + 1)..];
        if (name.EndsWith("_loop", StringComparison.Ordinal)) name = name[..^5];
        return redirected || !(name is "jmn" or "sit" or "bed_liedown" || name.StartsWith("pose", StringComparison.Ordinal)
            || name.StartsWith("j_pose", StringComparison.Ordinal) || name.StartsWith("s_pose", StringComparison.Ordinal)
            || name.StartsWith("l_pose", StringComparison.Ordinal));
    }
}

public readonly record struct SlappyPlayback(SlappyFrame? Before, SlappyFrame? Current)
{
    // A loop can wrap through zero. Ignore sub-millisecond noise, including across the seam.
    public bool Playing
    {
        get
        {
            if (Current is not { Eligible: true } frame || Before is not { Eligible: true } prior
                || frame.Key != prior.Key || frame.File != prior.File || frame.Length != prior.Length) return false;
            var delta = Math.Abs(frame.Time - prior.Time);
            return Math.Min(delta, frame.Length - delta) > 0.0001f;
        }
    }

#if DEBUG
    public string Describe() => Current is not { } frame ? "无法读取时间轴"
        : !frame.Eligible ? $"{frame.Key}（待机或非计数动作）"
        : $"{frame.Key}　{frame.Time:0.00} / {frame.Length:0.00} 秒（{(Playing ? "播放中" : Before is null ? "等待采样" : "暂停或切换中")}）";
#endif
}

public readonly record struct SlappyScene(VisiblePlayer Partner, SlappyPlayback Self, SlappyPlayback Other)
{
    public bool Playing => Self.Playing && Other.Playing;
}
