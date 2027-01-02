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
        "dk05ht_tel0h" => "上身爱心",
        "cft_mseed1f" => "胸前短闪",
        "cbbm_idle_sp_1c0m" => "小型音符",
        "ev_cure_hit0f" => "治疗光环",
        "classchng_sp1t" => "全身短闪",
        "mji_mark03h" => "上浮爱心",
        "dk07ht_wat0c" => "水花",
        "dk05ht_glnt0t" => "闪光",
        "crabi_dbfr0c" => "周身光环",
        "dk05ht_slet0t" => "不应期波纹",
        "dk05th_stdn0t" => "通用减益",
        "itm_skhana0f" => "樱花瓣",
        "itm_umhana0f" => "梅花瓣",
        "comp_popf" => "腹部光环",
        "mon_dpop001f" => "腹部短波纹",
        "mon_pop001f" => "短暂回复光环",
        "dk07ht_ice0c" => "冰晶",
        "dk05th_stup0t" => "通用增益",
        "dk07ht_ele0c" => "电弧",
        "itm_antdbf0f" => "护盾",
        "fate_expb0f" => "经验奖励",
        "itm_hane01f" => "羽毛与光环",
        "dk05ht_sles0t" => "疲劳波纹",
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

    private void PreviewMoodle(MoodleKind kind, int level = 1, int? icon = null, string? vfx = null)
    {
        previewMessage = bridges.Moodles.Preview(kind, PreviewState(kind, level), icon, vfx);
        nextPreview = Environment.TickCount64 + 4200;
    }

    private MoodleState PreviewState(MoodleKind kind, int level = 1)
    {
        var sample = MoodleCatalog.Sample(kind, level);
        if (!scene.UseSlappy) return sample;
        return kind switch
        {
            MoodleKind.Marked => new(4, Slappy: true,
                Regions: SkinRegion.Face | SkinRegion.Torso | SkinRegion.LeftLeg | SkinRegion.RightLeg),
            MoodleKind.CumMagnet => sample with { Slappy = true },
            _ => sample,
        };
    }

    private string SampleTitle(MoodleKind kind)
        => MoodleCatalog.Text(kind, PreviewState(kind)).Title;

    private sealed record VfxGroup(MoodleKind Kind, int Level, (string File, string Note)[] Options);

    private static readonly VfxGroup[] VfxGroups =
    [
        new(MoodleKind.StudsDraught, 1, [
            ("dk05th_stup0t", "通用增益"),
            ("crrac_dbfr0c", "周身短闪 · 检查移动跟随和亮度")]),
        new(MoodleKind.SecondWind, 1, [
            ("ev_cure_hit0f", "治疗光环"),
            ("dk07ht_win0c", "头部风效 · 留意是否遮脸")]),
        new(MoodleKind.DoubleDose, 1, [
            ("dk05ht_glnt0t", "闪光"),
            ("crabi_dbfr0c", "周身光环 · 检查范围和拖影")]),
        new(MoodleKind.RutTonic, 1, [
            ("mji_mark03h", "上浮爱心"),
            ("gna_sympath0f", "头部光效 · 检查转头跟随和收尾")]),
        new(MoodleKind.Aching, 1, [
            ("ev_chest_light0f", "胸口闪光 · 留意末段拖影和亮度"),
            ("cft_mseed1f", "胸前短闪 · 检查是否偏低")]),
        new(MoodleKind.Lactating, MoodlesPlan.MilkLactating, [
            ("cft_mseed1f", "胸前短闪 · 移动时观察是否脱离"),
            ("dk05ht_tel0h", "上身爱心 · 检查起点和上浮高度")]),
        new(MoodleKind.Lactating, MoodlesPlan.MilkFull, [
            ("ev_chest_light0f", "胸口闪光 · 与普通泌乳比较"),
            ("cft_mseed1f", "胸前短闪 · 与胀痛比较")]),
        new(MoodleKind.OnStage, 1, [
            ("classchng_sp1t", "登场闪光 · 留意切职感和音量"),
            ("cbbm_idle_sp_1c0m", "小型音符 · 观察起点和高度"),
            ("cbbm_idle_sp_2c0m", "大型音符 · 检查是否飘出画面")]),
        new(MoodleKind.Queasy, 1, [
            ("dk05ht_kztu0t", "头部光环 · 与疲劳波纹比较")]),
        new(MoodleKind.Settled, 1, [
            ("ev_cure_hit0f", "治疗光环 · 检查音量和亮度"),
            ("ep_heal0f", "回复光效 · 留意上下范围"),
            ("dk07ht_win0c", "头部风效 · 留意遮脸")]),
        new(MoodleKind.Charged, 1, [
            ("classchng_sp1t", "全身短闪 · 与登台比较"),
            ("critm_arev0c", "角色周身光效 · 检查范围和亮度")]),
        new(MoodleKind.Absolution, 1, [
            ("ev_cure_hit0f", "治疗光环 · 与羽毛比较跟随效果"),
            ("crabi_voif0c", "上下光效 · 留意是否穿地")]),
        new(MoodleKind.Fertile, 1, [
            ("cft_mseed1f", "胸前短闪 · 与樱花瓣比较位置"),
            ("ev_cure_hit0f", "腹部光环 · 观察转身时的位置")]),
        new(MoodleKind.Pregnant, 1, [
            ("ev_cure_hit0f", "腹部光环 · 与梅花瓣比较位置"),
            ("comp_popf", "腹部光环 · 与临产效果比较")]),
    ];

    private int vfxGroup;
    private string? lastVfxTest;

    private void DrawVfxCandidates(SceneEngine engine)
    {
        Theme.MutedWrapped("使用 4 秒临时 Moodles 状态，同步玩家可能看到。建议先调低音量。仅对比特效，不保存选择。");
        string Title(VfxGroup group) => MoodleCatalog.Text(group.Kind, PreviewState(group.Kind, group.Level)).Title;
        ImGui.SetNextItemWidth(210 * Scale);
        if (ImGui.BeginCombo("用途", Title(VfxGroups[vfxGroup])))
        {
            for (var i = 0; i < VfxGroups.Length; i++)
                if (ImGui.Selectable(Title(VfxGroups[i]), i == vfxGroup)) vfxGroup = i;
            ImGui.EndCombo();
        }

        var group = VfxGroups[vfxGroup];
        var blocked = PreviewBlocked(engine);
        var current = MoodleCatalog.VfxFor(group.Kind, group.Level);
        var chosen = Array.FindIndex(group.Options, option => option.File == current);
        DrawOption(chosen < 0 ? "现用" : $"现用 · 候选 {chosen + 1}", current, EffectLabel(current));
        for (var i = 0; i < group.Options.Length; i++)
        {
            if (i == chosen) continue;
            var (file, note) = group.Options[i];
            DrawOption($"候选 {i + 1}", file, note);
        }
        if (lastVfxTest != null) Theme.MutedWrapped($"上次测试 · {lastVfxTest}");
        if (previewMessage != null) Theme.MutedWrapped(previewMessage);
        if (blocked != null) Theme.MutedWrapped(blocked);

        void DrawOption(string label, string file, string note)
        {
            ImGui.PushID(file);
            ImGui.BeginDisabled(blocked != null);
            if (ImGui.Button($"播放{label}"))
            {
                lastVfxTest = $"{Title(group)} · {label} · {file}";
                PreviewMoodle(group.Kind, group.Level, vfx: file);
            }
            ImGui.EndDisabled();
            ImGui.SameLine();
            if (ImGui.SmallButton("复制")) ImGui.SetClipboardText($"{Title(group)} · {label} · {file}");
            ImGui.SameLine();
            Theme.MutedWrapped(file);
            Theme.MutedWrapped(note);
            ImGui.PopID();
        }
    }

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
        if (ImGui.Button("泌乳中")) PreviewMoodle(MoodleKind.Lactating, MoodlesPlan.MilkLactating);
        ImGui.SameLine();
        if (ImGui.Button("乳汁充盈")) PreviewMoodle(MoodleKind.Lactating, MoodlesPlan.MilkFull);
        ImGui.SameLine();
        if (ImGui.Button("即将分娩")) PreviewMoodle(MoodleKind.InLabour);
        ImGui.EndDisabled();

        var kind = choices[previewIndex];
        var def = MoodleCatalog.All[kind];
        var (title, text) = MoodleCatalog.Text(kind, PreviewState(kind));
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
