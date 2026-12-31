using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Bridges;
using Corruption.Core;
using Corruption.Ipc;
using Corruption.Mods;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace Corruption.Windows;

/// The one-time setup, a step at a time: the locked profile and persona, body and pregnancy, Cummy and safety, and how
/// it shows.
/// Opens by itself for a character that hasn't finished it, and applies everything at once on Finish.
public sealed class WelcomeWindow : Window
{
    private enum Step { Welcome, Profile, Persona, Body, Safety, Display, Done }

    internal static readonly string[] DifficultyNames = ["轻松", "普通", "困难"];
    internal static readonly string[] DecayNames = ["关闭", "轻微", "普通", "严苛"];
    private static readonly string[] ClimaxNames = ["达到 100 时自动触发", "仅手动"];
    private static readonly string[] AnatomyNames = ["未设置", "阴茎", "阴道", "两者都有"];

    private readonly Settings settings;
    private readonly SceneService scene;
    private readonly Balance balance;
    private readonly CummyBridge cummy;
    private readonly BridgeHub bridges;
    private readonly ActsService acts;
    private readonly Action openMainWindow;

    private SceneEngine? loadedFor;
    private List<Step> steps = [];
    private int index;
    private string? problem;

    // Drafts, applied on Finish.
    private int difficulty = (int)Difficulty.Normal;
    private int decay = (int)DecayMode.Normal;
    private int climax;
    private float gain = 1f;
    private int anatomy;
    private bool pregnancy;
    private bool carry = true;
    private bool breed;
    private int cycleDay = PregnancyBook.DefaultStartDay;
    private float chance = 1f;
    private int integration;
    private bool startLinks;
    private bool layered = true;
    private bool hud = true;
    private bool hudInScenes = true;
    private bool plateOwn = true;
    private bool platePartners = true;
    private bool moodles;
    private bool countSlappyDps;
    private bool slappyCumOnClimax;
    private string? personality;
    private readonly List<string> traits = [];

    private static float Scale => ImGuiHelpers.GlobalScale;

    public WelcomeWindow(Settings settings, SceneService scene, Balance balance, CummyBridge cummy, BridgeHub bridges,
        ActsService acts, Action openMainWindow)
        : base("欢迎使用 Corruption###CorruptionWelcome", ImGuiWindowFlags.NoCollapse)
    {
        this.settings = settings;
        this.scene = scene;
        this.balance = balance;
        this.cummy = cummy;
        this.bridges = bridges;
        this.acts = acts;
        this.openMainWindow = openMainWindow;
        Size = new Vector2(560, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(480, 440), MaximumSize = new Vector2(1000, 1200) };
    }

    /// Runs every frame, open or not: opens once when a character that still needs it loads. Closing it, with the X or
    /// Later, puts it off until the next login. This can't check every frame: Dalamud calls it before OnClose, so it
    /// would reopen the window the frame after it closed.
    public override void PreOpenCheck()
    {
        if (scene.Engine is not { } engine)
        {
            loadedFor = null;
            return;
        }
        if (engine == loadedFor) return;
        loadedFor = engine;
        Load(engine);
        // A new engine for the same character, as after an import, can bring a save that no longer needs it.
        IsOpen = Welcome.IsNeeded(engine.Save);
    }

    /// From the main window or Settings: open it now, even if put off.
    public void Show()
    {
        if (scene.Engine is { } engine) Load(engine);
        IsOpen = true;
    }

    private void Load(SceneEngine engine)
    {
        var save = engine.Save;
        steps = [Step.Welcome];
        if (save.Setup is null) steps.Add(Step.Profile);
        if (Welcome.NeedsPersona(save)) steps.Add(Step.Persona);
        steps.AddRange([Step.Body, Step.Safety, Step.Display, Step.Done]);
        personality = null;
        traits.Clear();
        index = 0;
        problem = null;
        anatomy = (int)save.Anatomy;
        var p = save.Pregnancy;
        pregnancy = p.Enabled;
        carry = !p.Enabled || p.CanCarry;
        breed = p.Enabled && p.CanBreed;
        chance = (float)p.ChanceFactor;
        integration = settings.Integration;
        startLinks = settings.StartSlappyLinks;
        layered = settings.LayerOnPartnerClimax;
        hud = settings.ShowHud;
        hudInScenes = settings.HudDuringScenes;
        plateOwn = settings.PlateShowOwn;
        platePartners = settings.PlateShowPartners;
        moodles = settings.MoodlesEnabled;
        countSlappyDps = acts.File.CountSlappyDps;
        slappyCumOnClimax = settings.SlappyCumOnClimax;
    }

