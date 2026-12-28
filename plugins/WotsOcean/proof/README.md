# 分段浪峰候选（合库编号 0.4.1）

基线为 Cache4_4 的 0.4.4。执行 `python -B proof/payload.py --baseline proof/reference/wots_ocean_044.bundle`，核对两张纹理及 OceanTop、BlastMist 与 0.4.4 一致，并检查 WakeField 程序和变体。省略 --baseline 时按下方 0.4.3 参考包核对。用 `tests/Verify.ps1 -OuterV` 检查原生浪峰、片间采样标记、青色层权重和航速曲线。

# 0.4.4 专项验证（独立、非游戏场景）
- 常规 Build.ps1，随后 tests/Verify.ps1。
- 包内 proof/reference/wots_ocean_043.bundle 是自有 0.4.3 shader 基线。使用 Unity 5.6.6f2 D3D11 + Gamma。
- 帧序列：python -B proof/spectrum.py --history；随后 proof/Unity.ps1 -Mode history -Before 与 proof/Unity.ps1 -Mode history。后者读取 Verify.ps1 已展开的候选包。0..61 帧覆盖同机位、固定波相位、同一组模拟原生节点、沉没前与沉没后 0..30 个战斗秒。旧路径使用原创合成遮罩，不是游戏截图。真实 Harmony/Ceto 生命周期由插件回归调用。新版另有第17、第33、第9个 GPU 视觉条目验证图。
- 构建后运行 python -B proof/payload.py --build，确认未改 shader/纹理逐字节一致，其他 shader 的 pass 状态/variant 关键字保持。更新 bundle 哈希/CRC 之前需复核包和渲染。
- source ZIP 内有自有旧、新材料、脚本、许可证及输入生成代码，不含游戏程序集。真实战斗仍需验收。

# WotsOcean 0.4.3 · 独立候选的复核方法

0.4.3 基于 0.4.2 修改外侧 V 字，转弯修复保留。原始基线为 Cache4_3c 的 WotsOcean 0.4.1。`tests/Verify.ps1` 新增左右转、同一贴片在不同可见范围下的几何、断点、直航与低速白沫参数检查。实机逐帧采样和开关对照见工作目录的 qa 与 delivery。下文原有海面事件、光学和镜头夹具仍以 0.4.0 为历史参考。

### Cache4_3c 水下切换复核

执行下方构建和 `tests/Verify.ps1` 后，传入 Cache4_3c 的 0.4.1 基线源码中的插件目录。

```powershell
.\proof\WaterCycles.ps1 -Baseline 'C:\baseline\plugins\WotsOcean'
```

对照使用同一组测试替身和基线夹具。两端分别编译各自的真实插件生命周期代码并校验各自的资源包。12 次双向切换和 1 次仅高度穿越加首次绑定和退出，预计两端均加载及卸载各 1 次。与更早的无缓存版本比较时可指定 `-BaselineLoads 14`。计数来自模拟宿主，文件读取和 SHA-256 校验走真实代码。没有测量 Unity 加载耗时或 GPU 帧时间。

本目录在 WOTS-Visuals 提交 be58a2a82fb1c786222d1f0b2e610e4390fa6247 的 0.4.0 之上独立开发。保留原项目授权及 Ceto 署名。源码包顶层提供许可证。命令从解压后的 plugins/WotsOcean 运行，使用 PowerShell 7。下面的路径变量由使用者指定。

## 构建与入口检查

```powershell
$game = 'C:\Path\To\Game'
$python = 'python'
.\Build.ps1 -GameRoot $game -Python $python
.\tests\Verify.ps1
```

需要带 Roslyn 的 .NET SDK、.NET Framework 4.x 编译器、Python 3.8+ 及本机合法的游戏引用和 BepInEx 5.x。检查程序解压当前 VERSION 对应的 dist/WotsOcean-0.4.1.zip 到 obj/tests。它编译原有插件代码和测试替身，走 Awake、LateUpdate、对象池后置回调、主相机和嵌套相机、Ceto Blit 门控、退出与异常清理。没有启动游戏或加载实机 Harmony 环境。

有两套引用时可额外运行以下命令。Core 需含 Mono.Cecil.dll、BepInEx.dll 和 0Harmony.dll。仅用 Cecil 读取指定视觉调用点，不写引用。两套构建必须共用同一套 Core。

```powershell
.\proof\Hosts.ps1 -Steam $steamManaged -Extended $extendedManaged -Core $core -Python $python
```

