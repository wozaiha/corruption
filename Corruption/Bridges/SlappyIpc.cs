using System;
using System.Collections.Generic;
using Corruption.Core;
using Dalamud.Plugin.Ipc;

namespace Corruption.Bridges;

/// Slappy's live gates must run on the framework thread. Never retain actor indices across samples.
internal sealed class SlappyIpc
{
    private readonly ICallGateSubscriber<bool> enabled =
        Plugin.PluginInterface.GetIpcSubscriber<bool>("GrabbySlappy.IsEnabled");
    private readonly ICallGateSubscriber<bool> dps =
        Plugin.PluginInterface.GetIpcSubscriber<bool>("GrabbySlappy.Dps.IsOn");
    private readonly ICallGateSubscriber<List<(int Giver, int Receiver, int Spot, bool Mine)>> pairs =
        Plugin.PluginInterface.GetIpcSubscriber<List<(int, int, int, bool)>>("GrabbySlappy.Dps.Live.Pairs");
    private readonly ICallGateSubscriber<float> speed =
        Plugin.PluginInterface.GetIpcSubscriber<float>("GrabbySlappy.Dps.Speed");
    private readonly ICallGateSubscriber<int> heart =
        Plugin.PluginInterface.GetIpcSubscriber<int>("GrabbySlappy.Heart.State");
    private readonly ICallGateSubscriber<int, bool> press =
        Plugin.PluginInterface.GetIpcSubscriber<int, bool>("GrabbySlappy.Heart.Press");

    public int? HeartState { get; private set; }
    public string LastPress { get; private set; } = "尚未请求";

    public SlappyDps? Read(int self, bool detect, bool syncClimax, out float rate, out string status)
    {
        HeartState = null;
        rate = 0;
        status = "未检测";
        if (!detect && !syncClimax) return null;
        status = "合影模式下暂停检测";
        if (Plugin.ClientState.IsGPosing) return null;
        try
        {
            status = "未找到 Slappy 插件";
            if (!enabled.HasFunction) return null;
            status = "Slappy 已关闭";
            if (!enabled.InvokeFunc()) return null;
            // Heart.State asks Slappy to update button availability on subsequent frames for 3 seconds.
            if (syncClimax && heart.HasFunction) HeartState = heart.InvokeFunc();
            if (!detect) return null;
            status = "Slappy 已开启，DPS 已关闭";
            if (!dps.InvokeFunc()) return null;
            status = "请更新 Slappy，当前版本缺少实时 DPS 接口";
            if (!pairs.HasFunction || !speed.HasFunction) return null;
            var links = SlappyDps.Read(pairs.InvokeFunc(), self);
            status = "当前没有 DPS 互动";
            if (!links.SelfLinked && links.Partners.Count == 0) return null;
            rate = speed.InvokeFunc();
            status = $"自身连接：{(links.SelfLinked ? "有" : "无")}，其他角色：{links.Partners.Count}，本机速度 ×{rate:0.##}";
            return links;
        }
        catch (Exception)
        {
            status = "读取 Slappy 接口失败";
            return null;
        }
    }

    // Slappy acknowledges a queued button press, then checks availability again on its next frame.
    public bool TryPress(int self, bool warmup, bool soloSequence)
    {
        try
        {
            LastPress = "Slappy 高潮接口不可用";
            if (!enabled.HasFunction || !enabled.InvokeFunc() || !heart.HasFunction || !press.HasFunction) return false;
            var links = dps.InvokeFunc() ? SlappyDps.Read(pairs.InvokeFunc(), self) : null;
            var group = links?.Partners.Count > 0;
            var solo = !group && links?.SelfLinked == true;
            if (warmup && (soloSequence ? !solo : !group))
            {
                LastPress = "DPS 连接已改变";
                return false;
            }
            var button = group || (solo && soloSequence) ? 0 : 1;
            var action = button == 0 ? "大爱心" : "自身释放";
            HeartState = heart.InvokeFunc();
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
