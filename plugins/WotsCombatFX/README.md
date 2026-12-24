# WotsCombatFX

Windows，BepInEx 5.x，自备游戏程序集、.NET SDK 与 Python 3.8+。从本目录运行：

    .\Build.ps1 -GameRoot C:\Path\To\WarOnTheSea

可用 `-ManagedRoot` 与 `-CoreRoot` 单独指定两个引用目录。此命令只写项目内 obj、dist，不修改游戏。成品见 dist；[安装与回退](INSTALL.md)。两个插件分别构建，运行时互不依赖。发行构建不启用开发日志。

Windows: supply a legally installed host and BepInEx 5. Build as shown; the packages in dist install into BepInEx/plugins. No game dependencies are redistributed.

美术重建：Python 3.10/3.11 + NumPy 1.24.3；运行 python tools/build_c5.py --check 对照六个炮口焰文件。其他冻结烘焙文件的来源见素材说明。

### 可编辑素材 / Art sources
- 2D fallback: assets/Flipbooks contains the authored PNG atlas pages, not screenshots from the game. tools/rebuild_art.py verifies BC3 pages against the frozen runtime inputs.
- 3D additional spray: tools/bake_water_g2.py; standard water: inputs/water-transport/src/water.py, surface.py, contact.py in that order, then tools/bake_water.py --source inputs/water-transport --out obj/water. Original transport buffers are generated, not stored.
- Explosion volumes: tools/bake_blasts.py; requires OpenCL and NumPy. Generate into obj while experimenting.
- Muzzles: tools/build_c5.py with pinned Python/NumPy plus the eight frozen editable inputs in inputs. Upstream creation of the source R2/C4 volumes is separate from their C5 rebuild.
- Shader compilation with Unity 5.6.6f2: Bundle.ps1 -Unity <Unity.exe>. The packaged shader bundle is pinned; a modified shader also requires updating its identity and payload locks deliberately. QA.ps1 -Unity <Unity.exe> -Tile 256 (or 512) renders the actual packaged DLL in an isolated editor scene, not the game.

Rebaking the shader writes only to obj/shader-bake. The release bundle and its CRC are never overwritten by an editor test. A Unity AssetBundle can have different archive IDs even when its shader program data are identical; the release uses the checked-in certified bundle.

验证重新封装的效果而不替换发布基线：用 UnityPy 1.25.4 执行 `python ../../tools/compare_shader_payload.py vendor/navalfx_card.bundle obj/shader-bake/navalfx_card.bundle`，三项 Shader 均须匹配。
