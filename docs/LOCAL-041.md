# 本地整合版 0.4.1
本页区分**发行号**、旧工作目录的**实验编号**、可继续创作的**美术源**以及历史记录。没有安装游戏、推送、创建远程 tag 或公开发行。

## 安装包与回滚
从仓库根目录的 `dist/` 取 `WotsOcean-0.4.1.zip`，并在 `WotsCombatFX-0.4.1-HQ.zip` 和 `WotsCombatFX-0.4.1-Low.zip` 中选一个。按包内结构手动安装。先备份本机已有插件目录，不要覆盖个人配置。安装包放在 Git 忽略的 dist 里，可在干净检出中再造。两款插件仍可单独安装。基线是原本地库提交 be58a2a；需要回到旧库时在新目录检出它，不要重置正在编辑的工作区。旧候选的原始 ZIP（包括实验回滚版）、证据和源文件另外存放于 [本机历史档](archive-041/README.md)。

## 在干净检出中构建
先提供自己的合法游戏 Managed 程序集与 BepInEx 5.x core，安装有 Roslyn 的 .NET SDK 和 Python。无需另一个工作目录、网络、Git LFS 或已安装的这两个插件。在仓库根运行：

    .\Build-All.ps1 -GameRoot "E:\War on the Sea 1.09A"
    python -B tools/check_offline_041.py

如需迁移电脑，可通过 WOTS_MANAGED_ROOT/WOTS_BEPINEX_CORE 指到自己的 SDK 引用。无需随源码归档游戏、Unity、编译器或 SDK。构建只写当前检出，不写游戏目录。插件源目录保留验收时的 cache4_4 实验文件名，根 dist 的 ZIP 用正式发行名，内容没有二次打包。大页文件按32 MiB切片存入普通 Git，构建自动从库内还原、核对 SHA-256。不要使用 LFS 或旧工作目录来凑齐文件。

## 功能来自哪一版
- **CombatFX:** 默认 `1` 按新建视觉实例，用独立随机源在 1-2ccc、1-3c、1-3cc、1-3ccc 等概率抽取。单次火焰及后续烟雾始终同款，不是齐射只抽一次。可选 hot-empty-skip（面板4-3a）按需准备；切回后现有烟雾结束再回收，可在旧的显式 Random 模式中混用。双档四套注册动画、材质、着色器、分页数据和源码均在库内。
- **Ocean:** 不按候选名里的版本号倒退。采用 4_4/ocean（内部0.4.4）之后的最终 V 字波候选；原 FPS 持续时间保护、沉没尾迹渐隐和原海面功能保留。详见[具体源码差异和复验](ocean-041/README.md)。

## 美术编辑与验证
- [特效美术工坊](../art/atelier/README.md)：有生成器、可编辑原料、四套原始体积火场/分级烟雾、场景板、注册数据与 hot/layered 工程，可将创作目录重建到全新文件夹。运行 `python -B art/atelier/restore.py --verify-only` 可不写文件查来源完整性。四套火场、十二组烟雾以及 hot 的两档体积源重烘达到原始字节；用恢复的工程重新生成四套金刚各241帧，最终 MP4 与原始交付 SHA256 相同，181个解码帧也逐帧一致。具体证据见 [艺术复现记录](../art/atelier/verification/README.md)。不要只备份插件 DLL 或 dist 包。
- [海面工程](../plugins/WotsOcean/README.md)：含 Unity 5.6.6f2 工程、shader、原创贴图、生成器，及回归检查。重烘 Unity 材质时用该版编辑器与 D3D11；不同编辑器封装的文件字节可能不同，检查 GPU 程序和像素而不是用文件名判定。
- 要保留旧的可转镜头真实金刚模型研究场景（不是当前四套制作/固定机位预览所需），将 LY_KONGO 指向合法安装的 WarOnTheSea_Data/StreamingAssets/default/unit/sea/kongo。已核实普通两洋、Full SPE、Steam 中三个文件均与旧 fixture 的 SHA256 相同，不必另留旧研究目录。模型不进库，也不随插件分发。历史第三方参考图、视频及早期实验不是当前产品的生成输入。
- [独立包装核验](verification/0.4.1/independent-packages.json)记录三个成品的完整 SHA256；[Cache1 / hot 内容核验](verification/0.4.1/independent-cache1-hot.json)核对成对美术和可选资源。上游原始验收记录（含原路径及既往实验编号）是历史证据，不代表本次重新跑了实际游戏或帧率测试。
- 两个点名候选的私有历史档是额外保险；仅复制 Git 不会带走 .local。若要保留逐帧旧样张 / 回滚包，把 .local 的两个已校验 ZIP 另作备份。不要把整个 .local 推到远程。对其他未点名的外部工作区不能从这次归档直接推断可删除。 
