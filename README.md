# Corruption 中文版

**仅限 18 岁以上玩家使用。** 这是由 [wozaiha](https://github.com/wozaiha) 个人维护的中文分支，原作者为 Rayla Petal。本分支基于 [上游 Corruption](https://github.com/RaylaPetal/corruption)，独立维护中文界面、玩法调整和插件联动。中文版的更新节奏、功能和存档格式可能与上游不同。

[中文版发布页](https://github.com/wozaiha/corruption/releases/latest) · [中文版问题反馈](https://github.com/wozaiha/corruption/issues) · [维护分支](https://github.com/wozaiha/corruption/tree/zh-cn)

Corruption 会识别你选定的动作或 Slappy DPS 连接。互动可以积累经验和兴奋度、提升堕落阶段、建立羁绊，还能解锁称号、完成目标并使用罪币购买道具。怀孕、外观、状态展示及玩具联动均可选。

> 本文按当前源码编写。下文标有「新版」的内容在 0.4.2.15 中尚不可用。通过插件仓库安装时，请以发布页的版本说明为准。切换分支或试用开发版前，请备份整个插件配置目录。

## 安装与首次设置

1. 输入 `/xlsettings`，在「实验性功能 → 自定义插件仓库」添加以下地址，启用并保存。

   ```text
   https://raw.githubusercontent.com/wozaiha/corruption/zh-cn/repo.json
   ```

2. 输入 `/xlplugins`，搜索 **Corruption**。确认描述中有「wozaiha 个人维护」再安装。上游和中文版使用相同的插件内部名称，建议只启用一个来源。
3. 输入 `/corr`，完成角色资料、难度、个性和展示选项。先确认哪些信息愿意与同步玩家分享，再启用名牌、Moodles 或外观同步。
4. 按下面的表格选择计入方式。进入场景后，主页和 HUD 会显示当前搭档、计时和收益状态。

**需要立即停止时，默认按 Ctrl + Shift + End 或输入 `/corr pause`。** 这会暂停场景收益并停止本插件控制的玩具。输入 `/corr resume` 恢复。安全词快捷键可以在设置中修改。

## 怎样开始计数

| 方式 | 准备工作 | 默认周期经验 |
| --- | --- | --- |
| 普通双人动作 | 双方安装 Corruption、Penumbra、SimpleHeels，通过 Lightless 等服务互相同步。相距不超过 3 星码，各自播放已勾选的动作 | 100% |
| 普通单人动作 | 在「动作」页选择文件夹和模组，勾选模组旁的「单人时计入」 | 使用单人额度 |
| 双人 Slappy DPS | 在「动作 → Slappy DPS 联动」开启计数，与 3 星码内的搭档建立有效连接。搭档无需安装 Corruption | 本机速度大于 0 时为 100%，速度为 0 时为 50% |
| 单人 Slappy DPS | 在 Slappy 的 DPS 菜单中选择对自己操作 | 本机速度大于 0 时为 50%，速度为 0 时不计时、不消耗额度 |

- **普通动作**允许双方使用不同动画。新版可为多个文件夹开启「自动计入」，涵盖子文件夹和之后新增的模组。移动模组后请刷新列表。
- **只用 Plappy 播放动画**不保证建立 DPS 连接。单人播放时，请按普通单人动作设置。单人动作和单人 DPS 共用每日额度，默认 45 分钟。
- **只打开 DPS 开关**不会计数。有有效连接时无需额外勾选动作。其他插件暂停动画不会改变 Slappy 上报的速度。普通双人动作同时成立时只结算一次，按全额计算。

保持同一动作和搭档连续 10 秒，首次结算补发前 10 秒收益。之后每秒结算一次，普通双人场景每秒基础经验为 0.6，兴奋度增加 0.15。羁绊、罪币和目标进度仍按各自周期结算。DPS 或搭档标签短暂断读有 3 秒容错。更换动作或搭档后需重新验证。

## 同步与蓄力

**单次同步**可在场景卡片或 HUD 发起，也可输入 `/corr together`。倒计时可选 10、20 或 30 秒，默认 20 秒。收到邀请时同一命令用于接受，等待或倒计时中则用于取消。

**整场同步**需要双方开启「允许伴侣提出同时高潮请求」。在场景卡片或 HUD 选择「整场同步」，搭档接受后每轮自动判断。双方都达到各自的手动门槛并结束不应期后，只要一方已满或预计 14 秒内达到 100，就开始 14 秒倒计时。先满的一方会等待，符合条件的场景照常结算经验。倒计时结束时各自复查门槛，无需双方都满 100。任何一方都可结束同步。

**Slappy 高潮联动**与 DPS 计数、整场同步分别开关。新版入口在「设置 → 常规 → 同时高潮」。开启后，双人 DPS 提前约 14 秒、单人 DPS 提前约 9 秒尝试预热。手动触发没有预测时间。双人预热可能带动整个互动组，请先取得搭档同意。**取消 Corr 倒计时无法撤回已提交的 Slappy 预热。**

**新版蓄力**适用于手动高潮。兴奋度达到门槛后可以继续积攒蓄力，在双人场景中可临时锁定整场同步，避免过早进入倒计时。满蓄力会解除锁定，此时高潮可获得双倍高潮经验和额外罪币。离开场景后蓄力会逐渐流失。

## 插件联动

### Slappy 与 Cummy

新版会优先使用已启用的 [SlappyGrabby](https://github.com/CandyAppleUwU/SlappyGrabby)。仅关闭 DPS 或暂时没有连接，仍保留 Slappy 的体液联动。停用 Slappy 后可由 [Cummy](https://github.com/RaylaPetal/cummy) 接管。两者都不可用时仍可使用普通动作。两种来源不会叠加结算。

- **自动连接**可在「设置 → 插件联动」开启。双人动作中，攻方连续 2 秒确认部位后才尝试发起 DPS，遵循搭档的 Slappy 权限，手动连接优先。
- **部位与深度**优先采用 Slappy 连接给出的方向和部位。新版优先显示 Slappy 实测厘米数，读取失败时回退到骨骼估算。前后部位可借用同方向另一部位的深度和频率，显示的部位仍以连接为准。两处都无法测量时显示「深度未知」。
- **新版体液收益**按体表和体内分别计算。Slappy 体表每滴 1 分、每条液丝 4 分，按 1、10、25、50、100 分划档。体内按前后储量分别计算，少量时加成线性降低。Cummy 沿用层数。默认体液经验总加成上限为 30%。
- **新版事后护理**需要双方使用支持护理的中文版、启用 Slappy 并同步标签。双人互动高潮后两分钟内，靠近至 3 星码内，点击护理按钮自动选择部位，或悬停手动选择。默认由接收方在主页确认，可在「设置 → 常规 → 同时高潮」分别管理自动接受、体表和体内权限。一次护理窗口内仅首次成功发放奖励。

新版部分功能依赖 Slappy 内部数据。深度和体表检测会通过反射读取数据，获准的护理会直接减少接收方本机的 Slappy 储量或附着物。Slappy 更新后若接口不兼容，请在反馈中附上双方版本。

### Moodles、外观与玩具

- **Moodles** 需允许其他插件应用状态，再在新版「设置 → 玩具与 Moodles」开启「在角色身上显示状态」。同步玩家可能看到兴奋度、体液覆盖、孕期和父亲名字等信息。道具、赦免和疲劳可单独隐藏。
- **新版状态**包括孕吐与缓解、临产、泌乳与胀痛、蓄力和表演。Slappy 体表状态按覆盖程度和可识别部位展示，Cummy 显示层数。
- **阶段外观**可使用 Glamourer 设计或 Penumbra 模组。骨骼孕腹支持自动适配身形，可分别管理本机显示和远端同步。孕腹外观只选一种方式，避免重复变形。
- **玩具**通过 Intiface Central 连接。首次使用请先检查安全词，使用低强度测试。

## 成长与家庭

- **成长**可通过连续互动、旁观者、羁绊和体液获得加成。完成每日与每周目标、解锁成就和称号，在商店消费罪币。转生后回到 1 级，获得一颗星和永久 5% 经验加成。
- **新版多人场景与舞台**会统计额外参与者及共同高潮。输入 `/corr stage` 登台，其他玩家观看符合条件的动作可获得独立的旁观收益。再次输入即可离开。
- **新版刷新时间**按北京时间（UTC+8）计算，每日 23:00、每周二 16:00 刷新。以界面倒计时为准。
- **怀孕**需自行开启。可设置受孕条件、外观和同步范围。秘密怀孕期间可通过验孕棒确认。新版支持双胞胎、孕期照护、胎动、各孕期产检、子女特征与命名。
- **新版分娩与泌乳**可选择互动分娩或自动分娩。开启产后泌乳后可自行排乳或接受协助。抚摸孕腹和协助排乳各有权限设置，请分别检查。

## 常用命令

| 命令 | 用途 |
| --- | --- |
| `/corr`、`/corr changelog` | 打开主窗口、查看更新日志 |
| `/corr hud`、`/corr plate` | 切换 HUD、名牌显示 |
| `/corr hide`、`/corr clear` | 前者切换隐藏状态，后者只切换本机界面显示 |
| `/corr pause`、`/corr resume` | 立即暂停、恢复 |
| `/corr climax`、`/corr close` | 手动高潮、告诉搭档自己即将高潮 |
| `/corr together [10\|20\|30]` | 发出单次同步邀请、接受邀请或取消同步 |
| `/corr prestige` | 查看转生条件和结果，确认时再输入 `/corr prestige confirm` |
| `/corr tour`、`/corr stage` | 新版教学、切换舞台模式 |
| `/corr rub`、`/corr milk` | 新版抚摸孕腹、排乳。选中符合条件的玩家时向对方发出请求 |
| `/corr labour`、`/corr push` | 新版开始互动分娩、宫缩期间用力。`/corr labor` 也可开始分娩 |

## 隐私、备份与反馈

Corruption 无需单独注册账号。角色进度保存在本机，联机功能通过 SimpleHeels 标签及所用同步服务传递必要信息。清屏只影响自己的界面。要停止共享 Corr 场景信息，请使用隐藏功能。拉拉菲尔族角色无法参与互动，原有进度保留。

在设置中可导出或导入进度。新版入口为「设置 → 资料与备份」。插件会保留每日备份。新版检查存档及导出文件的完整性，读取异常时会暂停写入，请先保留原文件，再从可用备份中确认恢复。

遇到问题请在[个人维护仓库提交反馈](https://github.com/wozaiha/corruption/issues)，注明插件版本、复现步骤及相关联动版本。截图或日志请先遮盖角色名、服务器和其他隐私信息。

## 开发与发布

<details>
<summary>IPC、构建与中文版发布流程</summary>

当前源码提供 IPC v3。接入时参考 [CorruptionIpc.cs](Corruption.Api/CorruptionIpc.cs) 和[服务端实现](Corruption/Ipc/CorruptionApi.cs)，从框架线程调用，先检查版本和可用性。影响角色进度的操作需要用户在「设置 → 插件联动」授权。

本地开发需要 .NET 10 SDK 和 Dalamud 开发环境。以下命令检出已发布功能所在的维护分支。

```sh
git clone --recursive --branch zh-cn https://github.com/wozaiha/corruption.git
cd corruption
dotnet build Corruption/Corruption.csproj -c Debug
dotnet run --project Corruption.Tests -c Debug
```

[发布工作流](.github/workflows/build.yml) 在 `zh-cn` 分支推送或手动运行后构建并测试。仅推送 `repo.json` 会跳过构建。版本号前三段来自项目文件，第四段取工作流运行编号。发布后自动更新仓库清单并保留最近 5 个中文版正式发布。

</details>

## 原作者、致谢与许可

原作由 [Rayla Petal](https://github.com/RaylaPetal/corruption) 开发，可通过 [Ko-fi](https://ko-fi.com/raylapetal) 或 [Patreon](https://www.patreon.com/cw/RaylaPetal) 支持原作者。本分支遵循 [GNU AGPL v3](LICENSE.md)，音效来源和授权见[音效说明](Corruption/sounds/CREDITS.txt)。

- 模组扫描和姿势读取参考 PoseKit（AGPL-3.0），SimpleHeels 标签方案参考 CoPose。
- 名牌、Glamourer、Moodles 和 Intiface 接入参考 Oathbound，使用 [KamiToolKit](https://github.com/MidoriKami/KamiToolKit)。
- 玩具响应参考 [Entwine](https://github.com/Kyuwu/Entwine)（MIT），连接使用 [Buttplug](https://github.com/buttplugio/buttplug)。
- 外观联动使用 [Glamourer.Api](https://github.com/Ottermandias/Glamourer.Api) 和 [Penumbra.Api](https://github.com/Ottermandias/Penumbra.Api)。
