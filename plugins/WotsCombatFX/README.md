# CombatFX 4_4 · 四组 Cache1 按实例随机
默认是 2ccc、最新 3c、3cc、3ccc 每个新炮口特效独立等概率选择，可重复；每次只选一次，火和烟固定配对。hot-empty-skip 依旧是备选，在明确选择后才准备。
安装只选 delivery 下 HQ 或 Low 其中一档；先看 [安装/回滚](INSTALL.md)、[面板兼容](docs/OCEAN_API.md)。独立开发源在 WotsCombatFX-cache4_4-source.zip，旧的 2ccc 单组交付保存在 rollback-prev-default2ccc，之前的 hot44 回滚不动。
本地独立重建：`Build.ps1 -GameRoot "你的两洋路径"`；此命令只读取游戏引用、写工作区，不安装。用 `python -B tools/verify44.py` 核对所有发布文件。重新烘焙四个艺术源时先看 Rebuild-Four.ps1、Rebuild-2ccc.ps1、tools/freeze_four.py，日常构建无需重新烘焙。离线 GPU 验证用 Run-Four.ps1 -Tile 512 / 256 和 Run-FourPlayer.ps1，之后跑 tools/review_four.py 与 tools/four_contours.py。HQ/Low 的四组保留同样的可见艺术分辨率，备选与其他效果区分档位。
