using System;
using System.Collections.Generic;
using System.Linq;
using Corruption.Core;
using Dalamud.Plugin.Ipc;

namespace Corruption.Bridges;

/// Slappy's live gates must run on the framework thread. Never retain actor indices across samples.
internal sealed class SlappyIpc : IDisposable
{
    private readonly ICallGateSubscriber<int, int, int, object> came =
        Plugin.PluginInterface.GetIpcSubscriber<int, int, int, object>("GrabbySlappy.Dps.Live.Came");
    private readonly Queue<(int Giver, int Receiver, int Spot, long At)> reports = new();

    internal SlappyIpc() => came.Subscribe(OnCame);
    public void Dispose() => came.Unsubscribe(OnCame);

    private void OnCame(int giver, int receiver, int spot)
    {
        if (giver == receiver || spot is < 0 or > 2) return;
        lock (reports)
        {
            if (reports.Count >= 32) reports.Dequeue();
            reports.Enqueue((giver, receiver, spot, Environment.TickCount64));
        }
    }

    internal void Drain(List<(int Giver, int Receiver, int Spot)> output)
    {
        output.Clear();
        lock (reports)
            while (reports.TryDequeue(out var entry))
                if (Environment.TickCount64 - entry.At <= 2000)
                    output.Add((entry.Giver, entry.Receiver, entry.Spot));
    }

    private readonly ICallGateSubscriber<bool> enabled =
        Plugin.PluginInterface.GetIpcSubscriber<bool>("GrabbySlappy.IsEnabled");
    private readonly ICallGateSubscriber<bool> dps =
        Plugin.PluginInterface.GetIpcSubscriber<bool>("GrabbySlappy.Dps.IsOn");
    private readonly ICallGateSubscriber<List<(int Giver, int Receiver, int Spot, bool Mine)>> pairs =
        Plugin.PluginInterface.GetIpcSubscriber<List<(int, int, int, bool)>>("GrabbySlappy.Dps.Live.Pairs");
    private readonly ICallGateSubscriber<int, int, bool, bool, string> start =
        Plugin.PluginInterface.GetIpcSubscriber<int, int, bool, bool, string>("GrabbySlappy.Dps.Live.Start");
    private readonly ICallGateSubscriber<int, int, bool, bool> end =
        Plugin.PluginInterface.GetIpcSubscriber<int, int, bool, bool>("GrabbySlappy.Dps.Live.End");
    private readonly ICallGateSubscriber<float> speed =
        Plugin.PluginInterface.GetIpcSubscriber<float>("GrabbySlappy.Dps.Speed");
    private readonly ICallGateSubscriber<int> heart =
        Plugin.PluginInterface.GetIpcSubscriber<int>("GrabbySlappy.Heart.State");
    private readonly ICallGateSubscriber<int, (float Amount, float Capacity, bool Draining)> fill =
        Plugin.PluginInterface.GetIpcSubscriber<int, (float, float, bool)>("GrabbySlappy.Heart.Fill");
    private readonly ICallGateSubscriber<int, bool> press =
        Plugin.PluginInterface.GetIpcSubscriber<int, bool>("GrabbySlappy.Heart.Press");

    internal List<(int Giver, int Receiver, int Spot, bool Mine)>? Live { get; private set; }

    // A fresh read is required even when Corr's periodic DPS scene detection is off.
    internal string? GrabBlocked()
    {
        if (!Plugin.Framework.IsInFrameworkUpdateThread) return "请在框架线程检查 DPS";
        if (!enabled.HasFunction || !enabled.InvokeFunc()) return "Slappy 未启用";
        if (!dps.HasFunction || !dps.InvokeFunc()) return "Slappy 的 DPS 未开启";
        if (!pairs.HasFunction || pairs.InvokeFunc() is not { } links) return "无法确认 DPS 状态";
        return links.Count > 0 ? "DPS 互动中" : null;
    }

    // Live.Pairs only exposes links involving the local player.
    internal bool ReadPoseLinks(HashSet<int> linked)
    {
        if (!enabled.HasFunction || !enabled.InvokeFunc()) return false;
        if (dps.HasFunction && dps.InvokeFunc())
            foreach (var pair in pairs.InvokeFunc())
            {
                linked.Add(pair.Giver);
                linked.Add(pair.Receiver);
            }
        return true;
    }

