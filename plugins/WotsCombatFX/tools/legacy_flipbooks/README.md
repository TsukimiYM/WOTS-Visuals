# Legacy 2D flipbook source workflow / 旧版二维回退图集制作源

This is a developer-only, offline visual-art pipeline. It does not form part of the normal plugin build or change released effects. The installed art is still the approved, tracked assets/Flipbooks and assets/runtime-art. Do not replace it with a fresh render without deliberate visual review and updating the existing payload locks.

Copyright (C) 2026 TsukimiYM, to the extent of the owner's rights. The local author’s V9/V10 visual-rendering and atlas-writing sources are adapted here; the corresponding shader/compute source code is preserved (Git may normalize shader line endings). Root LICENSE, LICENSE-EXCEPTION.md and THIRD-PARTY-NOTICES.md apply. The optional Unity editor and its built-ins are user-supplied. No game asset, ship model, game DLL, reference recording, original audio, historical raw frame or geometry survey is bundled. The renderer draws cached artistic fields in an otherwise empty scene; it is not a simulation or gameplay subsystem.

## What is covered

| Accepted art | Original art generation | Frames | PNG pages |
|---|---|---:|---:|
| Bomb | V9 isolated matte | 276 | 9 |
| Shell | V9 isolated matte | 216 | 7 |
| Heavy | V10 isolated matte (Open cached fields, not the V9 Heavy art) | 288 | 9 |

- **atlas.py:** original V9/V10 straight-alpha packing operations, merged into one no-overwrite command; metadata/camera layout is the same.
- **render/LegacyMatte.cs:** isolated adaptation of the original V9/V10 visual renderer. The old preview camera loaded game-model fixtures and an ocean project before hiding them; this version eliminates the preview environment altogether.
- The five shader/compute files in render/ retain the original matte drawing logic. Transport.compute was identical in V9/V10 and is kept once.
- For V9, the existing three editable art-cache generators in inputs/water-transport/src are exactly the V9 source files, so they are reused rather than duplicated.
- The old V10 generation process itself is **not** included here. Its historical cached optical art fields are external, and its larger preview/legacy simulation workflow is not needed to draw them. Thus V10 is not claimed to be reproducible from zero using only this checkout.

See SOURCE-PROVENANCE.json for the original local source identities.

## 1. Draw a matte sequence from cached art (optional)

Run from plugins/WotsCombatFX. Supply a locally installed Unity **5.6.6f2**, D3D11 and the relevant external **visual-art cache**, not a game installation. Render-Matte.ps1 builds a small project in obj/legacy-flipbooks/<Run>/UnityProject, with its own output frames under matte/<family>. No game assemblies, game model, ocean fixture, original video or game launch is required.

V9 caches: for the corresponding family, <data-root>/Bomb or Shell must contain coupled.bin and waves.rgba16f. V10 Heavy cache: <data-root>/Open must contain the numbered volume frames 0000.bin through 0287.bin; <data-root>/ejecta_open.bin supplies the author’s existing visual particle data. Only the selected frames are read. Missing inputs are reported; there is no fallback to generating them silently. The V10 open-art cache does **not** require the original model/survey for this rasterization.

Examples (replace the placeholder paths with the local input and Unity locations):

    .\tools\legacy_flipbooks\Render-Matte.ps1 -Event Shell -DataRoot <V9-cache> -Unity <Unity.exe> -First 24 -Last 24 -Run preview
    .\tools\legacy_flipbooks\Render-Matte.ps1 -Event Bomb -DataRoot <V9-cache> -Unity <Unity.exe> -Run full
    .\tools\legacy_flipbooks\Render-Matte.ps1 -Event Heavy -DataRoot <V10-cache> -Unity <Unity.exe> -Run full

The optional First and Last select frame indices; omit them for a full family. Output is 1024×1024 RGBA data, bottom-up, read from the original crop. Re-use a run only for disjoint frame ranges. Existing frame files are never overwritten. A complete sequence is large: much more disk than the finished flipbook.

For rebuilding V9 cached art in an isolated workspace, copy the existing three generators from inputs/water-transport/src to an empty obj/legacy-flipbooks/v9-source/src; their historical contract and order are documented in the plugin README. The generated family directories and files are written outside tracked assets. The check below used existing historical caches and did not redo this upstream baking stage.

