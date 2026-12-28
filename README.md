# WOTS-Visuals

**中文** | [English](README.en.md)

![WOTS-Visuals](docs/images/cover.png)

*宣传封面（生成式视觉设计，非实机原图）。*

《War on the Sea》画质增强插件合集，专注于调整海面观感与海战爆炸特效，不改动游戏玩法、存档结构与原版音效。

> 当前版本：**0.4.1** ｜ 运行环境：*War on the Sea*（Direct3D 11 / Shader Model 5.0）· BepInEx 5.x

**本地整合版 0.4.1：** 默认四套 Cache1 按每次特效生成独立抽取；hot-empty-skip 按需加载。Ocean 保留低帧率保护、沉没尾迹渐隐，并合入 V 字波连续性调整。[构建、素材重建与验收范围](docs/LOCAL-041.md)。

本仓库包含两款相互独立的 BepInEx 插件，**可任选其一，也可同时安装使用**。

## 核心功能

### WotsOcean — 海面与水体视觉增强
- **海面光学与尾迹调整**：改进海水光照、色调层次、自然白帽泡沫与舰船航行尾迹表现。
- **三套海洋风格预设**：内置 `A Natural`（自然）、`B Crisp`（清透）、`C Swell`（涌浪）三种风格预设，可在面板中按需切换。
- **动态海面交互**：支持舰炮齐射引发的水面气浪泡沫与贴海轻薄水雾，以及炮弹、航弹、深水炸弹落水产生的波纹与沸腾泡沫；各项效果均可在面板中独立开关。
- **游戏内实时调节**：按 `Ctrl+F9` 呼出设置面板，支持参数保存及一键切回原版海面对比效果。

#### 海面对照

以下三组为 Unity 离线渲染对照，并非游戏内截图。左为原版 Ceto，右为 WotsOcean 的 Natural 预设。

| 对比场景 | 原版 Ceto | WotsOcean — Natural |
| --- | --- | --- |
| 海况 5 · 空中俯视（白帽开启） | ![原版 海况 5 · 空中俯视（白帽开启）](docs/images/s5-aerial-vanilla.png) | ![Natural 海况 5 · 空中俯视（白帽开启）](docs/images/s5-aerial-natural.png) |
| 海况 8 · 夜间 | ![原版 海况 8 · 夜间](docs/images/s8-night-vanilla.png) | ![Natural 海况 8 · 夜间](docs/images/s8-night-natural.png) |
| 舰船尾迹 · 俯视 | ![原版 舰船尾迹 · 俯视](docs/images/wake-top-vanilla.png) | ![Natural 舰船尾迹 · 俯视](docs/images/wake-top-natural.png) |

### WotsCombatFX — 海战体积特效增强
- **立体化海战特效**：以更具层次感与体积感的动画特效替换原版爆炸、烟火、水柱、水雾与炮口焰。
- **稳定渲染与安全回退**：优化多层透明特效重叠时的显示稳定性；内置特效预算控制与资源自动释放，未接管或被预算拒绝的事件保留原版效果；个别回退取决于对应渲染路径。
- **双画质档位可选**：提供 **Low** 与 **HQ** 两种资源包，共用同一插件程序，按显卡与显存条件自由选择。
- **热键一键对比**：按 `Ctrl+Shift+F11` 可在战斗中随时开关特效替换。

> **说明：** `WotsCombatFX` 的插件目录与程序集文件名为 `NavalFX`（开发期沿用的内部命名），安装时按压缩包内目录放置即可。

#### 游戏内效果展示

以下为实机截图，展示海面、烟火与水花效果；游戏画面中的原有内容权利归各自权利人。

![开火后烟雾 · 低机位](docs/images/ingame-smoke.jpg)

*开火后烟雾 · 低机位*

| 炮口余焰 · 远景 | 水花与舰船尾迹 · 俯视 |
| --- | --- |
| ![炮口余焰 · 远景](docs/images/ingame-flash.jpg) | ![水花与舰船尾迹 · 俯视](docs/images/ingame-water.jpg) |

## 快速安装

1. 确保游戏目录已安装 **[BepInEx 5.x](https://github.com/BepInEx/BepInEx/releases)**（64 位版本），并已至少启动一次游戏以生成插件目录。
2. 退出游戏，从本地构建的 `dist/` 选择需要的插件压缩包（公开发行页可能仍是旧版），按包内目录结构解压至 `BepInEx/plugins/`：
   - 同一插件只保留一个版本，避免重复加载。
   - `WotsCombatFX` 的 **Low** 与 **HQ** 二选一即可（推荐首次使用先装 **Low**，显存充裕再换 **HQ**）。
3. 启动游戏即可生效。

> **卸载方法：** 退出游戏，删除 `BepInEx/plugins/` 下对应的插件目录（以及 `BepInEx/config/` 下对应配置文件）即可，不影响任何战役存档。

## 目录结构与快捷键

| 插件 | 安装目录 | 配置文件 | 快捷键 |
| --- | --- | --- | --- |
| **WotsOcean** | `BepInEx/plugins/WotsOcean/` | `BepInEx/config/com.tsukimi.wots.ocean.cfg` | `Ctrl+F9` 打开/关闭设置面板 |
| **WotsCombatFX** | `BepInEx/plugins/NavalFX/` | `BepInEx/config/com.tsukimi.wots.navalfx.v9.cfg` | `Ctrl+Shift+F11` 开关特效替换 |

两款插件均通过 BepInEx 在运行时注入，无需替换任何游戏本体文件。实际帧率与画面表现会受游戏版本、显卡型号、画质设置及其他模组影响。

## 问题反馈

如果遇到显示异常、冲突或报错，欢迎提交 Issue，并尽量附上以下信息方便定位：
- 游戏版本号（如 `1.09A` 等）
- 插件名称、版本号及画质档位（如 `Low` / `HQ`）
- 问题截图或简短录屏

## 从源码构建

两款插件分别维护在 `plugins/WotsOcean/` 与 `plugins/WotsCombatFX/` 目录下，拥有各自的构建脚本、打包流程与版本标签。

本地构建需自行准备合法获取的 *War on the Sea* 游戏本体、BepInEx 5.x 及对应构建工具（本仓库与发行包均不包含游戏本体程序集）。具体步骤见 [WotsOcean](plugins/WotsOcean/README.md) 与 [WotsCombatFX](plugins/WotsCombatFX/README.md)。在根目录运行 `.\Build-All.ps1 -GameRoot <游戏路径>` 可生成三个 ZIP 及各自 SHA-256，均在 dist/。

## 开源协议与免责声明

- **开源协议**：本项目自有代码与美术素材（见 [素材说明](ASSET-LICENSE.md)）采用 **GNU General Public License v3.0 (GPL-3.0-only)** 开源，并附带依据 GPLv3 第 7 条的**宿主程序链接例外条款**（允许与闭源宿主游戏 *War on the Sea*、Unity 运行时及 BepInEx / HarmonyX 链接运行，不免除对本项目衍生代码的 GPLv3 开源义务）。详见 [LICENSE](LICENSE)、[LICENSE-EXCEPTION.md](LICENSE-EXCEPTION.md) 与 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
- **免责声明**：本项目为独立开发的第三方社区插件，与游戏开发商 Killerfish Games 及任何第三方模组团队均无隶属、合作或背书关系。*War on the Sea* 及相关商标与内容权益归各自权利人所有。
