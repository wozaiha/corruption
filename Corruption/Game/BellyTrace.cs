#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Corruption.Core;

namespace Corruption.Game;

// Only value snapshots cross the render boundary. No actors, addresses, world
// coordinates, names, chat, plugin settings or raw IPC payloads are exported.
internal sealed class BellyTrace
{
    private const int Capacity = 8192;
    internal readonly record struct Bone(BellyPose Read, BellyPose Recovered, BellyPose BeforeCompensation,
        BellyPose Requested, BellyPose? Readback, BellyPose? Returned, Quaternion Rest);
    internal readonly record struct Row(double Ms, int Update, string Event, string Status, int Hooks, string Order,
        bool Preview, bool TestToy, bool Bypass, float Progress, BellyTuning Tuning, BellyMode Mode, string Rig,
        string Gate, bool Receiving, bool SlpAvailable, float Keep, string Tracking, int Consecutive,
        int Total, int Frames, int Skips, int Restored, BellyPulse Compensation, Quaternion Facing,
        Bone? Main, Bone? Spine, string BellyCalibration, Vector3 BellyBaseline, Vector3 SpineBaseline,
        BellyProfile? Profile, bool BypassRue, float Retained, Bone? Lower);

    private List<Row>? buffer;
    private Task<string>? saving;
    private long started;
    private string directory = "";
    internal bool Running => buffer != null;
    internal bool Saving => saving != null;
    internal string? FilePath { get; private set; }
    internal string Message { get; private set; } = "";
    internal int Count => buffer?.Count ?? 0;
    internal double Elapsed => Stopwatch.GetElapsedTime(started).TotalSeconds;

    internal void Start(string configDirectory)
    {
        if (Running || Saving) return;
        directory = configDirectory;
        FilePath = null;
        Message = "";
        buffer = new(Capacity);
        started = Stopwatch.GetTimestamp();
    }

    internal void Add(in Row row)
    {
        if (buffer is { Count: < Capacity }) buffer.Add(row);
    }

    internal void Tick()
    {
        if (Running && (Elapsed >= 15 || Count >= Capacity)) Stop();
        if (saving is not { IsCompleted: true } task) return;
        saving = null;
        try
        {
            FilePath = task.GetAwaiter().GetResult();
            Message = "采集完成";
        }
        catch (Exception ex) { Message = $"保存失败 · {ex.Message}"; }
    }

    internal void Stop()
    {
        if (buffer is not { } rows) return;
        buffer = null;
        var root = directory;
        saving = Task.Run(() => Export(root, rows));
    }

    private static string Export(string root, List<Row> rows)
    {
        var dir = Directory.CreateDirectory(Path.Combine(root, "Diagnostics"));
        var path = Path.Combine(dir.FullName, $"Belly-{DateTime.Now:yyyyMMdd-HHmmss-fff}.zip");
        var options = new JsonSerializerOptions
        {
            IncludeFields = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Converters = { new JsonStringEnumConverter<BellyMode>(), new JsonStringEnumConverter<BellyProfile>() }
        };
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);
        using var stream = zip.CreateEntry("belly.jsonl", CompressionLevel.Fastest).Open();
        foreach (var row in rows)
        {
            JsonSerializer.Serialize(stream, row, options);
            stream.WriteByte(10);
        }
        return path;
    }
}
#endif
