# WotsOcean 0.4.1 合库记录

正式版本统一为 0.4.1，功能基线为 work-combatfx-cache4_4/ocean 0.4.4 加 work-ocean-surface-events 最终分段外 V 浪峰。后者完整源码包与展开文件逐项一致；相对原 0.4.4 源码包只有 13 个文件变化（见 candidate-changes.txt）。其中真正运行逻辑仅修改 WakeTracks.cs、WakeField.shader 与 Plugin.cs 中对应艺术包校验值。原 FPS 保护、沉没淡出、中央尾迹、海面事件 / 光学路径均保持。

本仓库内 WotsOcean 的源码、两个自有历史参考 bundle、0.4.4 参考 bundle、生产锁定 bundle、Unity 工程、七张原创 PNG 及四个生成器、测试和离线渲染脚本自足。原游戏/Unity 编辑器/BepInEx 引用程序集、Python 依赖和 FFmpeg 需从合法本机安装提供，不是工作目录依赖，也不是本项目分发物。源文件可编辑，正常生产构建使用锁定艺术包。若要重生成贴图，构建 Unity 资源或离线渲染，请见插件 README 与 proof/README。

从仓库根运行（均不安装到游戏）：

```powershell
cd plugins/WotsOcean
.\Build.ps1 -GameRoot 'C:\Path\To\WarOnTheSea'
.\tests\Verify.ps1
.\tests\Verify.ps1 -OuterV
python -B tools/rebuild_textures.py
python -B proof/payload.py --baseline proof/reference/wots_ocean_044.bundle
.\proof\Unity.ps1 -Mode build -Unity 'C:\Path\To\Unity566\Editor\Unity.exe'
python ../../tools/compare_shader_payload.py --allow-editor-program-ids vendor/wots_ocean_wake.bundle BuildOutput/wots_ocean_wake.bundle
```

- 构建需要 Windows PowerShell 5.1+、带 Roslyn 的 .NET SDK 和 Python。美术再生成测试使用 Python 3.14.0、numpy 2.5.5、Pillow 13.0.0；资源检查另需 UnityPy 1.25.4（固定版本见 tools/requirements-art.txt）。Unity 5.6.6f2 Gamma / Win64 / D3D11。Unity 编辑器打包跨环境不承诺封装逐字节相等；GPU 程序、渲染数据和像素是准确性判据。本次独立干净副本重编 784/784 个 D3D11 程序：新旧 UnityFS 封装完全一致（17,080,569 字节、CRC 3953676129，SHA256 5A066ADDA101F124B94D6AC5EE5F76950955A0E40DBEAC3701528409D2A87075）；UnityPy 对三份着色器和两张纹理逐项一致。见 rebuilt-shader.txt。
- 本次从独立合库工作目录构建的正式 ZIP 与原候选逐字节一致：普通两洋、Full SPE、Steam 三套合法游戏引用分别重新编译得到完全相同的 DLL SHA256 5D28568D1AF276A6695566C78FC7999425F316B0703F1E637914F56493EC8765。ZIP SHA256 87d246d6df6d4e3a3e0767c7150456a6d977f5c37eda812df706cc0516330546。
- 391 项光学、155 项 LUT、334 项 Route A / 帧率回退、额外 44 项外 V 检查均通过（重跑日志 rebuilt-*.txt）。7 张原创艺术贴图重生成后 PNG 字节全部一致。资源包对比确认 OceanTop / BlastMist、两张内置纹理与 0.4.4 完全一致，WakeField 只有目标 GPU 程序改变，渲染状态及变体不变。
- candidate-* 文件属于历史验收记录。其原有相对路径指旧候选目录；保存它们是为了历史来源和记录，不是运行时依赖。历史实际游戏截图、视频及日志并非制作和编译输入，不应进入公开源码与发布包；若需要再次复算真实游戏旧帧测量，则必须留存原始 QA 样本（不属于本次源码重建）。本次未在真实游戏中安装或重新测量帧率。
