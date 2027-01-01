using System;
using System.Collections.Generic;
using System.Linq;
using Corruption.Core;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Ipc;
using Lumina.Excel.Sheets;
using MoodleTuple = (int Version, System.Guid Id, int IconId, string Title, string Description, string CustomVfxPath,
    long ExpireTicks, int Type, int Stacks, int StackSteps, uint Modifiers, System.Guid ChainedStatus, int ChainTrigger,
    string Applier, string Dispeller, bool Permanent);

namespace Corruption.Bridges;

/// Corruption's statuses on the local player through Moodles, applied from data so nothing is added to the player's
/// Moodles library. Restore missing third-party statuses only after a zone change. Framework thread.
public sealed class MoodlesService
{
    /// Moodles' status tuple version this matches, as in Oathbound.
    private const int TupleVersion = 2;

    private readonly ICallGateSubscriber<MoodleTuple, IPlayerCharacter, object> addByData;
    private readonly ICallGateSubscriber<Guid, IPlayerCharacter, object> remove;
    private readonly ICallGateSubscriber<List<MoodleTuple>> clientStatuses;
    private static readonly IReadOnlyDictionary<MoodleKind, MoodleState> Empty = new Dictionary<MoodleKind, MoodleState>();
    private static readonly HashSet<Guid> Ids = MoodleCatalog.All.Keys.Select(MoodleCatalog.Id).ToHashSet();
    private readonly MoodleSync sync = new();
    private Dictionary<MoodleKind, int>? icons;

    public static bool Suspended => Plugin.Condition[ConditionFlag.BoundByDuty]
        || Plugin.Condition[ConditionFlag.BoundByDuty56] || Plugin.Condition[ConditionFlag.BoundByDuty95]
        || Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.BetweenAreas51];

    public MoodlesService()
    {
        var pi = Plugin.PluginInterface;
        addByData = pi.GetIpcSubscriber<MoodleTuple, IPlayerCharacter, object>("Moodles.AddOrUpdateMoodleByDataByPlayerV2");
        remove = pi.GetIpcSubscriber<Guid, IPlayerCharacter, object>("Moodles.RemoveMoodleByPlayerV2");
        clientStatuses = pi.GetIpcSubscriber<List<MoodleTuple>>("Moodles.GetClientStatusManagerInfoV2");
    }

    public bool IsAvailable
    {
        get
        {
            try { clientStatuses.InvokeFunc(); return true; }
            catch { return false; }
        }
    }

    /// Why statuses aren't showing, for Settings. Null when they are, or nothing has been tried.
    public string? Problem => sync.Problem;

    public int AppliedCount => sync.Count;

    private static MoodleReceipt Receipt(MoodleTuple entry)
        => new(entry.IconId, entry.Title, entry.Description, entry.CustomVfxPath, entry.ExpireTicks, entry.Type);

    private List<MoodleTuple> others = [];
    private ulong owner;
    private uint territory;
    private bool zoning;

    // Moodles clears the whole list on some teleports. Only restore a complete loss on the same character.
    // V2 exposes the original duration, so restored timed effects start their duration again.
    private void KeepOthers(IPlayerCharacter me, List<MoodleTuple> active)
    {
        var id = Plugin.PlayerState.ContentId;
        var zone = Plugin.ClientState.TerritoryType;
        if (id == 0 || zone == 0 || Suspended) return;
        var moved = owner == id && (zoning || territory != zone);
        (owner, territory, zoning) = (id, zone, false);
        var current = active.Where(s => !Ids.Contains(s.Id)
#if DEBUG
            && s.Id != PreviewId
#endif
        ).ToList();
        if (moved && others.Count > 0 && !others.Any(old => current.Any(s => s.Id == old.Id)))
        {
            foreach (var status in others) addByData.InvokeAction(status, me);
            current.AddRange(others);
        }
        others = current;
    }

    public void Update(IReadOnlyDictionary<MoodleKind, MoodleState> plan, string applier, DateTime now, bool force = false)
    {
        if (applier.Length == 0)
        {
            others.Clear();
            owner = 0;
            zoning = false;
        }
        else if (Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.BetweenAreas51]) zoning = true;
        if (Plugin.ObjectTable.LocalPlayer is not { } me) return;
        try
        {
            List<MoodleTuple>? snapshot = null;
            if (applier.Length > 0 && !Suspended)
            {
                snapshot = clientStatuses.InvokeFunc();
                KeepOthers(me, snapshot);
            }
            IReadOnlyDictionary<Guid, MoodleReceipt> Read()
            {
                var all = snapshot ?? clientStatuses.InvokeFunc();
                snapshot = null;
                return all.Where(s => Ids.Contains(s.Id)).ToDictionary(s => s.Id, Receipt);
            }
            sync.Update(plan, now, Suspended, Read, (kind, state) =>
            {
                var entry = Tuple(kind, state, applier, now);
                addByData.InvokeAction(entry, me);
                return Receipt(entry);
            }, id => remove.InvokeAction(id, me), force);
        }
        catch (Exception ex)
        {
            // Moodles is optional and can load after Corruption.
            Plugin.Log.Debug($"Moodles unavailable: {ex.Message}");
        }
    }

