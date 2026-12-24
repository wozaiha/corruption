namespace Corruption.Core;

/// One release's notes, as players read them.
public sealed record ChangelogEntry(string Version, IReadOnlyList<string> Notes);

/// What changed in each release, shown once after an update. Add the new release at the top of Entries, with the
/// version it ships as in Corruption.csproj.
public static class Changelog
{
    public static readonly IReadOnlyList<ChangelogEntry> Entries =
    [
        new("0.4.2.3",
        [
            "开启“Slappy DPS互动视为计数”后，只有在本机检测到双方都在播放有效动画时，DPS 互动才会计入双人收益。普通待机、原版静止姿势和暂停的动画不计入 DPS 收益。普通动画仍按原有规则独立判断，两种方式不会重复结算。",
        ]),
        new("0.4.1.0",
        [
            "羁绊：现在可同时与最多 3 名玩家缔结羁绊。每段羁绊按共同互动时长独立升级，效果仅对对应伴侣生效。原有羁绊等级保留。旧版本只能识别第一段羁绊，其他伴侣请同步更新，以免羁绊被解除。",
        ]),
        new("0.4.0.2",
        [
            "选择落点：场景中高潮后，可在 10 秒内选择伴侣身上或体内的部位。由对方的 Cummy 应用，并遵守对方的屏蔽设置。未选择或对方版本较旧时，仍按双方身体位置决定。单人时可选择自己身上的部位。可在设置的 Cummy 区域关闭。",
        ]),
        new("0.4.0.0",
        [
            "种族限制：拉拉菲尔族及显示为该种族的角色不再参与互动。进度仍会保留，可导出。",
            "接触信息：场景卡片现在显示部位、深度及速度。仅在本机分析双方骨骼，双方都需要 IVCS。缺少骨骼时不影响原有场景功能。可在“设置 → 窗口”关闭。",
            "内射：深度插入时，即使尖端已越过入口较远，高潮仍能正确判定为体内。",
            "玩具：每件设备均可跟随双方动作、兴奋度或两者中的较强值，支持单独开关、范围、响应和测试。高潮时可使用脉冲模式。默认在战斗中停止，可在设置中关闭此选项。",
            "节奏：每分钟 20 次起加快兴奋度增长，60 次时最高加成 30%。慢节奏不受惩罚。",
            "目标：首次识别到双方接触后，新增两项每日目标和两项每周目标。新增满口、深入其中、冲击钻、形影不离以及一项隐藏成就，均附带称号。",
            "同时高潮：用“即将高潮”告知对方，或邀请对方在 10、20 或 30 秒后同时高潮。双方均须更新，对方接受后才会开始，任何一方或安全键均可取消。可在场景卡片、HUD 或通过 /corr close 与 /corr together 操作。设置中可拒收邀请。",
            "快捷操作：设置中可为高潮、即将高潮、HUD、主窗口及清屏分配按键，也可在服务器信息栏显示兴奋度。默认关闭。",
            "清屏：输入 /corr clear 隐藏本机插件界面，再次输入即可恢复。场景仍会继续，其他玩家仍可见你。要对其他人隐藏自己，请使用 /corr hide。",
        ]),
        new("0.3.9.0",
        [
            "存档：进度完整写入磁盘后才替换旧文件，降低崩溃或断电造成的丢档风险。",
            "每日备份：保留最近 7 天的备份。存档损坏或丢失时，自动载入最近的有效备份并提示日期。",
            "导入导出：设置中新增“备份”。可将当前角色进度导出至指定文件。导入前会预览变动并备份当前进度。新角色也能从初始设置界面导入。",
        ]),
        new("0.3.8.0",
        [
            "罪币：新增消费途径。物品价格上调约四分之一，升级、目标和同时高潮的奖励略有减少。签到和场景时长的奖励不变。",
            "商店称号：现有 10 个，价格为 400 至 10,000 罪币。新增罪人、异端（重抽半价）、交际花（场景罪币 ×1.4）、亵渎者（延长物品效果）和堕天使（放纵降价，需一星）。不洁者售价最高。已购买的称号永久保留。",
            "放纵：在商店升级，每阶增加 2% 场景经验。费用逐级提高，转生后重置。",
            "目标：可重抽尚未完成的每日目标。每天首次花费 40 罪币，之后每次翻倍。",
            "赦免：启用衰减后可用 200 罪币换取 3 天免衰减，最多累计 14 天。结束后重新计算衰减等待时间。",
            "“一掷千金”现在需要累计消费 3,000 罪币，已获得的玩家不受影响。",
        ]),
        new("0.3.7.0",
        [
            "Cummy：改进躺卧及弯腰时的落点判断，不再只适用于站立姿势。",
            "Cummy：靠近嘴部时优先判定为面部，避免落在背部。",
            "Cummy：伴侣未设置身体特征且阴茎隐藏时，以阴道为起点。",
        ]),
        new("0.3.6.9",
        [
            "欢迎向导：点击关闭或“稍后”可关闭至下次登录。也可从设置中重新打开。",
        ]),
        new("0.3.6.8",
        [
            "怀孕：孕期可修改“我可以使人受孕”。“我可以怀孕”在孕期保持锁定。",
        ]),
        new("0.3.6.7",
        [
            "动作：现在可以识别伴侣通过 BypassEmote 播放的动作，正常计算本机收益。",
        ]),
        new("0.3.6.6",
        [
            "动作：支持识别 BypassEmote 复制到其他种族共用基础文件的动画。",
        ]),
        new("0.3.6.5",
        [
            "动作：通过 BypassEmote 将已选模组动画复制到另一动作后播放，也可计入进度。",
        ]),
        new("0.3.6.4",
        [
            "动作：场景没有收益时，卡片始终提供“复制详情”，方便反馈检测情况。",
        ]),
        new("0.3.6.3",
        [
            "动作：已选动画未计入时，场景卡片会说明原因，“复制详情”中也会包含诊断信息。",
            "更新记录：即使测试版已将较新版本标为已读，更新后仍会显示记录。",
        ]),
        new("0.3.6.2",
        [
            "Moodles：副本结束或状态被清除后，插件会在数秒内自动恢复状态。",
        ]),
        new("0.3.6.1",
        [
            "Moodles：怀孕状态会显示父亲名字，能看到该状态的玩家也会看到名字。",
            "孕肚：在“设置 → 怀孕”中选择 Glamourer 设计或 Penumbra 模组。确认怀孕时应用，分娩后移除。",
            "开启阶段外观时，对应孕期的专属外观优先于普通孕肚外观。",
            "更新记录：每次更新后显示一次，也可随时输入 /corr changelog 查看。",
        ]),
    ];

    /// The newest release with notes.
    public static string Latest => Entries[0].Version;

    /// The releases newer than the last one seen, newest first. With nothing seen yet, or a seen release newer than any
    /// here (left by a test build), just the newest.
    public static IReadOnlyList<ChangelogEntry> Unseen(string? lastSeen)
    {
        if (!System.Version.TryParse(lastSeen, out var seen) || seen > System.Version.Parse(Latest)) return [Entries[0]];
        return Entries.Where(e => System.Version.Parse(e.Version) > seen).ToList();
    }
}