    public override void Draw()
    {
        using var content = Theme.Content();
        if (scene.Engine is not { } engine)
        {
            Theme.MutedText("请先登录角色再设置 Corruption。");
            return;
        }
        if (engine.IsExcluded)
        {
            Theme.MutedWrapped(MainWindow.ExcludedNotice);
            return;
        }

        DrawProgress();
        var footer = ImGui.GetFrameHeightWithSpacing() + 12f * Scale;
        ImGui.BeginChild("##welcomeStep", new Vector2(0, -footer));
        switch (steps[index])
        {
            case Step.Welcome: DrawWelcome(engine); break;
            case Step.Profile: DrawProfile(); break;
            case Step.Persona: DrawPersona(); break;
            case Step.Body: DrawBody(engine); break;
            case Step.Safety: DrawSafety(); break;
            case Step.Display: DrawDisplay(); break;
            default: DrawDone(engine); break;
        }
        ImGui.EndChild();
        DrawFooter(engine);
    }

    /// One dot per step, the current one filled.
    private void DrawProgress()
    {
        var dl = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var radius = 5f * Scale;
        var gap = 20f * Scale;
        for (var i = 0; i < steps.Count; i++)
        {
            var at = start + new Vector2(radius + i * gap, radius + 2 * Scale);
            var color = i < index ? Theme.Violet : i == index ? Theme.Pink : Theme.Faint;
            dl.AddCircleFilled(at, i == index ? radius + 1.5f * Scale : radius, ImGui.GetColorU32(color), 16);
        }
        ImGui.Dummy(new Vector2(steps.Count * gap, radius * 2 + 8 * Scale));
    }

    private void DrawFooter(SceneEngine engine)
    {
        ImGuiHelpers.ScaledDummy(4f);
        if (problem is { } text) ImGui.TextColored(Theme.Warning, text);
        if (index > 0 && ImGui.Button("上一步")) Move(-1);
        if (index == 0)
        {
            if (ImGui.Button("稍后")) IsOpen = false;
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("下次登录时再次显示。完成设置前，场景不会产生收益。");
        }

        var last = index == steps.Count - 1;
        if (last)
        {
            ImGui.SameLine();
            if (ImGui.Button("直接使用")) Finish(engine, false);
            ImGui.SameLine();
            if (Theme.PrimaryButton(FontAwesomeIcon.ArrowRight, "开始界面教学")) Finish(engine, true);
            return;
        }
        var label = "下一步";
        Theme.AlignRight(Theme.IconButtonWidth(FontAwesomeIcon.ArrowRight, label));
        if (Theme.PrimaryButton(FontAwesomeIcon.ArrowRight, label)) Move(1);
    }

    private void Move(int by)
    {
        problem = null;
        if (by > 0 && steps[index] == Step.Body && pregnancy && !carry && !breed)
        {
            problem = "请至少选择一种怀孕角色，或关闭怀孕功能。";
            return;
        }
        if (by > 0 && steps[index] == Step.Persona && personality is null)
        {
            problem = "请选择一种性格。";
            return;
        }
        index = Math.Clamp(index + by, 0, steps.Count - 1);
    }