## 2. Pack, compare and edit

Python with NumPy and Pillow. The reference comparison used NumPy 2.5.5 and Pillow 13.0.0. Exact compressed PNG bytes may otherwise depend on the library versions.

    python -B tools/legacy_flipbooks/atlas.py Bomb --matte-root obj/legacy-flipbooks/full/matte
    python -B tools/legacy_flipbooks/atlas.py Heavy --matte-root <V10-existing-matte>
    python -B tools/legacy_flipbooks/atlas.py Shell --matte-root <V9-existing-matte> --check
    python -B tools/legacy_flipbooks/atlas.py Heavy --matte-root <V10-existing-matte> --check --page 0

Normal output is obj/legacy-flipbooks/Flipbooks/<family> (use --out with another empty subfolder under obj/legacy-flipbooks if needed). --check reconstructs each page in memory, compares decoded pixel arrays and exact encoded PNG byte hashes against the tracked accepted pages, and checks the full family’s layout unless --page is specified. It writes nothing. All routine release builds continue using the accepted tracked art. A reviewed edit would require separately updating the existing locks.

## 3. Previous inputs to keep locally / 老工程保留边界

**快速中文结论：** 三种旧图集已补入独立的透明底渲染器和原图集打包器，发布版贴图及安装包保持不变。从原透明帧重新编码的 25 张 PNG 和三份布局完全一致。新独立渲染器使用现有美术缓存试验三个单帧，效果近似原片，但未从零重新烘完所有历史输入。V9 的三个缓存生成脚本已在库内；V10 必须保留旧 Open 目录和 ejecta_open.bin（或另行保存等效经过核验的素材）。不用为了这三份图集留原 Unity 预览场景及游戏模型；若必须无误差还原旧 PNG，可保留原透明帧，不代表游戏日常安装需要它们。


For these three installed flipbook families alone, the isolated renderer replaces the old Unity_Kongo_R2_v9 and Unity_Kongo_R2_v10 editor scenes. The preview ships, sea fixture, original model, rendered comparison videos, old Unity caches and unrelated preview frames are not needed by this source tool. Other projects may still depend on them.

- V9: historical Bomb/{coupled.bin,waves.rgba16f} and Shell/{coupled.bin,waves.rgba16f} keep the previous cache input (about 597 MiB together). The matching editable generators are already tracked. Keep them if exact recreation of this known cache has not been checked.
- V10: retain Open/ (288 original optical volume frames, about 1.01 GiB) and ejecta_open.bin in the author's private art workspace, or preserve another verified copy, for this renderer. There is no checked-in substitute for those exact old cached fields. If intending to reproduce the older upstream art from scratch, retain the historical source-generation workspace too until that gap has been explicitly addressed.
- The old matte frames are optional as visual reference/verification material but necessary to guarantee exact historic PNG re-encoding without render differences: V9 matte/Bomb and matte/Shell under Unity_Kongo_R2_v9, V10 matte/Heavy under Unity_Kongo_R2_v10. Keeping the final tracked PNGs preserves the released picture without these large caches. Deleting all old data is not the same as preserving the entire upstream source-generation chain.

Do not copy or redistribute private fixture assets to make a historical proof reproduce. Only distribute files that the author is entitled to distribute.

## Verification boundary

The 25 accepted PNG atlas pages and all three layouts were rebuilt from existing historical raw matte frames. All 25 PNG files matched byte-for-byte. The separated Unity renderer also produced frame 24 for all three families with the existing cached art; compared with the old raw frames, the visible pixel count, nonzero-alpha bounding box and peak alpha were identical for each. Exact RGBA pixel match at that frame: Bomb 99.9849%, Shell 99.9667%, Heavy 99.9248%. This is an isolated real-renderer smoke check, **not** a full renderer bit-for-bit recreation, a fresh upstream cache bake, or an in-game acceptance test.

The original package build inputs are not changed by this additional source folder. No original install packages, release drafts, game files, game assemblies, old art directories or gameplay were changed in this work; there is no runtime dependency on the tools here.
