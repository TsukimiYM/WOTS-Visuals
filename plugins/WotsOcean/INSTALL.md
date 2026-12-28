# WotsOcean 0.4.1 · 缅因号 V 字波分段浪峰候选（基于 0.4.4）
不改 CombatFX 文件和默认选项，面板继续调用已装 CombatFX API。临时性能保护不保存/改写海面选项：连续 <5 FPS 严格超过 5s 切回原版，连续 >=30 FPS 严格超过 5s 重新接管。手动 Vanilla/off、水下、设备异常仍优先。无固定活动视觉数量上限，真实显存/分配失败仍安全停用，不保证高密度场景帧率。


## 外侧 V 字白沫与渐变

仅供 Windows、BepInEx 5.x、D3D11 / SM5 手动测试。以 0.4.4 为基线，按合库编号打包。保留原生船首浪峰的间隔，两峰之间仅保留稀疏碎沫和渐淡的青色余迹。邻近浪峰的边缘使用水面纹理打散，不依赖舰艏入水检测。保留舰尾转弯修复、插件 ID 和设置。外侧 V 字的白沫、过渡色和青色余迹按同一时间比例延伸，低速增加白沫强度。贴舰泡沫和舰尾中心尾流沿用上一版。**请同时替换 DLL 和资源包**，本版资源包为 17,080,569 字节，CRC 为 3953676129。无需改动 WotsCombatFX、存档或配置。

## 安装

1. 退出游戏。运行 `Get-FileHash -Algorithm SHA256 .\WotsOcean-0.4.1.zip`，与交付目录的同名 `.sha256` 核对。
2. 将测试 ZIP 解压到 `BepInEx\plugins\`，允许覆盖原 `WotsOcean` 文件夹的同名文件。确认只有一份 `WotsOcean\WotsOcean.dll`，并且它与 `wots_ocean_wake.bundle`、`assets`、`licenses` 和 `MANIFEST.sha256` 在同一层。不要解压源码包到游戏。
3. 在海面视角按 Ctrl+F9，选择自动或指定海域。围绕同一艘航行舰船往返转镜，检查船首航迹。沉没时检查白色船形轮廓，再切水下并返回，观察余沫能否接续。飞机落水可以与大口径炮弹落水同屏对照。

## 可选炮口焰选择

同时加载配套的 WotsCombatFX 0.4.1 本场版（HQ 或 Low 二选一，接口 v2），进入战斗后，按 Ctrl+F9，在海面效果开关下方找到 **CombatFX muzzle flash**。可选 **4-3a**（默认）、**1**（Cache1）、**Random**（每次生成独立二选一）。每场战斗从 4-3a 开始。切换仅影响本场下一次及之后的新效果，Save settings 也不会保存炮口焰。已经出现的火焰和余烟不变。此项独立于海域、海面总开关和 Gun blast on water。

未安装、旧版或接口未就绪时隐藏整行。原先的 v1 接口会自动写配置，因此这里不会调用它。单装这版 CombatFX 固定使用 4-3a。本包不含 CombatFX。

## 范围与回滚

飞机和舰船余沫跟随海面总开关。弹药开关仍单独控制弹药。水下、外部材质接管、未知节点、容量不足或绘制失败时保留原路径。返回水面可按舰船仍持有的显示对象找回沉没余沫，飞机只处理绑定期间捕获的出池事件。

临时关闭时可选面板原版模式。要回滚，退出游戏，将候选目录移出 plugins，重新解压原先使用的完整发布包。如原先未安装 WotsOcean，移走候选目录即可。

## English

Exit the game and verify the ZIP against its adjacent SHA-256 file. Extract the test ZIP into BepInEx/plugins and replace the matching WotsOcean files together. Use one copy only. With a ready WotsCombatFX v2 battle API, Ctrl+F9 shows CombatFX muzzle flash. Choose 4-3a (default), 1 (Cache1) or Random (per effect). Applies to new effects in this battle only. The next battle starts at 4-3a. The row is hidden without the API. To roll back, exit the game, move the candidate out of plugins and extract the previous complete release if desired.