    private void Finish(SceneEngine engine, bool startTour)
    {
        var setup = engine.Save.Setup is null
            ? new ProfileSetup
            {
                Difficulty = (Difficulty)difficulty,
                Decay = (DecayMode)decay,
                AutoClimax = climax == 0,
                ArousalGain = Math.Round(gain, 2),
            }
            : null;
        var persona = steps.Contains(Step.Persona) ? new PersonaChoice(personality, traits.ToList()) : null;
        var choices = new WelcomeChoices(setup, (Anatomy)anatomy, new PregnancyChoice(pregnancy, carry, breed, cycleDay, chance), persona);
        if (engine.CompleteWelcome(choices, DateTime.UtcNow) is { } refusal)
        {
            problem = refusal;
            return;
        }

        settings.Integration = integration;
        settings.StartSlappyLinks = startLinks;
        settings.LayerOnPartnerClimax = layered;
        settings.ShowHud = hud;
        settings.HudDuringScenes = hudInScenes;
        settings.PlateShowOwn = plateOwn;
        settings.PlateShowPartners = platePartners;
        settings.SlappyCumOnClimax = slappyCumOnClimax;
        settings.Save();
        if (acts.File.CountSlappyDps != countSlappyDps)
        {
            acts.File.CountSlappyDps = countSlappyDps;
            acts.Save();
        }
        bridges.SetMoodlesEnabled(moodles);
        IsOpen = false;
        openMainWindow();
        if (startTour) TourService.Current?.Start();
    }

    // ── Steps ────────────────────────────────────────────────────────────────

    private void DrawWelcome(SceneEngine engine)
    {
        Theme.CardBox("hello", () =>
        {
            ImGui.SetWindowFontScale(1.3f);
            ImGui.TextColored(Theme.PinkSoft, engine.Save.Setup is null ? "欢迎使用 Corruption" : "有几项新设置");
            ImGui.SetWindowFontScale(1f);
            Theme.MutedWrapped(engine.Save.Setup is null
                ? "两名使用 Corruption 的玩家靠近并播放各自选定的模组动画时，会获得经验和兴奋度。升级可提升堕落阶段，高潮效果可选 Slappy、Cummy 或双联动。所有计算均在本机进行。"
                : Welcome.NeedsPersona(engine.Save)
                    ? "你已完成个人资料设置。现在新增了性格和特质，选定后将和其他资料一起锁定。"
                    : "你已完成个人资料设置。请补充身体特征、怀孕和显示设置。");
        }, stripe: Theme.Pink);

        Theme.CardBox("consent", () =>
        {
            Theme.Heading(FontAwesomeIcon.HandPaper, "开始之前");
            Bullet("仅限年满 18 岁的用户。");
            Bullet("在使用 Corruption 的玩家附近播放动画即视为参与，不会另行弹出确认请求。");
            Bullet($"按安全键（{SafewordName()}）或输入 /corr pause，可立即暂停经验获取、兴奋度增长、玩具和高潮。");
            Bullet("在“附近”页勾选“隐藏自己”或输入 /corr hide，其他玩家便看不到你在使用 Corruption。");
        });
    }