## 炮口焰面板

先运行 tests/Verify.ps1，再将本场版任一档解压到独立临时目录，使用下面的命令。对不同版本的 DLL 请分开启动测试进程，避免同名程序集复用。

```powershell
.\obj\tests\PanelHarness.exe 'C:\Temp\Battle\NavalFX\NavalFX.dll'
```

测试用替身提供 IMGUI 输入、BepInEx 注册表、内存配置和战斗标识。调用真实 Controls.cs 和目标 DLL 的 MuzzleStyleApi、MuzzleChoice。v1 必须隐藏。v2 核查三档、无 Ocean、保存海面设置、战斗更换（不先开面板）、场景重置和返回菜单。随机样本用于验证两套美术分支都能选中，不保证固定序列。Unity 截图由独立的 5.6.6f2 测试场景渲染 Controls.cs、WaterLook.cs 和本场版 MuzzleStyle.cs，模拟战斗和状态栏数据。未进入游戏。

## 离线前后对照

需要 Unity 5.6.6f2、Windows D3D11、Gamma、NumPy、Pillow、UnityPy 1.25.4、带 drawtext 和 libx264 的 FFmpeg、ffprobe 与 Windows 微软雅黑字体。先完成上面的构建与检查。常规构建使用 vendor 的已锁定资源。proof/reference 保存对照所需的 0.4.0 WotsOcean 原创资源包和四份原着色器文件，其他原有着色器输入与当前目录相同。复现不依赖旧工程目录或视频。

```powershell
$unity = 'E:\Unity566\Editor\Unity.exe'
& $python -B proof/payload.py
& $python -B proof/spectrum.py
foreach ($mode in 'quick','checks','movie') {
    .\proof\Unity.ps1 -Mode $mode -Before -Unity $unity
    .\proof\Unity.ps1 -Mode $mode -Unity $unity
}
.\proof\Unity.ps1 -Mode orbit -Unity $unity
& $python -B proof/orbit.py
& $python -B proof/metrics.py
& $python -B proof/encode.py
```

spectrum.py 从项目自有光学测试和数学波谱生成输入。Unity.ps1 在 obj/Viewer 组建空场景，编译生产用的 ResiduePaint.cs 并按 CRC 读取两个插件资源包。EventProof.cs 用投影海面、合成位移、法线、泡沫场与天空模拟渲染输入。LegacyTest.shader 只在离线对照中投影原创的旧路径测试遮罩。播放数据使用显示组件的美术参数，方向、随机相位及镜头为测试值。没有原版贴图、真实战斗、3D 水柱或游戏程序集参与镜头渲染。quick 输出 10 个镜头各 5 张事件帧，checks 输出同条件无事件帧，movie 输出前六个镜头每侧 864 帧。镜头 6 为夜景，7、8、9 补查低机位、强光和大浪俯视，使用另外三组泡沫相位。metrics.json 每个镜头按帧 0、12、53、112、143 列出前后两组与无事件对照的通道差值均值、变化至少 12 级的像素占比，以及各视频镜头绿通道相邻帧变化统计。无事件对照首先比较 PNG 字节。不同的帧记录文件名、最大通道差和差异通道数。若任一通道相差超过 1 个 8 位色阶，或全部控制图平均每百万像素超过 1 个通道变化，则报告失败。FFmpeg 仅负责并排、标题和编码。

orbit 模式固定海面相位，加载候选资源中的 WakeField 与 OceanTop。使用原创 V 形空心遮罩。相机从 24° 俯角开始，按每帧 0.69° 转至相对 49.68° 后返回。144 个机位各渲染开启和关闭航迹的两张 PNG。orbit.py 对同机位图像求差，验证每帧可见、往返覆盖面积对称，以及两次跨越相对 41.4° 时没有突变。它生成 obj/orbit.json 和独立转镜视频。这段渲染只验证着色器表现。相机状态、采样失败与 Ceto 绘制放行逻辑由 WakeRendererHarness.cs 直接调用插件入口验证。

如需重编候选资源，运行 `.\proof\Unity.ps1 -Mode build -Unity $unity`，再运行 `python -B proof/payload.py --build` 复核布局及非目标资源。Unity 可能改变封装或程序编号，不能仅凭 SUCCESS 替换 vendor。重新验收后应同步更新 Plugin.cs 的长度、SHA-256 与 CRC，tools/payload-lock.json 和 proof/EventProof.cs 的 CRC，然后重跑全部构建与验证。