    internal string Start(int self, int partner, int spot)
    {
        try
        {
            if (!start.HasFunction || !end.HasFunction) return "缺少 Slappy 连接接口";
            // Recheck on the framework thread. Slappy also returns success for an existing manual link.
            if (pairs.InvokeFunc().Any(p => p.Giver == self || p.Receiver == self)) return "已有连接";
            return start.InvokeFunc(partner, spot, false, false) ?? "Slappy 未响应";
        }
        catch (Exception ex) { Plugin.Log.Warning(ex, "Slappy link start failed"); return "请求失败"; }
    }

    internal bool End(int self, int partner, int spot)
    {
        try
        {
            return end.HasFunction && pairs.HasFunction
                && pairs.InvokeFunc().Contains((self, partner, spot, true)) && end.InvokeFunc(partner, spot, false);
        }
        catch (Exception ex) { Plugin.Log.Warning(ex, "Slappy link end failed"); return false; }
    }

    internal bool? Enabled { get; private set; }
    internal bool Available { get; private set; }
    public SignalLoss ReadLoss { get; private set; }
    public int? HeartState { get; private set; }
    public SlappyLevels? Levels { get; private set; }
    public string LastPress { get; private set; } = "尚未请求";

#if DEBUG
    // Diagnostic snapshots only. Never reuse a previous pair for gameplay.
    internal sealed class Diagnostics
    {
        private readonly Queue<string> changes = new();
        private string? previous;
        private int samples;
        private int empty;
        private string lastRead = "无";
        private string lastNonempty = "无";
        public string Report { get; private set; } = "等待首次采样";
        public string History => string.Join("\n", changes);

        public void Record(int self, string status, bool? enabled, bool? dps, int? mask, SlappyLevels? levels, string fillStatus,
            List<(int Giver, int Receiver, int Spot, bool Mine)>? raw, SlappyDps? links, float? speed)
        {
            var time = DateTime.Now.ToString("HH:mm:ss");
            if (raw != null) lastRead = time;
            if (raw is { Count: > 0 }) lastNonempty = time;
            empty = raw is { Count: 0 } ? empty + 1 : 0;
            var rows = raw == null ? "未返回" : raw.Count == 0 ? "[]" : string.Join("\n", raw.Select(x =>
                $"Giver={x.Giver}  Receiver={x.Receiver}  Spot={x.Spot}  Mine={x.Mine}"));
            var kept = links == null ? "—" : (links.SelfSpots.Count +
                links.Partners.Sum(i => links.ForPartner(i)!.Links.Count)).ToString();
            var summary = $"ObjectIndex={self}  Live.Pairs={raw?.Count.ToString() ?? "—"}  过滤去重后={kept}";
            var state = $"{summary}  {rows}" + (raw == null ? $"  {status}" : "");
            if (state != previous)
            {
                if (changes.Count >= 6) changes.Dequeue();
                changes.Enqueue($"{time}  {state}");
                previous = state;
            }
            static string Spot((float Amount, float Capacity, bool Draining) s) =>
                $"{s.Amount:G5}/{s.Capacity:G5}（{(s.Draining ? "排出中" : "未排出")}）";
            var source = levels is { Valid: true } ? "Heart.Fill" : mask.HasValue ? "Heart.State（兼容）" : "未读取";
            var detail = levels is { } v ? $"前穴 {Spot(v.Front)}　后穴 {Spot(v.Rear)}" : "";
            Report = $"采样 #{++samples}　{time}　框架线程={Plugin.Framework.IsInFrameworkUpdateThread}\n"
                + $"IsEnabled={enabled?.ToString() ?? "—"}  Dps.IsOn={dps?.ToString() ?? "—"}  Heart.State={mask?.ToString() ?? "—"}  Dps.Speed={speed?.ToString("R") ?? "—"}\n"
                + $"体内判定 {source}　{fillStatus} {detail}\n"
                + $"{summary}\nDps.Live.Pairs  {rows}\n"
                + $"上次成功 {lastRead}　上次非空 {lastNonempty}　连续空返回 {empty} 次";
        }
    }

    public Diagnostics Debug { get; private set; } = new();
    public void ResetDiagnostics() => Debug = new();
#endif