    private void DrawProfile()
    {
        Theme.CardBox("lockNote", () =>
        {
            Theme.Icon(FontAwesomeIcon.Lock, Theme.Warning);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Warning, "完成后将锁定难度与衰减设置，重置资料后才能修改。");
            Theme.MutedWrapped("高潮和兴奋度增长倍率可随时在个人资料页修改。");
        });
        Theme.CardBox("difficulty", () =>
        {
            Theme.Heading(FontAwesomeIcon.Fire, "难度");
            Theme.Choice("difficulty", DifficultyNames, ref difficulty);
            Theme.MutedText(ProfileSetup.Describe((Difficulty)difficulty));
        });
        Theme.CardBox("decay", () =>
        {
            Theme.Heading(FontAwesomeIcon.HourglassHalf, "衰减");
            Theme.Choice("decay", DecayNames, ref decay);
            Theme.MutedText(ProfileSetup.Describe((DecayMode)decay));
            Theme.MutedText("衰减不会让进度低于当前阶段的起点。");
        });
        Theme.CardBox("climax", () =>
        {
            Theme.Heading(FontAwesomeIcon.Heart, "高潮");
            Theme.Choice("climax", ClimaxNames, ref climax);
            Theme.MutedWrapped(climax == 0 ? "兴奋度达到 100 时自动高潮，也可输入 /corr climax 提前触发。" : "默认兴奋度达到 70 可用 /corr climax，达到 100 显示高潮按钮。维持 90 以上蓄力 5 分钟，高潮经验翻倍。");
        });
        Theme.CardBox("gain", () =>
        {
            Theme.Heading(FontAwesomeIcon.Bolt, "兴奋度增长倍率");
            ImGui.SetNextItemWidth(220 * Scale);
            ImGui.SliderFloat("##gain", ref gain, (float)ProfileSetup.MinArousalGain, (float)ProfileSetup.MaxArousalGain, "%.2fx");
            Theme.MutedText($"平稳场景中约需 {100 / (balance.ArousalPerTick * gain) * balance.TickSeconds / 60:0.#} 分钟达到高潮。");
        });
    }

    /// One personality and up to two traits, each with what it gives and what it costs.
    private void DrawPersona()
    {
        Theme.CardBox("personaLock", () =>
        {
            Theme.Icon(FontAwesomeIcon.Lock, Theme.Warning);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Warning, "完成后性格与特质将锁定，直到重置资料。");
            Theme.MutedWrapped("每种性格各有利弊。不想要额外效果可选“随和”。");
        });
        Theme.CardBox("personalities", () =>
        {
            Theme.Heading(FontAwesomeIcon.TheaterMasks, "选择一种性格");
            foreach (var p in PersonaCatalog.Personalities)
            {
                if (ImGui.RadioButton($"{p.Name}##p{p.Id}", personality == p.Id)) personality = p.Id;
                DrawEffects(p);
            }
        });
        Theme.CardBox("traits", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, $"特质：最多 {PersonaCatalog.MaxTraits} 项（已选 {traits.Count} 项）");
            foreach (var t in PersonaCatalog.Traits)
            {
                var on = traits.Contains(t.Id);
                var full = !on && traits.Count >= PersonaCatalog.MaxTraits;
                if (full) ImGui.BeginDisabled();
                if (ImGui.Checkbox($"{t.Name}##t{t.Id}", ref on))
                {
                    if (on) traits.Add(t.Id);
                    else traits.Remove(t.Id);
                }
                if (full) ImGui.EndDisabled();
                if (t.Role != ItemRole.Anyone)
                {
                    ImGui.SameLine();
                    Theme.MutedText(t.Role == ItemRole.Carry ? "(需开启可怀孕)" : "(需开启可使人受孕)");
                }
                DrawEffects(t);
            }
        });
    }

    /// The upside in green and the downside in amber, under a choice.
    private void DrawEffects(PersonaDef persona)
    {
        ImGui.Indent();
        if (persona.Upside.Length == 0) Theme.MutedText("无加成，无惩罚");
        else
        {
            ImGui.TextColored(Theme.Good, $"+ {persona.UpsideFor(integration == 0)}");
            ImGui.TextColored(Theme.Warning, $"- {persona.Downside}");
        }
        ImGui.Unindent();
    }

    private void DrawBody(SceneEngine engine)
    {
        Theme.CardBox("anatomy", () =>
        {
            Theme.Heading(FontAwesomeIcon.User, "身体特征");
            Theme.Choice("anatomy", AnatomyNames, ref anatomy);
            Theme.MutedWrapped("高潮时，对方客户端将按此设置确定起点。选择两者时采用阴茎，未设置时根据模型骨骼推断。");
        });

        Theme.CardBox("pregnancy", () =>
        {
            Theme.Heading(FontAwesomeIcon.Seedling, "怀孕");
            ImGui.Checkbox("开启怀孕功能", ref pregnancy);
            Theme.MutedWrapped("周期为 7 天，默认仅前穴内射可能受孕，可在设置中允许后穴受孕。孕期为 14 天，期间会出现渴求，个人资料中可查看发育情况。可随时在设置中开关。");
            if (!pregnancy) return;

            var pregnant = PregnancyBook.IsConfirmed(engine.Save.Pregnancy);
            if (pregnant) ImGui.BeginDisabled();
            ImGui.Checkbox("我可以怀孕", ref carry);
            ImGui.SameLine();
            ImGui.Checkbox("我可以使人受孕", ref breed);
            if (pregnant)
            {
                ImGui.EndDisabled();
                Theme.MutedText("怀孕期间无法更改角色，请等到分娩后再修改。");
            }
            if (carry && !engine.Save.Pregnancy.Enabled)
            {
                ImGui.SetNextItemWidth(160 * Scale);
                ImGui.SliderInt("今天是周期第几天", ref cycleDay, 1, CycleClock.Length);
                ImGui.SameLine();
                Theme.MutedText(Zh.Phase(CycleClock.PhaseOf(cycleDay).Phase));
            }
            if (carry)
            {
                ImGui.SetNextItemWidth(200 * Scale);
                ImGui.SliderFloat("受孕概率", ref chance, (float)PregnancyBook.MinChanceFactor, (float)PregnancyBook.MaxChanceFactor, "×%.2f",
                    ImGuiSliderFlags.Logarithmic);
                Theme.MutedText($"×1 为默认值：排卵日受孕率最高为 {CycleClock.PhaseOf(5).ConceptionChance:P0}。");
            }
        });
    }

    private void DrawSafety()
    {
        Theme.CardBox("cummy", () =>
        {
            Theme.Heading(FontAwesomeIcon.Tint, "高潮效果与联动");
            Theme.Choice("welcomeIntegration", Settings.Integrations, ref integration);
            if (integration == 2) Theme.MutedWrapped(Settings.BothHint);
            if (integration != 1)
            {
                ImGui.Checkbox("在双人动作中自动发起 DPS", ref startLinks);
                Theme.MutedWrapped("连续 2 秒确认部位后由攻方发起，遵循搭档权限。可在设置中选择允许内射的部位。");
                if (integration == 0) return;
            }
            ImGui.Checkbox("伴侣高潮时为我添加覆盖效果", ref layered);
            Theme.MutedWrapped("伴侣高潮生效时，本机 Cummy 会为离对方生殖器最近的身体部位添加覆盖效果。无需配对，已屏蔽的部位会跳过。怀孕功能需要开启此项。使用 Cummy API 5 时，高潮后还可为伴侣舔净。");
            ImGui.TextColored(cummy.CanLayerSelf ? Theme.Good : Theme.Warning, $"Cummy: {cummy.Status}");
        });
        Theme.CardBox("safeword", () =>
        {
            Theme.Heading(FontAwesomeIcon.HandPaper, "安全词");
            ImGui.TextUnformatted($"{SafewordName()}，或 /corr pause");
            Theme.MutedWrapped("立即停止场景经验、兴奋度、高潮和玩具，并告知附近玩家你已暂停。输入 /corr resume 继续。可在设置中更改按键。");
        });
        Theme.CardBox("hide", () =>
        {
            Theme.Heading(FontAwesomeIcon.EyeSlash, "隐私");
            Theme.MutedWrapped("只有通过 Lightless 等服务与你同步且使用 Corruption 的玩家才能看到你的等级、兴奋度和怀孕状态。在“附近”页隐藏自己后，他们也看不到你，场景收益将暂停。");
        });
    }

    private void DrawDisplay()
    {
        Theme.CardBox("display", () =>
        {
            Theme.Heading(FontAwesomeIcon.Eye, "显示方式");
            ImGui.Checkbox("显示 HUD", ref hud);
            ImGui.SameLine();
            ImGui.Checkbox("场景中始终显示", ref hudInScenes);
            Theme.MutedText("小窗口显示等级、兴奋度和场景。输入 /corr hud 切换显示。");
            ImGui.Checkbox("在我的名牌上方显示文字", ref plateOwn);
            ImGui.SameLine();
            ImGui.Checkbox("其他玩家名牌上方", ref platePartners);
            Theme.MutedText("显示阶段、等级和兴奋度，仅同步的 Corruption 用户可见。");
            ImGui.Checkbox("通过 Moodles 显示我的状态", ref moodles);
            Theme.MutedWrapped("向同步且使用 Moodles 的玩家显示兴奋、标记、怀孕等状态。需在 Moodles 开启“允许其他插件”。");
            if (moodles)
                Theme.MutedWrapped(settings.MoodlesShowEffects
                    ? "还会显示道具（包括助孕和避孕）、赦免和疲劳，可在设置中单独关闭。"
                    : "已关闭道具、赦免和疲劳的显示。");
        });
        if (integration != 1) Theme.CardBox("slappy", () =>
        {
            Theme.Heading(FontAwesomeIcon.Plug, "Slappy 联动（可选）");
            ImGui.Checkbox("将 Slappy DPS 互动计入进度", ref countSlappyDps);
            Theme.MutedWrapped($"与 {balance.SceneRangeYalms:0.#} 星码内的搭档建立 DPS 连接后，无需对方安装 Corr。本机 DPS 速度大于 0 时获得全额周期经验，速度为 0 时获得一半。普通双人动作不重复计数。");
            Theme.MutedWrapped(MainWindow.PlappySoloHint);
            Theme.MutedWrapped("在 Slappy 的 DPS 菜单中选择对自己操作时，速度大于 0 可获得一半周期经验，与普通单人动作共用每日额度。速度为 0 时不计时，也没有 DPS 收益。");
            ImGui.Checkbox("自身高潮时同步触发 Slappy 高潮", ref slappyCumOnClimax);
            Theme.MutedWrapped("联动会提前触发 Slappy 预热，双人 DPS 可能带动整个互动组的动画。预热发出后无法撤回，请先和搭档确认。");
            Theme.MutedWrapped("点击“完成”后生效。之后可分别在“动作”和“设置 → 同时高潮”中修改。");
        }, stripe: Theme.Pink);
        Theme.MutedWrapped("阶段外观和 Intiface 玩具可在设置的对应分类中调整。");
    }

    private void DrawDone(SceneEngine engine)
    {
        Theme.CardBox("summary", () =>
        {
            Theme.Heading(FontAwesomeIcon.Check, "准备就绪");
            if (engine.Save.Setup is null)
            {
                Line("难度", DifficultyNames[difficulty]);
                Line("衰减", DecayNames[decay]);
                Line("高潮", ClimaxNames[climax]);
                Line("兴奋度增长倍率", $"{gain:0.##}x");
            }
            if (steps.Contains(Step.Persona))
            {
                Line("性格", PersonaCatalog.FindPersonality(personality)?.Name ?? "未选择");
                Line("特质", traits.Count == 0 ? "无" : string.Join(", ", traits.Select(id => PersonaCatalog.FindTrait(id)?.Name ?? id)));
            }
            Line("身体特征", AnatomyNames[anatomy]);
            Line("怀孕", !pregnancy ? "关闭" : carry && breed ? "可怀孕和使人受孕" : carry ? "可怀孕" : "可使人受孕");
            Line("高潮效果", Settings.Integrations[integration]);
            if (integration != 0) Line("伴侣添加覆盖效果", layered ? "开启" : "关闭");
            Line("HUD 与名牌", $"{(hud ? "HUD" : "不显示 HUD")}, {(plateOwn ? "个人文字开启" : "个人文字关闭")}");
            Line("Moodles", moodles ? "开启" : "关闭");
            if (integration != 1) Line("Slappy 联动", $"DPS 计数{(countSlappyDps ? "开启" : "关闭")}，高潮同步{(slappyCumOnClimax ? "开启" : "关闭")}");
        }, stripe: Theme.Good);
        Theme.MutedWrapped("下一步：在“动作”页勾选要计入的文件夹与模组，然后在使用 Corruption 的玩家附近播放动画。");
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static void Bullet(string text)
    {
        Theme.Icon(FontAwesomeIcon.Heart, Theme.PinkSoft);
        ImGui.SameLine();
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
    }

    private static void Line(string label, string value)
    {
        Theme.MutedText(label);
        ImGui.SameLine(170 * Scale);
        ImGui.TextUnformatted(value);
    }

    private string SafewordName()
    {
        var parts = new List<string>();
        if (settings.SafewordCtrl) parts.Add("Ctrl");
        if (settings.SafewordShift) parts.Add("Shift");
        if (settings.SafewordAlt) parts.Add("Alt");
        parts.Add(settings.SafewordKey.ToString());
        return string.Join("+", parts);
    }
}
