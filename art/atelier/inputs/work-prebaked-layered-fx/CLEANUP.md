# 清理后的保留清单

本次只清理了 work-prebaked-layered-fx 内确认无须重复保存的中间文件，没有改动游戏、原插件、主库、其它实验或原始交付文件。

- 原目录：29,655,573,374 B（约 29.66 GB）。
- 永久移除 4,041 份中间文件，共 27,873,615,434 B。除去新增的无损归档和精简校验后，剩余约 2.25 GB，净节约约 27.41 GB（92.4%）。
- 其中 48 份重复或可无损重建的原始 RGBA/净底共 23.924 GB；3,720 个重复抽帧 PNG 共 1.144 GB；34 份被淘汰的早期实验原始流共 2.629 GB；旧网格、Unity Library 和 Python 自动缓存共 0.177 GB。

## 仍保留

1. Run-Recommended.ps1、完整 Unity 工程源码、原始材质、36 个 bake64 页和 36 个 coverage 页。此目录可直接继续研究；Unity Library 下次启动自动重建。可移植源码 ZIP 未改动，原 SHA-256 为 370EA4358E41C987CC118BADF9D2D8DC53EEB01516FBCB9A136DA0AB4B883B94。金刚号本地 fixture 依旧按 README 的已有路径引用，没复制或改动游戏数据。
2. preview/ 下完整的 15 个原速 MP4；4-3c/候选的 14 段最终 FFV1 无损 A/B 母版，以及早期 4 段 A/B 母版，均保留。还把 4 份无特效净底保存为 FFV1 无损视频。22 个母版全部回算至原始 RGBA SHA-256 一致，不受 MP4 压缩影响。
3. 全部审计页、接触图、关键细节图片、每帧误差、重复渲染证明、GPU 计时原始 CSV、显存和点光对照。早期独立复跑中略有差异的 4 份净底/画面，通过 638 个单字节覆盖值和对应校验可无损还原；其它对应文件通过已确认的相同 SHA 复用母版。34 个废弃探索流保留最差帧 PNG、误差统计、原始 SHA 与原始日志；其整段过时原始流不再保留，不能据摘要宣称这些旧实验仍可逐字节恢复。

## 如何复核

- README.md、RESULTS.md、NEXT.md、VISUAL-REVIEW.md 和 SHA256SUMS.txt 是清理前的原始交付记录，未改写。当前留存文件以 SHA256SUMS-retained.txt 为准，记录本次清理精确路径和体积的是 evidence/cleanup-removed-files.csv 与 evidence/cleanup-inventory.json。
- evidence/compact-media.json 记录现存 18 段 A/B、4 段无特效净底，以及每份 FFmpeg 无损还原过滤器和 SHA；evidence/compact-sparse.json 提供独立复跑的小补丁；evidence/retired-raw-summary.json 记录已淘汰分支的证据，配合 evidence/retired-samples/ 的关键帧。
- 原始材料与原始渲染脚本保留；运行新一轮仍按 README 的流程即可。清理后原始流和 PNG 不是预先展开状态，仅按需恢复。比如在此目录执行：

```powershell
# 仅验证（不生成大型文件）
python tools/restore_compact_media.py burstVisual/HQ/kongo.rgba
python tools/restore_compact_media.py finalrepro/Low/kongo.clean
# 确需旧原始流时才指定输出；不覆盖已有文件
python tools/restore_compact_media.py burstVisual/HQ/kongo.rgba --output burstVisual/HQ/kongo.rgba
# 如需 PNG，独立目录中可用 D:\Tools\yt-dlp\ffmpeg.exe 解码相应无损 MKV
```

旧分支不要当作新原型的基线；继续优化以 Run-Recommended.ps1 和当前保留的 4-3c 对照为准。未重新渲染或安装任何文件。
