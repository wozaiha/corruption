using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Corruption.Core;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;

namespace Corruption.Game;

// Adapted from upstream WornBodyCheck. Only paths cross the framework thread boundary.
internal sealed class WornBodyCheck
{
    private readonly Dictionary<string, (Task<AnatomyDetection?> Read, long RetryAt)> files = new(StringComparer.OrdinalIgnoreCase);
    public Anatomy? Current { get; private set; }
#if DEBUG
    public List<string> Details { get; } = [];
#endif

    public void Reset()
    {
        files.Clear();
        Current = null;
#if DEBUG
        Details.Clear();
#endif
    }

    public unsafe void Update(IPlayerCharacter me)
    {
        Current = null;
#if DEBUG
        Details.Clear();
#endif
        if (PoseReader.ExclusionOf(me) != Exclusion.None) return;
        try
        {
            var draw = ((Character*)me.Address)->GameObject.DrawObject;
            if (draw == null || draw->GetObjectType() != ObjectType.CharacterBase) return;
            var body = (CharacterBase*)draw;
            if (body->GetModelType() != CharacterBase.ModelType.Human || body->Models == null) return;
            var flags = BodyFlags.None;
            var complete = true;
            for (var i = 0; i < body->SlotCount; i++)
            {
                var model = body->Models[i];
                if (model == null) continue;
                if (model->ModelResourceHandle == null) { complete = false; continue; }
                var raw = model->ModelResourceHandle->ResourceHandle.FileName.ToString();
                var path = raw[(raw.LastIndexOf('|') + 1)..].Trim();
                if (path.Length == 0) { complete = false; continue; }
                if (!files.TryGetValue(path, out var file) ||
                    (file.Read.IsCompletedSuccessfully && file.Read.Result == null && Environment.TickCount64 >= file.RetryAt))
                {
                    if (files.Count >= 512) files.Clear();
                    files[path] = file = (Task.Run(() => Read(path)), Environment.TickCount64 + 30000);
                }
                var result = file.Read.IsCompletedSuccessfully ? file.Read.Result : null;
                if (result == null) complete = false;
                else flags |= result.Flags;
#if DEBUG
                var detail = result == null ? (file.Read.IsCompleted ? "读取失败" : "读取中")
                    : result.Bones.Length == 0 ? "未命中" : string.Join(", ", result.Bones);
                Details.Add($"#{i}  {Path.GetFileName(path)}  {detail}");
#endif
            }
            if (complete && flags != BodyFlags.None) Current = Anatomies.Of(flags);
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug($"Worn body check failed: {ex.Message}");
        }
    }

    private static AnatomyDetection? Read(string path)
    {
        try
        {
            var data = Path.IsPathRooted(path) ? File.ReadAllBytes(path) : Plugin.DataManager.GetFile(path)?.Data;
            return data == null ? null : AnatomyDetection.Scan(data);
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug($"Worn body check couldn't read {Path.GetFileName(path)}: {ex.Message}");
            return null;
        }
    }
}
