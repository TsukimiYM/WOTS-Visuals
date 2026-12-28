# NavalFX · Cache4_3b · 修正爆燃后的回缩

[修正前后双机位对照](Kongo_Motion_Fix.mp4)　·　[修正后原速 19 秒](Kongo_Shape_4-3b.mp4)　·　[与 4-3、4-2 对照](Kongo_Shape_AB.mp4)　·　[运行时包](NavalFX_Cache4_3b_runtime.zip)

双机位片左侧为修正前，右侧为本次交付。上排保持原镜头的跟拍与拉远，下排固定相机。前 3 秒正常播放，随后 1/3 速看同一次起焰与转烟。另一支 26.2 秒对照片右侧始终为本版，左侧先看 4-3 的起焰，7.2 秒起换成 4-2 的完整消散。均无插值。

## 回缩原因和改动

原版在开火后 0.45 至 1.60 秒用一条混合曲线同时调慢膨胀和降温。固定机位里的体积仍在扩大，但推进速度过低，原跟拍镜头拉远时前缘倒退，整个烟团看起来往回缩。只比起焰和尾烟会漏掉这段问题。

本次保持相机路径、风、起焰位置和采样参数。着色器单独使用 _Burn 计算燃烧与冷却，体积膨胀则按速度衰减来推进。主炮前 85 毫秒保持原爆燃轨迹，之后更早减速，避免先冲得过大再收回来。中段的火团略紧凑。1.60 秒起回到 4-2 的轨迹。体积纹理沿用原版 128³ / 80³，采样参数仍为 208 / 112。

## 形态检查

仅使用 Unity 5.6.6f2 / D3D11，金刚号 Main0 单炮，高档，960 × 720，30 fps。比较同种子、同机位的原始帧。未跑整舰、中小档、低档或游戏实机测试。

| 开火后 0.682 至 1.515 秒 | 修正前 | 修正后 |
|---|---:|---:|
| 跟拍前缘 | 回退 20 像素 | 前进 16 像素 |
| 跟拍投影覆盖面积 | −10.91% | +8.96% |
| 固定机位前缘 | 前进 39 像素 | 前进 69 像素 |
| 固定机位投影覆盖面积 | +11.85% | +36.91% |

前缘取透明度沿水平方向累计到 0.5% 的位置，忽略零星飞散细节。面积为所有像素 Alpha 之和，避免火光变暗影响轮廓判定。从开火后 0.015 到 1.615 秒的 49 帧内，两机位的前缘均未倒退，面积逐帧增长。修正前后的记录见 [初版](render/initial.csv)、[修正版](render/corrected.csv) 和 [汇总](render/shape.json)。

金黄亮区与明火投影面积分别在 82 和 148 毫秒达峰，与 4-3 同步。开火后 1.615 至 18.515 秒的 508 张 Unity JPEG 与 4-2 逐字节一致。4-3a 使用 12 秒主炮回收和额外烟龄映射，最后一张与空背景不同的 JPEG 出现在 11.315 秒，4-2 和本版均为 17.548 秒。该指标受量化影响，不能直接当作人眼可见时长。[尾烟对照图](render/Smoke.png)

## Unity 5.6 接入

本次将燃烧时间单独传给着色器，脚本与 bundle 必须成套更新。使用本包的 assets/C2Plume.cs、navalfx_cache4_3b.bundle 和 roll128.rgba 或 roll80.rgba。使用命名空间 NavalFX.Cache4_3b。资源包供宿主接入，不含游戏插件或预览模型。大、中、小档分别在 18、11、7 秒回收。宿主需允许各档独立运行到期，避免沿用 4-3 的短回收时间。

~~~csharp
// using System.IO; using UnityEngine; using NavalFX.Cache4_3b;
var bundle = AssetBundle.LoadFromFile(Path.Combine(dir, "navalfx_cache4_3b.bundle"));
var shader = bundle.LoadAsset<Shader>("assets/editor/c2plume.shader");
var field = C2Plume.LoadField(dir, false); // true selects roll80
camera.depthTextureMode |= DepthTextureMode.Depth;
var shot = new C2Plume(shader, field, C2Plume.Size.Large,
    muzzleCentre, rotation, 0.1f, 0.92f, phase, layer, true);
shot.SetSun(-sun.transform.forward);
shot.Sample(elapsedSeconds, windMetresPerSecond, seaLevel);
~~~

dir 指向 assets。示例每米 0.1 Unity 单位，双管半间距 0.92 米。开火时记录炮口中心与朝向，局部 +Z 沿炮管。每帧更新 Sample，达到 C2Plume.Lifetime(size) 时调用 Dispose。多个炮塔可以共享同一体积纹理。

## 本机复现

review/initial 仅保留旧版对照资料。根目录的压缩包和 assets 为修正后版本。本目录已含预览夹具和历史参考帧，无需读取相邻旧版本。需要 Unity 5.6.6f2、D3D11、PowerShell、Python、NumPy、Pillow、FFmpeg 和微软雅黑。shape.py 的逐字节对照以本机环境为准，换 GPU 或驱动可能产生像素差异。

~~~powershell
& .\review\run.ps1 -Mode bundle
& .\review\run.ps1 -Mode shape
python -B tools/shape.py
python -B tools/package.py
~~~
