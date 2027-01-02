#if DEBUG
using System;
using System.Linq;
using Corruption.Core;
using Dalamud.Bindings.ImGui;

namespace Corruption.Windows;

public sealed partial class MainWindow
{
    // Keep release-specific checks here. Changing the expected result reopens just that check.
    private sealed record FocusCheck(string Name, DebugGroup Group, string Panel, string Steps)
    {
        public string Key { get; } = Name + " · " + Steps;
    }

    private static readonly FocusCheck[] CurrentChecks =
    [
        new("身体特征自动识别", DebugGroup.Scene, "debugDetection",
            "切换身形并核对模型文件、命中骨骼和生效结果。换上遮挡衣物后保留上次识别，手动选择优先，切回自动后恢复识别。公开身份标签应保持不变。"),
        new("仅自身释放", DebugGroup.Slappy, "debugHeart",
            "退出沙盒，开启高潮联动和仅自身释放。确认单人、双人均不预热，高潮时只提交自身释放。已预热后切换不会重复提交。"),
        new("攻方道具特效对比", DebugGroup.Visuals, "debugVfxCandidates",
            "副本外开启 Moodles，依次选雄风正盛、重振旗鼓、双倍剂量、余火未熄。对比 1 和 2，移动、转身检查跟随、遮挡及拖影。4 秒后预览状态应移除。同步玩家可能看到。"),
        new("攻方道具图标与文案", DebugGroup.Visuals, "debugMoodlesVfx",
            "关闭按特效去重，逐一预览四种攻方状态。核对图标、中文说明，重振旗鼓和双倍剂量应显示剩余 2 次。"),
        new("攻方奖励与去重", DebugGroup.Slappy, "debugIpc",
            "退出沙盒，用 Slappy 0.2.83+ 验证主动方前穴、后穴基础奖励各 25 XP，口部不给。同一搭档 15 秒内重复上报不追加奖励、不扣次数。"),
        new("攻方经验叠加", DebugGroup.Rewards, "debugXp",
            "退出沙盒，个人经验倍率 ×1。雄风药剂与双倍剂量合用，单次主动内射奖励 100 XP、计 2 次；再佩戴倾囊相授 III 应为 175 XP。排除周期收益和成就奖励。"),
        new("攻方道具消耗", DebugGroup.Character, "debugEffects",
            "退出沙盒。重振旗鼓只在不应期内生效并扣 1 次。双倍剂量每次有效结算扣 1 次，耗尽移除。发情补剂每次加 15 点兴奋度，上限 100。"),
        new("攻方称号与成就", DebugGroup.Character, "debugTitles",
            "核对倾囊相授三阶与旧称号深入其中、前后兼顾与旧称号双管齐下能区分。退出沙盒后，同一搭档 30 分钟内前后两处触发前后兼顾，10 分钟内重复同一处触发满上。"),
        new("Slappy 落点与身体配置", DebugGroup.Slappy, "debugIpc",
            "退出沙盒。攻方在 Corr 中仅配置阴道时，核对 Dps.Live.Came 前后穴仍按受方允许的部位计入。关闭对应接收开关后不计入，攻方未开启使人受孕时不判定受孕。"),
        new("Slappy 事件去重", DebugGroup.Slappy, "debugIpc",
            "退出沙盒。先收到 Corr 或反射判为外射，再收到 Dps.Live.Came 时应补记落点。已记入的落点在 15 秒内收到重复 IPC 不再追加，旧版仍可结算。"),
        new("Slappy 落点与经验冷却", DebugGroup.Rewards, "debugXp",
            "退出沙盒。同一搭档两次明确落点间隔 15～59 秒，应计入两次成就进度，高潮和内射经验各发一次。各自冷却满 60 秒后再次发奖。"),
        new("孕腹兼容性提示", DebugGroup.Bones, "debugBelly",
            "在设置 → 怀孕预览足月孕腹，换装核对专用腹骨、下腹骨、普通骨架及衣物穿模提示。暂停或等待加载时不应误报缺骨。"),
        new("孕腹预览与 Customize+", DebugGroup.Bones, "debugBelly",
            "在设置 → 怀孕预览足月效果，切页检查恢复。选用专用预设，真实进度下核对分孕期切换以及手动开启的预设不被关闭。"),
        new("求欢中与名牌", DebugGroup.Scene, "debugSimulator",
            "沙盒中勾选扶她、女性，再选求欢中和自由使用。核对附近列表、名牌、邀请和 {body} 显示女性/扶她，{tags} 保留两个状态。取消全部身份后只隐藏身份。"),
        new("互动邀请与回应", DebugGroup.Scene, "debugSimulator",
            "沙盒中模拟邀请，检查忽略、20 秒超时、屏蔽与解除。先发出邀请再模拟回应，应仅提示对方愿意，不自动启动动作或 DPS。沙盒内不外发。"),
        new("传送后恢复 Moodles", DebugGroup.Plugins, "debugPlugins",
            "开启 Moodles 联动并添加自己的状态，跨区后核对缺失状态恢复。手动删单项、切换角色和关闭联动时不应恢复。"),
        new("五人羁绊", DebugGroup.Character, "debugProgress",
            "验证羁绊与申请合计可达 5 人，第 6 人被拒绝。新客户端可读取五人标签，旧版仅可读取三人以内。"),
        new("调试导航与快照", DebugGroup.Overview, "debugOverview",
            "切换宽窄窗口，搜索并定位到 Slappy 或家庭分栏。暂停读数并复制，核对场景仍在计时，恢复后数据更新。切换沙盒不应保留旧快照。"),
        new("实时收益与首次补发", DebugGroup.Rewards, "debugXp",
            "连续播放满 10 秒，对比首次和下一秒。每秒经验不含首次奖励，倍率不变时两次速率相同。"),
        new("Slappy 分栏复制", DebugGroup.Slappy, "debugIpc",
            "暂停原始 IPC 后切换连接。复制诊断应保留原读数，复制完整 SLP 诊断应包含最新连接和体液数据。"),
        new("家庭分栏与快捷跳转", DebugGroup.Family, "debugPregnancy",
            "开启沙盒后模拟受孕，检查孕期进度、产检、渴求和分娩按钮。用快捷按钮跳到骨骼和动作分栏，退出沙盒确认真实进度不变。"),
    ];

