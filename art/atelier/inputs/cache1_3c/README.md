# Cache 1-3 系列 · 舰炮火焰与炮烟翻卷

三版均从 1-2c 的火焰素材与烟雾序列出发，以 1-2ccc 的清晰度和推进节奏作参考。**已有 1-2ccc 时，优先试配 1-3cc。** 两者烟冠展开的节奏相近，齐射时火芯的分合最容易看出差别。若只选两套新的，建议把 1-3cc 与 1-3ccc 放在一起比较。

## 看成片

[1-3c 修订前后](delivery/06_1-3c_Revision.png) 的第二行对应 371 毫秒。旧版在这里能看到竖直的火边和向下突出的烟角。修订版给火舌外沿留出了翻卷空间，让烟头中部先行，并让下沿顺着烟头转弯。这次只更新 1-3c，保留 1-3cc 和 1-3ccc 的原有资产。

先看 [金刚号原速](delivery/01_Kongo_1x.mp4)，再看 [主炮慢放](delivery/02_Flame_to_smoke.mp4)。两段的左上是原 1-2ccc，右上 1-3c，左下 1-3cc，右下 1-3ccc。慢放前 600 毫秒以 240 Hz 单独渲染，用 60 fps 播放，之后恢复原速。画面时间为点火后实际时间。

| 候选 | 主炮火焰 | 烟雾 |
| --- | --- | --- |
| 1-3c | 前后两簇火舌在上方连成弧，余火沿弧面斜向退亮 | 中部拱起，下沿圆转，尾烟分叉 |
| 1-3cc | 前瓣较高，暗缝较深，两簇之间留一条窄火舌 | 前缘较宽，上沿有凹口，尾烟偏向一侧 |
| 1-3ccc | 中段亮纹集中，前瓣下卷，余火沿前缘消退 | 顶部圆厚，上沿向后翻，尾部更细 |

- [三档完整消散](delivery/04_Full_life.mp4) 用固定远景显示三档烟雾的整个寿命。各档独立构图，上、中、下分别为大、中、小口径。
- [中小口径原速斜视](delivery/03_Medium_Small.mp4) 用深色背景检查火焰分层和退亮。两段均按 1-3c、1-3cc、1-3ccc 从左往右排列。
- [与 1-2ccc 对照](delivery/00_Fire_detail.png) 包含 6 个时刻。[与 1-2c 对照](delivery/05_From_1-2c.png) 聚焦原始火焰细节。

## 如何保留推进感

旧版烟里的高亮部分在炮口一侧留得较久。火团已经暗下去，根部的亮尖还在，容易显出发光的锥形。现在火根先分片冷却，前缘继续外推，余火在卷起的火舌间熄灭。暗烟短暂保留近窄远宽的形状，随后头部上下翻卷，尾烟拉薄。火焰内部用连续的三维场烘焙，没有对视频加锐或补帧。

烟保留 1-2c 三档原来的 36、32、28 个时间点和 12、7.2、5.15 秒的寿命。沿用 1-2ccc 的整体配准方式，在随烟移动的局部坐标中改变旋转、卷边、浓度和受光。每版各有三份 NFV1，火焰与烟雾成套使用。三版共用起始短喷、细火星和总体节奏，最早几帧仍相近。

## 资产和复现

本组是离线美术候选。未打包进插件，未接入每炮随机选择。金刚号使用固定的颜色和深度底图，开火效果由 Unity 5.6.6f2 在 D3D11 下逐帧渲染。未测游戏内齐射性能。

- 同级目录 `cache1_3c`、`cache1_3cc`、`cache1_3ccc` 各自保存本版的 `art/roll.rgba` 和 `art/runtime-art/muzzle_*_512.nfxv`。每份火焰为 32 组 96×96×144 RGBA8 体积，按 2×2×8 打包，单份未压缩 162 MiB。
- 公用着色器、`art/registration.json`、短喷及火星素材、说明和脚本集中在 `cache1_3c`。集成时请参照 `reproduce/Table.cs` 的材质绑定、时间采样、深度切片与 `_ArtRegister`。烟雾包围盒已经配准，光学采样仍需逆变换。各版本不要共用同一份烟。许可及底图来源见 [licenses](licenses/)。
- 已烘好的三个候选可直接用 `-Mode full` 或 `-Mode proof` 预览。重做烟需要相邻的 `cache1_2c`，重做全部对照需保留原 `cache1_2c` 和 `cache1_2ccc`。重跑会覆盖对应输出。

在 `cache1_3c` 内使用 PowerShell。依赖 Python 3、NumPy、Pillow、FFmpeg、FFprobe、Windows 字体和 Unity。重烘火焰还需要 MSVC x64 与 OpenMP，可在已初始化的 x64 开发环境执行。Unity 默认路径为 `E:\Unity566\Editor\Unity.exe`，可用 `-Unity` 指定。

```powershell
# 可选，重新生成三套火焰与三档烟雾
python -B .\reproduce\fields2c.py
.\reproduce\bake.cmd
python -B .\reproduce\plumes.py

# 重做对照、影片、逐帧检查
.\reproduce\render.ps1 -Mode full
.\reproduce\render.ps1 -Mode comparisons
.\reproduce\render.ps1 -Mode ship
python -B .\reproduce\media.py
python -B .\reproduce\motion.py
python -B .\reproduce\check.py
python -B .\reproduce\verify.py
```

只重烘 1-3c 时，在生成基础场后使用 `reproduce\bake.cmd --only-3c` 和 `python -B reproduce\plumes.py --only-3c`。用 `render.ps1 -Mode profile` 可复查 1-3c 的正侧、斜侧、反向和分层画面。06 是含旧版帧的修订记录，重做影片时保留该图。

渲染工程、原始序列和编号审片图会在 `work` 中生成。交付目录只保留成片、资产、脚本、许可、[验收说明](review/README.md) 和核验数据。
