<!-- Candidate 0.4.1 (0.4.4 baseline + Bow continuity), not installed. -->
# WotsOcean

Windows，BepInEx 5.x，自备游戏程序集、.NET SDK 与 Python 3.8+。从本目录运行：

    .\Build.ps1 -GameRoot C:\Path\To\WarOnTheSea

可用 `-ManagedRoot` 与 `-CoreRoot` 单独指定两个引用目录。此命令只写项目内 obj、dist，不修改游戏。成品见 dist；[安装与回退](INSTALL.md)。两个插件分别构建，运行时互不依赖。发行构建不启用开发日志。

Windows: supply a legally installed host and BepInEx 5. Build as shown; the packages in dist install into BepInEx/plugins. No game dependencies are redistributed.

### 海面资源与检查
- plugin/assets: the five installed atlases/LUTs. shader/Assets/WotsOceanV2: original shader sources and two textures used in the bundle. No game reference textures or editor binaries are distributed.
- In Unity 5.6.6f2 use the shader project (Gamma, Win64, D3D11) with -executeMethod BuildOceanV2.Run. Editing shaders intentionally requires reviewing the resulting UnityFS CRC, byte length and SHA-256 against plugin/src/Plugin.cs and tools/payload-lock.json. Normal builds use the accepted pinned bundle.
- After Build.ps1, run tests/Verify.ps1 on Windows for the optics, panel, LUT, pooled render restoration and interaction harnesses. The proof exercises an extracted release; it is not an in-game run.

Seven first-party texture inputs are accompanied by their procedural sources in tools/art. Run python tools/rebuild_textures.py to regenerate them in obj and compare their exact bytes. NumPy and Pillow are required; versions of compressors and numerical libraries matter for byte equivalence.

在本目录用 UnityPy 1.25.4 执行 `python ../../tools/compare_shader_payload.py --allow-editor-program-ids vendor/wots_ocean_wake.bundle BuildOutput/wots_ocean_wake.bundle`，对比全部 GPU 字节码、变体映射、渲染状态和纹理采样参数/像素，只允许 Unity 5.6 重编时给各 Pass 分配的 gpuProgramID 改号，不把封装字节差异当作图像变化。

