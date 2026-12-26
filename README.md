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

### 将 Slappy DPS 互动计入双人收益

在 [SlappyGrabby](https://github.com/CandyAppleUwU/SlappyGrabby) 中启用 DPS，再到 **动作 → Slappy DPS 联动 → 将 DPS 互动计入进度** 勾选此项。默认关闭，设置只影响本机。双方都想通过 DPS 获得收益时，请各自开启。

- 双方都要使用 Corruption，距离在 3 码内，并已建立实际 DPS 互动。仅打开 DPS 开关不会计数。
- 无需逐个勾选动作模组。结算时，若本机检测到双方都在播放有效动画，获得 **100% 周期经验**。否则获得 **50% 周期经验**，包括待机、仅一方播放或动画暂停的情况。
- 普通双人动作独立满足条件时仍获全额经验，两种方式不重复结算。半额倍率仅影响周期经验，首次奖励、兴奋度、罪币和羁绊成长按原规则计算。

### 整场同步高潮

1. 双方更新至中文版 **0.4.2.6 或更高版本**，在 **设置 → 同时高潮** 确认已勾选「允许伴侣提出同时高潮请求」（默认开启）。
2. 进入双人场景后，从 **个人资料 → 场景卡片 → 整场同步** 发出邀请，也可点击 HUD 上的「整场同步」。搭档点击「接受整场同步」（HUD 上为「接受」）或输入 `/corr together` 接受。
3. 从首轮开始，任一方兴奋度达到 100，且双方均达到各自的手动高潮门槛并结束不应期后，就会自动开始 **3 秒倒计时**，无需再次邀请。

先达到 100 的一方会保持满值，等待搭档就绪。**等待不限时**，场景满足计数条件时经验照常结算。发起方通知倒计时结束时间，双方到点各自执行，无需回传确认。通知迟到时可补触发，错过一轮仍可继续下一轮。场景或同步信号中断的容忍时间为 15 秒。任何一方都可点击「结束整场同步」或输入 `/corr together` 取消。暂停、隐藏、更换搭档、场景结束或持续断联也会解除同步。

只想同步一次时，点击旁边的「单次同步」即可。时长由「单次同步倒计时」设置决定，可选 10、20 或 30 秒，默认 20 秒。没有待处理邀请或进行中的同步时，`/corr together` 发起的也是单次邀请。

### 自身高潮时同步触发 Slappy 高潮

在 **设置 → 同时高潮 → 自身高潮时同步触发 Slappy 高潮** 勾选此项。默认关闭，沿用原「Slappy Cum」开关的设置。启用 Slappy 后，Corr 在自身高潮时按当前互动状态执行一条命令，合影模式下跳过。

- **正在参与 DPS 互动**时执行 `/slappy dps climax`，相当于点击 Slappy 的大爱心。整个 Slappy 互动组都可能同步触发，包括未开启 Corr 联动的搭档。完整流程受 Slappy 自身的预热和冷却限制。
- **未参与 DPS 互动**或无法读取互动状态时执行 `/slappy cum`，仅触发自身。单独打开 DPS 开关也按此方式处理。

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