#if DEBUG
    // A separate, self-expiring ID prevents a sample from replacing a live status or being resynced.
    private static readonly Guid PreviewId = new("c0aa7105-0000-4c0e-9a11-ffffffffffff");
    private bool previewActive;

    private MoodleTuple PreviewTuple(MoodleKind kind, MoodleState state, int? icon)
    {
        var sample = Tuple(kind, state, "Corruption", DateTime.UtcNow, icon);
        sample.Id = PreviewId;
        sample.Title = $"预览 · {sample.Title}";
        sample.ExpireTicks = 4000;
        return sample;
    }

    public string Preview(MoodleKind kind, MoodleState state, int? icon = null, string? vfx = null)
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } me) return "尚未登录角色。";
        try
        {
            if (clientStatuses.InvokeFunc().Any(s => s.Id == PreviewId))
                return "上次预览尚未结束，请稍后重试。";
            var sample = PreviewTuple(kind, state, icon);
            if (vfx != null) sample.CustomVfxPath = vfx;
            addByData.InvokeAction(sample, me);
            previewActive = true;
            if (!clientStatuses.InvokeFunc().Any(s => s.Id == PreviewId))
                return "Moodles 未接受预览，请检查是否允许其他插件应用状态。";
            return $"已发送「{sample.Title}」。临时状态将在 4 秒后消失。";
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning($"Moodles preview failed: {ex.Message}");
            return "预览失败，请检查 Moodles 连接和插件日志。";
        }
    }

    public void ClearPreview()
    {
        if (!previewActive) return;
        if (Plugin.ObjectTable.LocalPlayer is not { } me) return;
        try { remove.InvokeAction(PreviewId, me); previewActive = false; }
        catch (Exception ex) { Plugin.Log.Debug($"Moodles preview cleanup failed: {ex.Message}"); }
    }
#endif

    public void RemoveAll(bool force = true)
    {
#if DEBUG
        ClearPreview();
#endif
        Update(Empty, "", DateTime.UtcNow, force);
    }

    public void EndSession()
    {
        RemoveAll();
        // A new character must always get a fresh scan, even if the previous one had no statuses.
        sync.Reset();
    }

    private MoodleTuple Tuple(MoodleKind kind, MoodleState state, string applier, DateTime now,
        int? icon = null)
    {
        var def = MoodleCatalog.All[kind];
        var (title, description) = MoodleCatalog.Text(kind, state);
        var type = kind == MoodleKind.Lactating && state.Level >= MoodlesPlan.MilkFull ? MoodleType.Special : def.Type;
        return (TupleVersion, MoodleCatalog.Id(kind), icon ?? IconFor(kind), title, description, MoodleCatalog.VfxFor(kind, state.Level),
            state.DurationMs(now), (int)type, 1, 0, 0u, Guid.Empty, 0, applier, "", false);
    }

    private int IconFor(MoodleKind kind)
    {
        icons ??= ResolveIcons();
        return icons.TryGetValue(kind, out var icon) ? icon : 0;
    }

    private static Dictionary<MoodleKind, int> ResolveIcons()
    {
        var available = new HashSet<int>();
        var fallback = 0;
        try
        {
            foreach (var row in Plugin.DataManager.GetExcelSheet<Status>())
            {
                var icon = (int)row.Icon;
                if (icon == 0) continue;
                if (fallback == 0) fallback = icon;
                available.Add(icon);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning($"Couldn't verify status icons, using preferred IDs: {ex.Message}");
            return MoodleCatalog.All.ToDictionary(pair => pair.Key, pair => pair.Value.Icons[0]);
        }

        var result = new Dictionary<MoodleKind, int>();
        foreach (var (kind, definition) in MoodleCatalog.All)
        {
            var candidates = definition.Icons;
            var icon = candidates.FirstOrDefault(available.Contains, fallback);
            if (icon != candidates[0])
                Plugin.Log.Warning($"Moodles: {kind} icon {candidates[0]} is unavailable, using {icon}.");
            result[kind] = icon;
        }
        return result;
    }
}
