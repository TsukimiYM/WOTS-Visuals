# Cache1_2c · 火团轮廓与边缘（实验包）
基于已封存的 **Cache1_1**。这里只改变游戏里可选的 **样式 1**；保留 4-3c 插件的默认样式、回退逻辑和其他原有特效。没有写入游戏、主库或旧缓存。

**先看** `delivery/00_Cache1_2c_轮廓对照.png`（四个同尺度瞬间），再看 `delivery/01_Kongo_Cache1_1_vs_1_2c.mp4`（同一金刚模型与镜头，左 1_1、右 1_2c，含原速完整消散）。冻结事件绕视见 02；明暗背景、大小档与前后遮挡见 03。三段均为静音，没有对 B 单独锐化、重构或放大。

- 起焰脖颈仍连成一个亮根；火冠不再沿一圈等高膨胀。侧面的高肩、鞍部和较窄的橙金亮褶与暗褶拉开，薄的外沿透出背景，较厚的烟边仍然有重量。不是给整个火团套模糊或改小。
- 烘焙和材质按特效自身的三维坐标取样，沿用双 48³ 时序场、原有 HQ/Low 采样档与尺寸；没有重新引入相机面片，也没有从参考图提取纹理或临摹煤气罐爆炸形态。在极近距离检视时，48³ 带来的较宽纹理仍可见。
- 在 Unity 5.6.6f2 / D3D11 的金刚场景看过两个小样后定稿。实渲 A/B 合计 3,724 张；D 盘 FFmpeg 从无损母版逐帧回读，1,862 对全部与 Unity 原始 RGB 一致。1.25 秒起，直至消散的 271 帧新旧完全一致。性质是离线金刚场景验收，不代替实际 WOTS 游戏验证。
- 在 720p 的隔离金刚镜头，四团的逐对 GPU 耗时中位变化：HQ **+0.35%～+2.66%**、Low **+0.31%～+3.60%**。这是外形改版，不是提速版，更不能从中换算游戏帧率。详见 `review/visual-review.md`。

## 试装与回退
1. 退出游戏。把现有 `BepInEx/plugins/NavalFX` 整个移到游戏目录之外备份；不要把两份插件 DLL 留在 plugins 中。
2. 在 `delivery/` 里选 **HQ 或 Low 的一个 ZIP**，把 ZIP 内 `NavalFX` 整个解压到 `BepInEx/plugins/`。两包都基于 4-3c；此包不是 4-4 的增量补丁。
3. 进战斗，在兼容的海面插件面板将炮口焰切到 **1**。未选 1 时默认仍走原主样式；随机挡不适合做 A/B。建议同一艘船同一镜头比较近侧/俯视，并检查细小火焰是否还贴着同一空间位置。
4. 回退：退出游戏，移出测试版 `NavalFX`，把原备份放回原位。没有安装或改动海面插件；不需要更改存档。

## 文件与复现
- `assets/` 与 `sources/`：当前美术资源、原创造型脚本所需的底材、冻结 A 侧源文件；`src/` 为当前插件源码；`candidate/` 留有实际编译的 DLL 和 bundle。授权说明见 `licenses/`。当前包保留 4-3c 的插件身份/版本，辨认请用 SHA，不要只看 DLL 版本。
- `delivery/package-lock.json`：HQ/Low 整包哈希、相对上一版变更的五项及其前后哈希；每档其余 58 个有效载荷未改。根部 `SHA256SUMS.txt` 是交付树清单。运行 `python -B reproduce/seal.py` 只读验证。
- 在此目录运行 `.\reproduce\build.ps1` 烘焙、构建签名和打包；加 `-VisualReview` 生成全套无损母版、抽帧和三段视频。使用 Python（numpy、Pillow）、.NET SDK、Unity 5.6.6f2、D:\Tools\yt-dlp 的 FFmpeg/FFprobe。默认游戏和 Unity 路径可用 `-GameRoot`、`-Unity` 指定。上游输入：同工作区 `work-combatfx-cache4_3c/dist` 两份基包、同级 `cache1_1/delivery` 两份冻结对照包；渲染模型从同级 `cache1/review/local-fixture` 只读加载，没有再打包游戏模型或参考素材。本次实际逐项执行了烘焙、签名、编译、打包、渲染、解码和检查；总入口把这些命令串联，不声称在另一台机器完成全流程测试。
- `review/Cache1_2c_Comparison_Lossless.mkv` 与 `review/index.json` 是全部逐帧 RGB 对照的无损母版及索引。无需重启 Unity 即可用 `python -B reproduce/restore_frames.py` 还原成对的所有原始像素 PNG；`--check` 只解码或比对已有 PNG。重建媒体：`python -B reproduce/publish_media.py all`；补充对照图/遮挡结果：`python -B reproduce/inspect_art.py`。
- 正式隔离 GPU 测量：先构建，再在空闲显卡运行 `.\reproduce\run-review.ps1 -Set paired12` 与 `python -B reproduce/gpu_paired_summary.py`。GPU 计时插件只参与验收，不随游戏 ZIP 分发。
- 只清除本目录可重建的原始帧、Unity 导入缓存、烘焙中间产物与编译中间件。保留两次小样证据、最终对照、关键原分辨率静帧、所有必要源码和母版；清理记录见 `review/proof/cleanup.json`。
- 两份上游 ZIP 目录不可用时，构建会从本实验包自带的 ZIP 复用未更改的 58 项负载，只替换自己的 5 项，整套资源不必再从旧实验目录收集。独立复包自检命令：python -B reproduce/selfpack.py --verify；两档均须逐字节生成与交付相同的 ZIP。
- 所称逐字节复包，指使用已交付 DLL、纹理和 bundle 重新生成两个完整 ZIP。若在另一份 Unity 项目里从零重烤，生成的资源 GUID 可能不同；构建会重算 bundle 签名，不把新烤的文件 SHA 说成与交付必然相同。