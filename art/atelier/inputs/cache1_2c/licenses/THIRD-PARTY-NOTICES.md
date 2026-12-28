# Third-Party Notices / 第三方组件声明

本仓库及发行包**不包含、不分发**任何第三方二进制文件、游戏本体程序集、游戏资源或反编译代码。用户须自行准备合法获取的 *War on the Sea* 游戏本体与 BepInEx 运行环境；用户自行安装的修改版游戏程序集及其他第三方模组同样不在本仓库及发行包范围内，其版权与使用条款归各自权利人所有。

This repository and its release packages do **not** bundle or redistribute any third-party binaries, game assemblies, game assets, or decompiled game code. Users must supply their own legally obtained copy of *War on the Sea* and BepInEx. Any modified game assemblies or third-party mods installed by the user remain subject to the copyrights and terms of their respective rights holders.

---

## 编译与运行时依赖 / Compile-Time & Runtime Dependencies

| 组件 | 协议 | 用途与获取方式 |
| --- | --- | --- |
| [BepInEx 5.x](https://github.com/BepInEx/BepInEx) | [MIT](https://github.com/BepInEx/BepInEx/blob/v5.4.23.2/LICENSE) | 插件加载器与编译期引用，由用户自行安装，与 GPL-3.0 兼容。 |
| [HarmonyX](https://github.com/BepInEx/HarmonyX) / Harmony | MIT | 随 BepInEx 提供的运行时补丁库与编译期引用，与 GPL-3.0 兼容。 |
| Unity 运行时及编辑器 | 专有许可 | 宿主运行环境、着色器与 AssetBundle 构建环境，由使用者自行合法获取。 |
| *War on the Sea*（含适用扩展环境） | 专有许可 | 宿主游戏与本地构建引用，由使用者自行合法获取与安装。 |

凡经许可引入的外部依赖或组件，其原有版权与开源协议均保持不变，不因被本项目引用而发生变更。

---

## 归属与免责声明 / Attribution & Disclaimer

- *War on the Sea* 及相关商标与权益归开发商 Killerfish Games 所有。本项目为独立开发的第三方社区插件，与 Killerfish Games 及任何第三方模组团队均无隶属、合作、授权或背书关系。
- 公开仓库与发行包仅包含拥有合法分发权的项目自有代码、着色器与必要资源，绝不夹带游戏本体文件、专有程序集、反编译宿主代码、无再分发权的第三方美术素材或用户个人数据。
- `WotsCombatFX` 的运行时程序集与配置目录沿用内部开发代号 `NavalFX`。