    private static readonly FocusCheck[] FocusChecks =
    [
        .. CurrentChecks,
        new("存档与沙盒", DebugGroup.Character, "debugProgress",
            "先备份配置。旧档保存后重载两次，核对角色、家庭和物品。沙盒内改等级再退出，真实进度应不变。"),
        new("Slappy 护理请求", DebugGroup.Slappy, "debugClean",
            "双方关闭沙盒，距离不超过 3 星码。高潮后两分钟内点按自动选择、悬停选部位。分别试拒绝、超时、自动接受，未接受时不得清理或发奖。"),
        new("体表分批清理", DebugGroup.Slappy, "debugClean",
            "在同一部位积累超过 50 分。新附着物先清，液滴 1 分、液丝 4 分。跨区液丝整条移除，最多 53 分。核对双方回执和残留提示。"),
        new("体内清理与重复奖励", DebugGroup.Slappy, "debugClean",
            "前后分别测试，每次最多减少 50 单位，不触发排出演出。紧接着重新填充应能识别。重复护理只在首次成功时增加经验、羁绊和任务计数。"),
        new("体液倍率与覆盖成就", DebugGroup.Slappy, "debugFluid",
            "默认倍率下，25 单位前穴加成 6%、后穴 5.25%，清空降至零。核对面部 15 分、覆盖经验 60 秒冷却和磁石计数。同一次填充与高潮不得重复结算。"),
        new("孕腹曲线与恢复", DebugGroup.Bones, "debugBelly",
            "自动模式、尺寸 100%、方向归零。五种身形分别预览 25%、50%、75%、100% 和双胞胎。观察腰背、臀部、衣物和接缝。结束后应恢复。"),
        new("设置页模型预览与 NEW 标识", DebugGroup.Bones, "debugBelly",
            "在设置 → 怀孕开启新生儿显示，站立预览襁褓和宠物，调节尺寸。停止、切页、关窗后模型应回收，正式分娩时不可预览。检查窄窗口中 NEW 不遮挡按钮和提示。"),
        new("抚摸掌心位置", DebugGroup.Bones, "debugBelly",
            "分别在孕早期、晚期点击测试抚摸。正面看右手掌心应围绕腹部中线画圈，手腕略靠右臂一侧。侧面检查悬空、穿模及结束后手臂恢复。"),
        new("远端孕腹与姿势", DebugGroup.Bones, "debugPeerBelly",
            "关闭沙盒，核对新旧标签及对方孕腹。默认尺寸、孕期过半时，双胞胎同步标签应为 G1|38。抚摸、躺姿结束或切换目标后应恢复骨骼。"),
        new("联动切换与深度", DebugGroup.Slappy, "debugSlappy",
            "Slappy 启用时优先接管，关闭 DPS 仍保留。停用 Slappy 后检查 Cummy 接管。核对深度厘米数、骨骼回退和连接短暂中断。"),
        new("多文件夹动作", DebugGroup.Scene, "debugDetection",
            "在动作页选两个文件夹，各播放一个动作。核对识别、手动排除和单人额度。"),
        new("蓄力与整场同步", DebugGroup.Scene, "debugTimeline",
            "分别让蓄力者先满和后满。锁定期间不应提前结算，释放后只结算一次。"),
        new("多人场景与舞台", DebugGroup.Rewards, "debugAudience",
            "第三人加入再退出，核对人数去重、共同高潮冷却、舞台旁观额度及经验。"),
        new("每日和每周刷新", DebugGroup.Character, "debugGoals",
            "核对每日北京时间 23 点、周二 16 点的倒计时，检查护理日常、周常与清洁队进度。"),
        new("孕期与家庭", DebugGroup.Family, "debugPregnancy",
            "沙盒内核对孕吐、胎动、产检、双胞胎、命名及家庭编辑。实机另测父亲、羁绊和其他玩家的抚摸权限。"),
        new("分娩与泌乳", DebugGroup.Family, "debugLabour",
            "检查互动和自动分娩、新生儿模型回收、排乳及胀痛。关闭沙盒后验证协助权限，有 DPS 连接时挤压动作应被阻止。"),
        new("道具增益与互斥", DebugGroup.Character, "debugEffects",
            "沙盒内分别模拟催情剂和麻痹膏。无其他道具时兴奋倍率应为 ×1.5 和 ×0.6，后者替换前者。输入 0 后恢复 ×1。"),
        new("道具续期与消耗", DebugGroup.Character, "debugItems",
            "沙盒内实际使用限时道具和计次道具。核对背包扣减、重复使用后的剩余时间或次数，耗尽或到期后加成应消失。"),
        new("孕期经验加成", DebugGroup.Rewards, "debugXp",
            "检查结算明细的孕期加成。已确认怀孕时，中期被旁观或多人场景 ×1.1，晚期与父亲或羁绊搭档 ×1.15。不满足条件时为 ×1。"),
        new("泌乳与胀痛倍率", DebugGroup.Family, "debugMilk",
            "固定动作和其他增益，对比兴奋增长。泌乳时 ×1.1，满量且当天未排乳跨过北京时间 23 点后为 ×0.9，排乳后恢复 ×1.1。"),
        new("闲置衰减与同步保护", DebugGroup.Scene, "debugTimeline",
            "默认配置下离开场景，兴奋度衰减间隔应在闲置 60 秒后由 30 秒变为 6 秒，切换时不应突降。另测整场同步满值等待期间不衰减。"),
        new("Moodles 道具与显示开关", DebugGroup.Character, "debugEffects",
            "退出沙盒并开启 Moodles。核对道具倒计时、次数和疲劳。关闭「显示道具效果、赦免和疲劳」后基础状态仍在，实际增益不变。隐藏角色或关闭总开关后仅清除 Corr 状态。"),
        new("Moodles 体表与磁石", DebugGroup.Slappy, "debugFluid",
            "退出沙盒。核对 Slappy 覆盖 1、10、25、50、100 分换档，左右肢体合并。同档同部位不重播。切换 Cummy 后恢复层数，两种模式分别核对体液磁石描述。"),
        new("Moodles 体内状态", DebugGroup.Slappy, "debugFluid",
            "退出沙盒。分别触发有效的前穴、后穴和双穴内射，再逐处清空，核对状态描述和移除时机。仅手动增加储量不触发内射状态。"),
        new("Moodles 蓄力与舞台", DebugGroup.Visuals, "debugMoodlesVfx",
            "关闭按特效去重，预览蓄力中、满蓄力和表演中。核对满蓄力的人形光晕和表演中的金色聚光灯。退出沙盒后核对蓄满时替换、释放或耗尽后移除，舞台开关独立生效。"),
        new("Moodles 孕期与泌乳", DebugGroup.Visuals, "debugMoodlesVfx",
            "退出沙盒。秘密怀孕不提前显示。孕早期缓解后，蓝色疗愈图标应替换孕吐，临产替换孕期。产后核对泌乳中、乳汁充盈、胀痛和排乳后恢复，互斥状态不叠加。"),
        new("Moodles 实装特效", DebugGroup.Visuals, "debugVfxCandidates",
            "播放各组现用效果。泌乳中为上身爱心，乳汁充盈为胸前短闪，表演中为小型音符，满蓄力为全身短闪，孕吐缓解和易孕期均为治疗光环。另测泌乳转充盈时效果切换。"),
        new("Moodles 候选特效对比", DebugGroup.Visuals, "debugVfxCandidates",
            "副本外低音量测试。先播放现用，再逐个试候选。重点看胀痛和泌乳的胸口位置、登台音符高度、转身拖影。反馈时复制用途和资源名。"),
        new("Moodles 特效位置与回收", DebugGroup.Visuals, "debugMoodlesVfx",
            "副本外关闭按特效去重，分别预览燥热难耐、感官迟钝和即将分娩。转身、移动检查爱心、冰晶和腹部光环的位置。预览状态 4 秒后消失，正式状态保留。同步玩家可能看到。"),
        new("Slappy 用力与排乳特效", DebugGroup.Visuals, "debugMilkFx",
            "退出沙盒和 GPose，开启 Slappy Cum 并配置前穴。两个测试按钮各播一次，不推进分娩或扣储量。排乳测试会结束现有泌乳循环。再分别切换开关，用实际事件检查是否只触发一次。"),
        new("Slappy 挤压动作保护", DebugGroup.Visuals, "debugMilkFx",
            "退出沙盒，开启手动排乳挤压。空闲时测试自身动作，约 4 秒后自动结束。已有 DPS 连接时应提示并跳过，原连接不受影响。"),
        new("分娩音效（Windows）", DebugGroup.Visuals, "debugLabourAudio",
            "仅用 Penumbra 映射低音量试听宫缩、用力和出生。检查跟随播放、临时映射回收与重载后关闭。映射不可用时应跳过播放并提示。"),
        new("引导、名牌与界面", DebugGroup.Plugins, "debugTags",
            "检查首次引导和设置跳转、名牌等级及子女数。切换调试分类并重载，确认清单勾选保留、定位能打开对应分栏。"),
        new("接口与同步", DebugGroup.Plugins, "debugApi",
            "运行 API 自检。实机核对 IPC v3、SimpleHeels 请求与回执，沙盒不得向搭档发送请求。")
    ];

