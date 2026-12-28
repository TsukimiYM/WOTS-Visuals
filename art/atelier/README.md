# Visual art atelier (0.4.1)

The files here are first-party art, editable authoring programs, and original source archives for the accepted four Cache1 variants and optional Hot Empty Skip study. Not installable game plugins. Production assets remain in plugins/WotsCombatFX. This tree references the exact same source roll archive and smoke banks rather than duplicating hundreds of MiB. manifest.json lists each materialized file, original provenance (historical, NOT runtime dependency), source path inside this checkout, size and SHA-256. License and game-art rights notices remain next to each materialized source.

From the root of WOTS-Visuals:

    python -B art/atelier/restore.py --verify-only
    python -B art/atelier/restore.py --out "E:\WOTS-art-session"

The destination must be new or empty and outside this checkout. Restore never overwrites edits. Requires Python 3.11+. If a checksum fails, stop: the edited production tree or archive may no longer match the art baseline. Preserve original archive and update the manifest after accepting a revision. Generated files, Unity Library/Temp, cache pages and rendered image sequences belong only inside the independent session.

## Current four Cache1 styles, art editing and preview

The four raw fire fields (2ccc, 3c, 3cc, 3ccc), 12 unique smoke banks and associated shaders/registration data are checksum-locked. The 3c/cc/ccc scripts share the 2c inputs for smoke adjustments. The 2c historical production compiler/packaging scripts are retained as reference, not independently runnable; historical predecessor packages are NOT required for current four-style regeneration.

Within restored cache1_2ccc:
- reproduce\bake.cmd generates the fire field using MSVC x64/OpenMP; registration.py creates the smoke registration-only study. Follow preserved README. Re-render reproduce\render.ps1 -Mode pilot or -Mode full.
- reproduce\roll.cpp is editable; current and previous smoke sequences, review controls, generator settings, shaders and fixed Kongo color/depth plates retained. Existing plates suffice for four-style reproduction.

Within restored cache1_3c:
- python -B reproduce\fields2c.py, reproduce\bake.cmd, python -B reproduce\plumes.py regenerate the three distinct fire fields and registered smoke banks. Use --only-3c for that revision alone.
- reproduce\render.ps1 -Mode ship, -Mode full, -Mode comparisons, or -Mode profile render the three variants and accepted 2ccc comparison. The selected 3c revision is the current accepted one. The historical SHA256SUMS in 3c is stale for some revised files and kept only as provenance. The new manifest is authoritative.

## Hot / layered art and rebaking

The cells.py and noise.py generators from the prior Cache4_3a art are also retained in both labs/tools. Run cells.py to regenerate roll128.rgba and roll80.rgba (tested byte-identical). noise.py is the procedural eddy field generator retained for art development; current packs do not consume eddy. Source archives for both prior research labs are unchanged; include original shader, editable noise banks, compute/C# code, native QA timer sources and compiled tools, build/review scripts.
- In restored work-prebaked-layered-fx: python tools\generate_shaders.py; .\Run-Recommended.ps1 -Mode bake -Tier both -Output my-bake; python tools\build_hulls.py.
- In restored work-hot-empty-skip: set LY_BANK_ROOT to the restored work-prebaked-layered-fx to reuse freshly generated pages OR rebuild its own pages as described in its README. Production hot page builder is retained under plugins/WotsCombatFX independently.

Historical reporting scripts may refer to earlier run artifacts. Source regeneration and production rendering do not require all historical evidence data. Original archives materialize below each lab's delivery and are retained with SHA locks. Older compact image sequences, deprecated variants, experimental benchmark pages and large temporary cache duplicates are not required for accepted styles. Do NOT run old cleanup scripts in the repo.

## Licensed external tools/optional preview data

Windows x64, MSVC x64/OpenMP for C++ regeneration, Unity 5.6.6f2 D3D11, Python 3 + NumPy/Pillow, PowerShell, FFmpeg/FFprobe (configurable, originally D:\Tools\yt-dlp) are needed depending on the task. None are distributed here. Fixed Kongo color/depth plates are present in author-provided research sources with PREVIEW-SCENE.md; rights in original art remain with respective owners. For historical true-model preview scenes, do NOT distribute or commit game-owned model packages. For those scenes, set LY_KONGO to <legally installed WOTS root>\WarOnTheSea_Data\StreamingAssets\default\unit\sea\kongo. The three model packages kongo, kongo_acc_gray and kongo_tex_gray match the prior fixture SHA-256 in ordinary Two Oceans, Full SPE and Steam installations. No original-game model bytes are copied in this atelier; the retired research fixture directory is unnecessary. For cache1_2ccc optional seed, pass that same directory with -KongoFolder. Current four fixed-plate art renderer and production build do not need model packages.