    public SlappyDps? Read(int self, out float rate, out string status)
    {
        Live = null;
        ReadLoss = SignalLoss.None;
        HeartState = null;
        Levels = null;
        var fillStatus = "";
        rate = 0;
        status = "未检测";
        bool? isEnabled = null, isOn = null;
        List<(int Giver, int Receiver, int Spot, bool Mine)>? raw = null;
        SlappyDps? links = null;
        float? sampledSpeed = null;
        Enabled = null;
        Available = false;
        var gate = "IsEnabled";
        try
        {
            status = "未找到 Slappy 插件";
            if (!enabled.HasFunction) return null;
            status = "Slappy 已关闭";
            isEnabled = Enabled = enabled.InvokeFunc();
            if (!isEnabled.Value) return null;
            status = "合影模式下暂停检测";
            if (Plugin.ClientState.IsGPosing) return null;
            Available = true;
            // Heart.State asks Slappy to update button availability on subsequent frames for 3 seconds.
            // A missing or incompatible optional gate must not interrupt DPS sampling.
            try { if (heart.HasFunction) HeartState = heart.InvokeFunc(); }
            catch (Exception ex) { fillStatus = $"Heart.State 异常（{ex.GetType().Name}）　"; }
            try
            {
                if (!fill.HasFunction) fillStatus += "缺少 Heart.Fill";
                else
                {
                    Levels = new SlappyLevels(fill.InvokeFunc(0), fill.InvokeFunc(1));
                    if (!Levels.Value.Valid) fillStatus += "储量无效，请检查动态填充";
                }
            }
            catch (Exception ex) { fillStatus += $"Heart.Fill 异常（{ex.GetType().Name}）"; }
            gate = "Dps.IsOn";
            status = "Slappy 已开启，DPS 已关闭";
            isOn = dps.InvokeFunc();
            if (!isOn.Value) return null;
            gate = "Dps.Live.Pairs";
            status = "Slappy 缺少 Dps.Live.Pairs 接口";
            if (!pairs.HasFunction) return null;
            raw = pairs.InvokeFunc();
            status = "Dps.Live.Pairs 返回 null";
            if (raw == null)
            {
                ReadLoss = SignalLoss.SlappyError;
                return null;
            }
            if (raw.Count == 0) ReadLoss = SignalLoss.EmptyPairs;
            Live = raw;
            links = SlappyDps.Read(raw, self);
            status = raw.Count == 0 ? "Slappy 返回空连接列表" : $"有 {raw.Count} 条记录，但没有匹配本机的有效连接";
            if (!links.SelfLinked && links.Partners.Count == 0) return null;
            gate = "Dps.Speed";
            status = "Slappy 缺少 Dps.Speed 接口";
            if (!speed.HasFunction) return null;
            sampledSpeed = speed.InvokeFunc();
            rate = sampledSpeed.Value;
            status = $"自身连接：{(links.SelfLinked ? "有" : "无")}，其他角色：{links.Partners.Count}，本机速度 ×{rate:0.##}";
            return links;
        }
        catch (Exception ex)
        {
            ReadLoss = SignalLoss.SlappyError;
            status = $"读取 Slappy {gate} 失败（{ex.GetType().Name}）";
            return null;
        }
#if DEBUG
        finally
        {
            Debug.Record(self, status, isEnabled, isOn, HeartState, Levels, fillStatus, raw, links, sampledSpeed);
        }
#endif
    }

    // Slappy acknowledges a queued button press, then checks availability again on its next frame.
    public bool TryPress(int self, bool warmup, bool soloSequence, bool plain = false)
    {
        try
        {
            LastPress = "Slappy 高潮接口不可用";
            if (!enabled.HasFunction || !enabled.InvokeFunc() || !heart.HasFunction || !press.HasFunction) return false;
            var links = !plain && dps.InvokeFunc() ? SlappyDps.Read(pairs.InvokeFunc(), self) : null;
            var group = links?.Partners.Count > 0;
            var solo = !group && links?.SelfLinked == true;
            if (warmup && (soloSequence ? !solo : !group))
            {
                LastPress = "DPS 连接已改变";
                return false;
            }
            HeartState = heart.InvokeFunc();
            var button = SlappyWarmup.Button(warmup, plain, group || (solo && soloSequence), HeartState.Value);
            var action = button == 0 ? "大爱心" : "自身释放";
            if ((HeartState.Value & (1 << button)) == 0)
            {
                LastPress = $"{action}暂不可用";
                return false;
            }
            var queued = press.InvokeFunc(button);
            LastPress = queued ? $"{action}已提交" : $"{action}请求未被接受";
            return queued;
        }
        catch (Exception ex)
        {
            LastPress = "Slappy IPC 调用失败";
            Plugin.Log.Warning(ex, "Could not trigger Slappy climax.");
            return false;
        }
    }
}
