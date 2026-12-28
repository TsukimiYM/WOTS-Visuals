# Ocean ↔ CombatFX: API v2 (4_4 四组选一)
`ApiVersion=2`、`CanSwitch`、`GetMode()`、`TrySetMode(string)` 接口不改。模式只在当前战斗有效；Ocean 不在时，CombatFX 独立运行四组选一。
- `1`（默认）：cache1_2ccc、cache1_3c、cache1_3cc、cache1_3ccc 每个新视觉实例各抽一次，四者等概且允许重复。火与烟固定配对。只预载四组，不触碰 hot 专属资源。
- `4-3a`：兼容旧面板按钮，表示按需加载的 hot-empty-skip。兼容旧 `4-3b`、`4-3c`、`4-4` 别名。准备好之前继续用正常四选一。
- `random`（明确点击的旧 Random 按钮）：保留两种风格家族混抽，hot 准备好之后为 hot 1/2、四个 Cache1 各 1/8；不要将此按钮和默认四选一混淆。
- 切回 `1` 后新实例立即四组选一；旧 hot 烟留到自然结束。相机命令全部移除后再等一次 GPU 完成确认，销毁额外纹理、页缓冲、材质和 shader bundle；共享的四组不卸。
- API 的 GetMode() 是**用户请求**，不是异步资源的就绪通知。加载失败保留四选一；退出该模式再选可重试。