    private int focusGroup;
    private bool focusPending;
    private static readonly string[] FocusStates = ["待测试", "已通过", "有问题"];

    private void DrawDebugFocus()
    {
        var done = settings.DebugChecks;
        var issues = settings.DebugIssues;
        var count = FocusChecks.Count(c => done.Contains(c.Key));
        var failed = FocusChecks.Count(c => issues.Contains(c.Key));
        if (!ImGui.CollapsingHeader($"本次重点测试内容　{count}/{FocusChecks.Length}　问题 {failed}###debugFocus")) return;
        ImGui.SetNextItemWidth(116 * Scale);
        ImGui.Combo("##focusGroup", ref focusGroup, FocusGroups, FocusGroups.Length);
        ImGui.SameLine();
        ImGui.Checkbox("仅未测", ref focusPending);
        ImGui.SameLine();
        bool Matches(FocusCheck c) => focusGroup switch
        {
            0 => true,
            1 => CurrentChecks.Contains(c),
            2 => !CurrentChecks.Contains(c),
            _ => (int)c.Group == focusGroup - 3,
        };
        if (ImGui.SmallButton("复制未测项"))
            ImGui.SetClipboardText(string.Join("\n", FocusChecks.Where(c => Matches(c) && !done.Contains(c.Key) && !issues.Contains(c.Key)).Select(c => c.Key)));
        var lines = Math.Clamp((int)(ImGui.GetContentRegionAvail().Y / ImGui.GetTextLineHeightWithSpacing() * .33f), 3, 9);
        if (BeginLivePanel("##debugFocusChecks", lines))
        {
            var any = false;
            foreach (var check in FocusChecks)
            {
                var state = done.Contains(check.Key) ? 1 : issues.Contains(check.Key) ? 2 : 0;
                if (!Matches(check) || focusPending && state != 0) continue;
                any = true;
                ImGui.PushID(check.Name);
                ImGui.SetNextItemWidth(94 * Scale);
                if (ImGui.Combo("##result", ref state, FocusStates, FocusStates.Length))
                {
                    done.RemoveWhere(k => !FocusChecks.Any(c => c.Key == k));
                    issues.RemoveWhere(k => !FocusChecks.Any(c => c.Key == k));
                    done.Remove(check.Key);
                    issues.Remove(check.Key);
                    if (state == 1) done.Add(check.Key);
                    if (state == 2) issues.Add(check.Key);
                    settings.Save();
                }
                ImGui.SameLine();
                if (ImGui.SmallButton("定位")) JumpDebug(check.Panel);
                ImGui.SameLine();
                ImGui.TextColored(state == 2 ? Theme.Danger : state == 1 ? Theme.Good : Theme.Text, check.Name);
                if (ImGui.IsItemHovered()) ImGui.SetTooltip(DebugGroups[(int)check.Group]);
                Theme.MutedWrapped(check.Steps);
                ImGui.PopID();
            }
            if (!any) Theme.MutedText("当前筛选下没有测试项。");
        }
        ImGui.EndChild();
    }

