# 本次验收后的清理

仅限 work-hot-empty-skip 新子目录。清理前 1,039 个文件 / 1,381,420,556 bytes（1.287 GiB）；删除后当下 362 个文件 / 429,463,798 bytes。清掉 **677 个、951,956,758 bytes（907.9 MiB）**。
补齐清理回执和最终哈希之后：**365 个文件，429,503,940 bytes（409.6 MiB）**。不是误把低重合的两版画面丢掉；真正独有的证据保留。

|清除项|文件数|MiB|
|--|--:|--:|
|control|33|371.87|
|reproof|407|525.83|
|Unity\Library|224|10.02|
|evidence|7|0.11|
|tools\final_evidence.py|1|0.01|
|tools\gpu_report.py|1|0.00|
|tools\make_preview_gallery.py|1|0.00|
|tools\media_audit.py|1|0.01|
|tools\release_lab.py|1|0.01|
|tools\review_panels.py|1|0.00|

* 第二套无操作对照的 16 个视频经验证和正式母版仅 456 个通道字节不同。用无损 XOR 文件保留这些差异；从正式 FFV1 母版加差分准确重建 3,656 张对照 RGBA 并与删除前各段 SHA 匹配。源容器哈希、时间表等价性、独立控制组 Unity 日志也保留。运行 python tools/control_delta.py verify 可独立复验；restore HQ/kongo 可重写该控制组的无损视频，像素精确，容器头不保证逐字节相等。
* 第二份工程从源包全新导入，在没有旧缓存的情况下重建 36 页和 36 个边界，72/72 与冻结版 SHA 完全一致，随后从公开入口真实启动 HQ 共 56 个对照样本，丢弃数为零。独立日志、原始测试 CSV、每份输入输出哈希在 review/rebuilt。只移除了它的重复源树和可重做的缓存。
* 主工程 Unity/Library 是可重导入缓存。7 份上一轮 JSON 与 6 个旧工具在冻结版源包内逐字节相同；上一轮资料没有被删除。
* 正式 16 条母版、音轨为空的轻预览、全量计时、72 姿态采样证据、人工放大与连续验收图、控制组差分和工作源码均保留。未动上一轮目录、游戏安装、存档或私人库。

完整源包 SHA256：3d6881a3dd08b46f19da8d9dfa38e795b5bb6ac92bd1a38ec54fba8f024635c4。SHA256SUMS.txt 对除自身外的所有保留文件列哈希。
