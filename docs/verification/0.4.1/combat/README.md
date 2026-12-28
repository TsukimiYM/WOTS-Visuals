> 上游历史验收说明。下文的原始 MP4、逐帧图、回滚包和完整原始日志位于本机历史档 work-combatfx-cache4_4.zip 内的 delivery/；节选到 Git 的是数值记录，不能把原报告视为本次重新实测。见仓库 docs/archive-041/README.md。

# CombatFX 4_4 · 四组炮口特效
**安装：HQ 或 Low 只选一个，不动 Ocean。** 先备份 `BepInEx/plugins/NavalFX` 整目录，再完整解压所选包，见 INSTALL.md。未代装进任何游戏。
- 面板 **1**（默认）：每生成一个特效，从 2ccc、最新 3c、3cc、3ccc 中独立等概率抽一次；允许重复，本次火烟始终配套。四座炮塔生成四个实例就抽四次。
- **4-3a**：此时才预热 **hot-empty-skip**，准备好前新特效仍走四选一。切回 **1**，新特效立即回四选一；现存 hot 烟雾自然结束后再释放其专用资源。旧 **Random** 是另一个明确选择的混合模式。
- **先看 01_Kongo_four_styles_1x.mp4**：四种原速对照。04 是四种重叠转镜头，05 是各自与原作同帧对照；点火亮芯受场景遮挡，并非像素完全相同。
- 原 2ccc 交付整套在工作区 `rollback-prev-default2ccc/delivery`。源码包独立可重建；普通与 Full 已比对当前宿主引用，未替你开战测试。详见 proof/RESULTS.md，以及 SHA256SUMS.txt。
