# Corruption 中文版

**仅限 18 岁以上玩家使用。** 本仓库基于 [RaylaPetal/Corruption](https://github.com/RaylaPetal/corruption)，在 `zh-cn` 分支维护中文界面、提示、状态描述和以下新增功能。

## 安装中文版

1. 在游戏中输入 `/xlsettings`，打开「实验性功能」，将下面的地址添加到「自定义插件仓库」并保存。

   ```text
   https://raw.githubusercontent.com/wozaiha/corruption/zh-cn/repo.json
   ```

2. 输入 `/xlplugins`，搜索并安装 **Corruption**。中文界面默认生效，无需切换语言。
3. 输入 `/corr` 完成角色设置。普通动作在「动作」页勾选对应的 Penumbra 模组。双人互动需要双方安装 Corruption、Penumbra 和 SimpleHeels，并通过 Lightless 等服务互相同步。

也可以从 [中文版发布页](https://github.com/wozaiha/corruption/releases/latest) 下载 `Corruption.zip`。遇到中文版特有的问题，请在[本仓库提交反馈](https://github.com/wozaiha/corruption/issues)。

## 中文版新增功能

以下路径均从 `/corr` 主窗口开始。**Slappy 动作计数、Slappy 高潮联动和整场同步可以独立使用**。只想与搭档持续同步时，无需安装 Slappy。

### 经验和兴奋度如何结算

保持同一动作和搭档连续 10 秒，首次结算会一次发放这 10 秒的收益。之后每秒结算一次，普通双人场景每秒基础经验为 0.6，基础兴奋度增加 0.15。中断、更换动作或搭档会重新开始验证，已获得的收益保留。单人动作和 Slappy DPS 也遵循这条规则。羁绊、罪币和目标进度仍按原周期结算。

### 将 Slappy DPS 互动计入进度

中文版 0.4.2.8 已适配 [SlappyGrabby](https://github.com/CandyAppleUwU/SlappyGrabby) 0.2.13.0。首次设置时，可以在「显示方式」下方的「Slappy 联动」卡片分别开启 DPS 计数和高潮同步。两项默认关闭，点击「完成」后生效。

在 Slappy 中启用 DPS，然后在 Corruption 的 **动作 → Slappy DPS 联动** 勾选「将 Slappy DPS 互动计入进度」。此设置只影响本机。双方都想获得收益时，请各自开启。

| 互动方式 | 本机 DPS 速度大于 0 | 本机 DPS 速度为 0 |
|---|---|---|
| 单人，在 Slappy 的 DPS 菜单中选择对自己操作 | 50% 周期经验 | 无 DPS 收益，不消耗单人额度 |
| 双人，与 3 星码内使用 Corruption 的搭档建立 DPS 连接 | 100% 周期经验 | 50% 周期经验 |

仅打开 DPS 开关不会计数。建立连接后无需另选动作模组。经验比例取决于本机 Slappy 的 DPS 速度设置，其他插件暂停动画不会改变该比例。普通双人动作满足条件时仍获全额经验，同一周期只结算一次。

**单人播放 Plappy 动画时**，请在「动作」页勾选对应的文件夹和动画模组，再勾选模组旁的「单人时计入」。仅播放动画不会自动建立单人 DPS 连接。普通单人动作与单人 DPS 共用每日额度，默认 45 分钟。

### 整场同步高潮

1. 双方更新至中文版 **0.4.2.9 或更高版本**，在 **设置 → 同时高潮** 确认已勾选「允许伴侣提出同时高潮请求」（默认开启）。
2. 进入双人场景后，从 **个人资料 → 场景卡片 → 整场同步** 发出邀请，也可点击 HUD 上的「整场同步」。搭档点击「接受整场同步」（HUD 上为「接受」）或输入 `/corr together` 接受。
3. 每轮双方都达到各自的手动高潮门槛并结束恢复期后，只要有一方预计在 14 秒内达到 100（或已经达到），就会开始 **14 秒倒计时**。双方各自在本机按当前增量和下一次结算时间预测，互相发送就绪信号，无需共享增长倍率。

先达到 100 的一方会保持满值，等待搭档就绪。**等待不限时**，场景满足计数条件时经验照常结算。发起方通知倒计时结束时间，倒计时开始后不再随预测变动。双方到点各自复查手动门槛，仍符合条件就结算，不要求两人都满 100。通知迟到时可补触发，错过一轮仍可继续下一轮。场景或同步信号中断的容忍时间为 15 秒。任何一方都可点击「结束整场同步」或输入 `/corr together` 取消。暂停、隐藏、更换搭档、场景结束或持续断联也会解除同步。

只想同步一次时，点击旁边的「单次同步」即可。时长由「单次同步倒计时」设置决定，可选 10、20 或 30 秒，默认 20 秒。没有待处理邀请或进行中的同步时，`/corr together` 发起的也是单次邀请。

### 自身高潮时同步触发 Slappy 高潮

在 **设置 → 同时高潮** 勾选「自身高潮时同步触发 Slappy 高潮」。联动通过 Slappy 的公开 IPC 查询按钮状态（`GrabbySlappy.Heart.State`）。开启后，自动高潮按本机预测时间预热，已约定的同步高潮按倒计时预热。整场同步等待搭档就绪期间不会预热。

- **双人 DPS** 提前约 14 秒请求大爱心（`GrabbySlappy.Heart.Press(0)`）。互动组会跟随动画，搭档可在预热期间加入。请先与搭档确认。
- **单人 DPS** 提前约 9 秒请求大爱心，使用单人流程。
- **没有 DPS 连接** 时，在自身高潮时请求普通释放（`GrabbySlappy.Heart.Press(1)`）。

手动高潮没有预测时间，触发时才发出请求。单次同步选择 10 秒时，可能来不及走完双人预热。网络延迟、倍率变化和 Slappy 冷却都可能影响对齐。**取消 Corr 倒计时无法撤回已提交的 Slappy 预热。**

合影模式下、Slappy 未启用或对应按钮不可用时会跳过触发。若旧版 Slappy 缺少所需 IPC，请先更新 Slappy。Corruption 不会回退到聊天命令。

### Moodles 中文状态与图标

安装并启用 Moodles，在 **设置 → Moodles → 在角色身上显示状态** 勾选此项，默认关闭。中文版按图标 ID 匹配状态图标，避免因客户端语言不同而找不到图标，无需手动填写 ID。

---

## 上游功能概览（English）

**A lewd levelling plugin for FINAL FANTASY XIV. 18+ only.**

Play your favourite animation mods with someone nearby, build arousal together, climax, and level up through the tiers of corruption. Bond with your favourite partners, unlock titles, shop with Sins, and get marked up through [Cummy](https://github.com/RaylaPetal/cummy).

No server, no accounts, no pairing codes. Everything stays on your own PC.

---

**Nice to have:** [Cummy](https://github.com/RaylaPetal/cummy) (add `https://raw.githubusercontent.com/RaylaPetal/cummy/main/repo.json`), Glamourer, Moodles and Intiface Central.

## Getting started

1. Log in. A welcome window walks you through setup: difficulty, personality, anatomy and what you'd like to show.
2. Open `/corr`, go to **动作 (Acts)**, and tick the Penumbra mods whose animations should count.
3. Find a partner with Corruption, stand within 3 yalms of each other, and play your animations.
4. Watch the HUD fill up. It tells you if something's missing.

Your animations don't need to match. Each of you just plays something from your own picked mods.

---

## What's inside

### 🔥 Scenes and climaxes
- Arousal builds while you play together. Hit 100 and you climax, or climax by hand from 70.
- **Choose where it lands:** after you climax, a quick picker lets you pick a spot on your partner.
- **Finish together:** tell your partner you're close, or start a countdown so you both go at once.
- **Rhythm counts:** a faster pace builds arousal quicker.
- A summary pops up when a scene ends, with XP, Sins, climaxes and who it was with.

### 📈 Levels and prestige
- Climb from level 1 to 100 through the corruption tiers.
- At 100, **prestige** for a star and a permanent XP boost.
- Watchers, streaks, bonds and the Cummy layers you're wearing all add XP.

### 💞 Bonds
- Bond with up to **3** favourite partners from **Nearby**.
- Each bond grows with time together and unlocks perks with that partner: faster arousal, climax rewards and more XP.

### 🎭 Personality and titles
- Pick a personality (Shy, Dominant, Hypersexual…) and traits, each with a perk and a catch. Some pairs have chemistry.
- Earn **titles** from levels, achievements and the shop. Wear one over your nameplate for a small bonus.

### 🛍️ Shop, goals and achievements
- Earn **Sins** from check-ins, scenes and goals, and spend them on boosts, charms, titles and more.
- Daily and weekly **goals**, plus achievements to hunt, some hidden.

### 💦 Cummy extras
- Get layered where your partner climaxes, creampied when they finish inside, and lick each other clean.
- Wearing layers earns bonus XP.

### 🤰 Pregnancy (optional)
- Off until you turn it on. Carriers get a cycle, and a creampie at the right time might take.
- It stays secret until a Pregnancy Test or until you start showing, then comes cravings and a birth.

### 🌙 And more
- **Solo play:** mark mods to count alone, at a reduced rate for a limited time each day.
- **Moon events:** Full Moon and New Moon follow Eorzea's moon and boost arousal or Sins.
- **Toys:** connect through [Intiface Central](https://intiface.com/central/) and they follow your arousal or your movement.
- **Moodles** and **tier looks** through Glamourer or Penumbra.
- **Nameplate text** that shows your tier and arousal to synced players.

---

## Commands

| Command | What it does |
| --- | --- |
| `/corr` | Open the main window |
| `/corr climax` | Climax by hand (70+ arousal) |
| `/corr close` | Tell your partner you're close |
| `/corr together` | Send a one-time invitation, accept an incoming invitation, or cancel the current request or sync |
| `/corr hud` | Show or hide the HUD |
| `/corr plate` | Show or hide your nameplate text |
| `/corr hide` | Hide from other players (scenes stop) |
| `/corr clear` | Hide Corruption from your screen, for screenshots |
| `/corr pause` / `/corr resume` | Safeword on and off |
| `/corr changelog` | See what's new |

## Safety and privacy

- **Safeword:** Ctrl+Shift+End (or `/corr pause`) stops everything at once, toys included.
- **Hide me:** `/corr hide` makes you invisible to other Corruption players.
- **Only synced players** ever see your Corruption info. Everyone else sees nothing.
- **Your progress is yours.** It's saved on your PC, with daily backups kept automatically. Export or import it any time from **Settings → Backup**.
- **Lalafells** can't take part, as themselves or as a partner. Their progress is kept in case they change race.

---

## Help and support

For upstream support, [open an issue](https://github.com/RaylaPetal/corruption/issues) or message `raylapetal` on Discord. The **?** button in the main window has both.

Enjoying Corruption? You can support it on [Ko-fi](https://ko-fi.com/raylapetal) or [Patreon](https://www.patreon.com/cw/RaylaPetal). 💜

---

## For developers

<details>
<summary>Plugin API, building and releasing</summary>

**Plugin API:** other plugins can read Corruption's state, hear events, and (with the player's consent under **Settings → Other plugins**) breed, add arousal or ask for a climax. Copy [`Corruption.Api/CorruptionIpc.cs`](Corruption.Api/CorruptionIpc.cs) into your plugin: it documents every gate, record and outcome. Call everything from the framework thread.

**Building:**
```
git clone --recursive --branch zh-cn https://github.com/wozaiha/corruption.git
cd corruption
dotnet build Corruption.slnx
dotnet test --project Corruption.Tests/Corruption.Tests.csproj
```
Needs the .NET 10 SDK and Dalamud installed once.

**中文版发布流程** 由 [GitHub Actions](.github/workflows/build.yml) 在 `zh-cn` 分支上执行。推送代码或手动运行工作流后，构建和测试通过即可发布，自动更新 `repo.json`，保留最近 5 个中文版正式发布。仅修改 `repo.json` 的推送不会触发构建。版本号前三段取自 `Corruption/Corruption.csproj`，第四段由工作流运行编号生成。

</details>

## Credits and licence

Licensed under the **GNU AGPL v3** (see `LICENSE.md`).

- Mod scanning and pose reading adapted from PoseKit (AGPL-3.0); the SimpleHeels tag approach from CoPose.
- Nameplate overlay and the Glamourer, Moodles and Intiface wrappers adapted from Oathbound, using [KamiToolKit](https://github.com/MidoriKami/KamiToolKit).
- Toy response follows [Entwine](https://github.com/Kyuwu/Entwine) (MIT).
- Toys via [Buttplug](https://github.com/buttplugio/buttplug); Glamourer via [Glamourer.Api](https://github.com/Ottermandias/Glamourer.Api); Penumbra via [Penumbra.Api](https://github.com/Ottermandias/Penumbra.Api).
