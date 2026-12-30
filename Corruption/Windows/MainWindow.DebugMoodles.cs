#if DEBUG
using System;
using System.Linq;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Corruption.Bridges;
using Dalamud.Interface.Textures;

namespace Corruption.Windows;

public sealed partial class MainWindow
{
    private static readonly MoodleKind[] PreviewKinds = MoodleCatalog.All.Keys.ToArray();
    private static readonly MoodleKind[] PreviewEffects = PreviewKinds.DistinctBy(k => MoodleCatalog.All[k].Vfx).ToArray();
    private bool byEffect = true;
    private int previewIndex;
    private long nextPreview;
    private string? previewMessage;

    private static string EffectLabel(string path) => path switch
    {
        "dk05ht_cha0h" => "爱心",
        "dk04ht_wat0h" => "水花",
        "dk05ht_glnt0t" => "闪光",
        "dk05ht_slow0t" => "减速",
        "dk05th_stdn0t" => "通用减益",
        "itm_skhana0f" => "樱花瓣",
        "itm_umhana0f" => "梅花瓣",
        "dk04ht_cur0h" => "回复光环",
        "dk04ht_ice0h" => "冰晶",
        "dk05th_stup0t" => "通用增益",
        "dk04ht_ele0h" => "电弧",
        "itm_antdbf0f" => "护盾",
        "fate_expb0f" => "经验奖励",
        "itm_hane01f" => "羽毛与光环",
        "dk05ht_grv0h" => "沉重",
        _ => path,
    };

    private string? PreviewBlocked(SceneEngine engine)
    {
        if (engine.IsExcluded || engine.Save.Hidden || engine.Save.Setup is null) return "当前角色未启用或已隐藏。";
        if (!settings.MoodlesEnabled) return "请先在设置中开启 Moodles。";
        if (MoodlesService.Suspended)
            return "请在副本外、区域切换完成后预览。";
        var left = nextPreview - Environment.TickCount64;
        return left > 0 ? $"等待上次预览结束（{(left + 999) / 1000} 秒）" : null;
    }

    private void PreviewMoodle(MoodleKind kind, int level = 1, int? icon = null)
    {
        previewMessage = bridges.Moodles.Preview(kind, level, icon);
        nextPreview = Environment.TickCount64 + 4200;
    }

    private static string SampleTitle(MoodleKind kind)
        => MoodleCatalog.Text(kind, MoodleCatalog.Sample(kind)).Title;

    private void DrawMoodlePreview(SceneEngine engine)
    {
        Theme.MutedWrapped("在自己身上施加 4 秒的预览状态，同步玩家可能看到。不会消耗道具或替换正式状态。");
        if (ImGui.Checkbox("按特效去重", ref byEffect))
        {
            var old = (byEffect ? PreviewKinds : PreviewEffects)[previewIndex];
            previewIndex = byEffect
                ? Array.FindIndex(PreviewEffects, k => MoodleCatalog.All[k].Vfx == MoodleCatalog.All[old].Vfx)
                : Array.IndexOf(PreviewKinds, old);
        }

        var choices = byEffect ? PreviewEffects : PreviewKinds;
        string Label(MoodleKind k)
        {
            var path = MoodleCatalog.All[k].Vfx;
            return byEffect ? $"{EffectLabel(path)} · {path}" : $"{SampleTitle(k)} · {EffectLabel(path)}";
        }
        ImGui.SetNextItemWidth(300 * Scale);
        if (ImGui.BeginCombo("##previewVfx", Label(choices[previewIndex])))
        {
            for (var i = 0; i < choices.Length; i++)
                if (ImGui.Selectable(Label(choices[i]), previewIndex == i)) previewIndex = i;
            ImGui.EndCombo();
        }
        ImGui.SameLine();
        Theme.MutedText($"{previewIndex + 1} / {choices.Length}");

        var blocked = PreviewBlocked(engine);
        ImGui.BeginDisabled(blocked != null);
        if (ImGui.Button("上一个并播放"))
        {
            previewIndex = (previewIndex + choices.Length - 1) % choices.Length;
            PreviewMoodle(choices[previewIndex]);
        }
        ImGui.SameLine();
        if (ImGui.Button("播放当前")) PreviewMoodle(choices[previewIndex]);
        ImGui.SameLine();
        if (ImGui.Button("下一个并播放"))
        {
            previewIndex = (previewIndex + 1) % choices.Length;
            PreviewMoodle(choices[previewIndex]);
        }
        ImGui.EndDisabled();

        var kind = choices[previewIndex];
        var def = MoodleCatalog.All[kind];
        var (title, text) = MoodleCatalog.Text(kind, MoodleCatalog.Sample(kind));
        var wrap = Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup((uint)def.Icons[0])).GetWrapOrEmpty();
        ImGui.Image(wrap.Handle, new System.Numerics.Vector2(30, 40) * Scale);
        ImGui.SameLine();
        ImGui.TextUnformatted($"{title}   ·   {def.Vfx}");
        Theme.MutedWrapped(text);
        if (byEffect)
            Theme.MutedWrapped("使用此特效的状态：" + string.Join("、",
                PreviewKinds.Where(k => MoodleCatalog.All[k].Vfx == def.Vfx).Select(SampleTitle)));
        if (previewMessage != null) Theme.MutedWrapped(previewMessage);
        if (blocked != null) Theme.MutedWrapped(blocked);
    }
}
#endif