    private void DrawCleanDiagnostics(SceneEngine engine) => DrawReadings("clean", 8, r => CollectCleanDiagnostics(r, engine));

    private void CollectCleanDiagnostics(DebugReadout r, SceneEngine engine)
    {
        r.Add(scene.Sandbox ? "沙盒不发送请求，也不修改 Slappy 数据。"
            : !scene.UseSlappy ? "当前未使用 Slappy。" : "双方需启用新版 Corr、Slappy 和标签同步。");
        if (engine.Cleaning is { } window && window.Until > DateTime.UtcNow)
            r.Add($"{window.Partner.Name} · 建议{CleanTag.Name(window.Suggested)} · 剩余 {(window.Until - DateTime.UtcNow).TotalSeconds:0} 秒 · {(window.Paid ? "已结算" : "待首次成功")}");
        if (scene.PendingClean is { } ask) r.Add($"{ask.Peer.Name} 请求清理{CleanTag.Name(ask.Tag.Part)}，请在主页确认。");
        r.Add(scene.CleanWaiting ? "正在等待搭档回执…" : scene.CleanStatus ?? "暂无发出请求的回执");
        r.Add(engine.SlappyFillStatus);
        r.Add(FluidDetails(engine.FluidBonus));
        if (engine.Coverage is { } skin) r.Add($"体表同步快照 {skin.Score} 分 · 液滴 {skin.Blobs} · 液丝 {skin.Strands}");
    }
}
#endif
