# NavalFX · Cache1

[金刚号四分之一速对比](Kongo_Cache1_AB.mp4) ｜ [双机位原速](Kongo_Cache1_Day.mp4) ｜ [大、中、小三档原速](Cache1_Tiers.mp4) ｜ [逐帧对照](render/Kongo_AB.png)

左侧为 V13g2 原片，右侧为 Cache1 同机位重渲。对照取两次开火前后各 26 帧，以 6 fps 播放，保留原始帧，不插帧。金刚号原速片为 24 fps，两个机位各 13 秒。另一个三档视频为测试舰体，从左到右依次是大、中、小档。

## 调整范围

保留 V13g2 的火团形态和烟色，分口径调整火焰在烟团中的可见比例。靠近峰值时适当压低白芯叠加，火瓣张开后保留更多金橙色细节。原有翻页图集在燃烧中段多停留片刻，烟层在这段时间减少遮光，让内部余红可见。体积修正按各档交接时刻缩放，大、中、小档分别在 504、399、315 毫秒后归零。延续原版 12、7.2、5.15 秒烟尾。原有火星、气浪、水面反光、光照脉冲、三档炮管布局保持原样。

主炮保留更宽的火瓣和较长的亮焰停留。中、小档依照喷流长度和体积交接时刻单独缩放，收紧起焰后火瓣的横向尺寸，等高亮核心退去再露出内层火舌。与 Cache4_3 相比，小口径最初 67 毫秒的明火占比仍较大。

| 亮焰占烟火投影面积 | 125 ms | 167 ms | 250 ms | 375 ms |
|---|---:|---:|---:|---:|
| 大 | 66.03% | 59.94% | 41.86% | 9.46% |
| 中 | 49.94% | 31.98% | 16.33% | 0.00% |
| 小 | 33.63% | 16.01% | 0.00% | 0.00% |

本版改动在 assets/shaders 下的 NavalFXMuzzle.shader 和 NavalFXVolume.shader。已核对 16 项烘焙资产和 scripts/MuzzleFlashRig.cs，均与 V13g2 字节一致。沿用其体积场、翻页图集与运行接口。与 Cache4_3 的几何和合成方式不同，保留本版较厚的烟缘和偏早收尽的余火。

## 测量与验证

[大档](render/large.png) ｜ [中档](render/medium.png) ｜ [小档](render/small.png) ｜ [像素统计](render/fire.json) ｜ [视频与尾烟校验](render/verification.json)

使用相同 Unity 机位的单座炮塔无损图，以 12.05 秒的静止背景为基准，各通道最大绝对差超过 14 的像素计为烟火投影。红通道大于 160 且满足红蓝差大于 60 或绿通道大于 196 时记为明火。三通道均超过 248 的归为近白区。比例按投影面积计算，仅为画面估计，会漏掉较暗的红热区域。尾烟逐像素比较 625 毫秒及以后的 9 张单炮采样图。

## Unity 5.6 接入

NavalFX_Cache1_runtime.zip 提供运行资产、两个着色器及其包含文件、C# 控制器源码。接入已有 V13g2 管线时同时替换两份着色器并重新构建宿主资源包。命名空间及 Shader 名称沿用原版，同一工程只导入一套。保留原有 NFV1 体积读取、深度纹理、每相机 CommandBuffer 和 MuzzleFlashRig.ApplyVolumeHandoff 调用。需要宿主负责创建实例、跟踪炮口并释放资源。未安装到游戏。

## 重新渲染

在本目录运行下列命令。需要 Unity 5.6.6f2、D3D11、PowerShell、Python、Pillow、NumPy、FFmpeg 和 FFprobe。金刚号、海面和原版对照片已保存在本目录。Unity 路径默认为 E:\Unity566\Editor\Unity.exe。review/variant 是为并行渲染建立的独立工作副本，常规复现用 review/Unity 即可。

~~~powershell
& .\review\render_day.ps1
& .\review\render_tiers.ps1
python tools/compare.py
python tools/measure.py
python tools/verify.py
~~~
