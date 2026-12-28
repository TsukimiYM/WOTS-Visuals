# WOTS-Visuals

[中文](README.md) | **English**

![WOTS-Visuals](docs/images/cover.png)

*Promotional cover (AI-assisted artwork, not an original in-game screenshot).*

A collection of visual enhancement plugins for *War on the Sea*, focused on ocean rendering and combat effects without changing gameplay, save files, or original audio.

> Version: **0.4.1** ｜ Environment: *War on the Sea* (Direct3D 11 / Shader Model 5.0) · BepInEx 5.x

**Local 0.4.1 integration:** Four Cache1 styles are selected independently per new visual. Hot-empty-skip is loaded on demand. Ocean retains sustained-FPS fallback, sinking-wake fading and the latest V-wave continuity fix. [Build, artwork and verification](docs/LOCAL-041.md).

This repository contains two independent BepInEx plugins. You can install either one on its own or use both together.

## Features

### WotsOcean — Ocean & Water Visuals
- **Ocean Optics & Ship Wakes**: Reworked water lighting, color grading, whitecap foam, and ship wake rendering.
- **Three Ocean Presets**: Includes `A Natural`, `B Crisp`, and `C Swell` presets that can be switched at any time.
- **Dynamic Surface Interactions**: Optional water foam and light mist from naval gunfire, plus surface ripples and boiling foam from shell, bomb, and depth charge impacts. Each effect can be toggled separately in the panel.
- **Live Settings Panel**: Press `Ctrl+F9` to adjust parameters, save settings, or switch back to vanilla ocean for comparison.

#### Ocean comparisons

These three pairs are offline Unity renders, not in-game screenshots. Vanilla Ceto is on the left; WotsOcean with the Natural preset is on the right.

| Scene | Vanilla Ceto | WotsOcean — Natural |
| --- | --- | --- |
| Sea State 5 · Aerial (whitecaps on) | ![Vanilla Sea State 5 · Aerial (whitecaps on)](docs/images/s5-aerial-vanilla.png) | ![Natural Sea State 5 · Aerial (whitecaps on)](docs/images/s5-aerial-natural.png) |
| Sea State 8 · Night | ![Vanilla Sea State 8 · Night](docs/images/s8-night-vanilla.png) | ![Natural Sea State 8 · Night](docs/images/s8-night-natural.png) |
| Ship Wake · Top-down | ![Vanilla Ship Wake · Top-down](docs/images/wake-top-vanilla.png) | ![Natural Ship Wake · Top-down](docs/images/wake-top-natural.png) |

### WotsCombatFX — Volumetric Combat Effects
- **Volumetric Effects**: Replaces stock explosions, smoke, fire, water plumes, mist, and muzzle flashes with animated volumetric effects.
- **Stability & Fallback**: Improved display stability when multiple transparent volumes overlap, with effect budgets, automatic cleanup, and native effects for unclaimed events; supported paths also fall back when a replacement cannot be submitted.
- **Two Quality Packs**: Available in **Low** and **HQ** tiers sharing the same plugin assembly, so you can choose based on GPU and VRAM.
- **Quick Toggle**: Press `Ctrl+Shift+F11` during combat to toggle replacement effects on or off.

> **Note:** `WotsCombatFX` uses `NavalFX` for its plugin folder and assembly name (kept from internal development). Extract the archive as packaged.

#### In-game screenshots

Screenshots captured in-game, showing the ocean, fire, smoke and water effects. Rights to original game imagery remain with their respective owners.

![Smoke after firing · Low-angle view](docs/images/ingame-smoke.jpg)

*Smoke after firing · Low-angle view*

| Muzzle flash · Wide view | Water splashes and wake · Top-down |
| --- | --- |
| ![Muzzle flash · Wide view](docs/images/ingame-flash.jpg) | ![Water splashes and wake · Top-down](docs/images/ingame-water.jpg) |

## Installation

1. Install **[BepInEx 5.x](https://github.com/BepInEx/BepInEx/releases)** (x64) in your *War on the Sea* directory and launch the game once to generate the plugin folders.
2. Close the game, download the plugin archive(s) from the Releases page, and extract into `BepInEx/plugins/` preserving folder structure:
   - Keep only one copy of each plugin to avoid duplicate loading.
   - For `WotsCombatFX`, pick **either** **Low** or **HQ** (start with **Low**; switch to **HQ** if you have plenty of VRAM).
3. Launch the game.

> **Uninstall:** Close the game and remove the plugin folder under `BepInEx/plugins/` (and its config file under `BepInEx/config/` if desired). Campaign saves are not affected.

## Paths & Hotkeys

| Plugin | Install Directory | Config File | Hotkey |
| --- | --- | --- | --- |
| **WotsOcean** | `BepInEx/plugins/WotsOcean/` | `BepInEx/config/com.tsukimi.wots.ocean.cfg` | `Ctrl+F9` Open/close settings panel |
| **WotsCombatFX** | `BepInEx/plugins/NavalFX/` | `BepInEx/config/com.tsukimi.wots.navalfx.v9.cfg` | `Ctrl+Shift+F11` Toggle replacement effects |

Both plugins load through BepInEx at runtime without replacing any base game files. Frame rate and visual output may vary depending on game version, GPU, graphics settings, and other mods.

## Bug Reports

If you run into rendering issues, conflicts, or errors, please open an issue with:
- Your game version (for example, `1.09a`)
- Plugin name, version, and quality tier (`Low` / `HQ`)
- Screenshots or a short clip showing the problem

## Building from Source

The two plugins live in `plugins/WotsOcean/` and `plugins/WotsCombatFX/`, each with its own build scripts, packaging flow, and release tags.

Building locally requires your own legally obtained copy of *War on the Sea*, BepInEx 5.x, and the corresponding build tools (this repository and its releases do not include base game assemblies). See the build guide inside each plugin directory for details.

## License & Disclaimer

- **License**: The source code is licensed under **GNU General Public License v3.0 (GPL-3.0-only)** with a **Host Application Linking Exception** under Section 7 of GPLv3 (allowing linking and running with the proprietary host game *War on the Sea*, Unity runtime, and BepInEx / HarmonyX, without waiving GPLv3 obligations for derivative works of this codebase). See [LICENSE](LICENSE), [LICENSE-EXCEPTION.md](LICENSE-EXCEPTION.md), and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
- **Disclaimer**: This is an independent third-party community project with no affiliation, partnership, or endorsement from Killerfish Games or any third-party mod team. *War on the Sea* and its trademarks belong to their respective owners.

For first-party artwork and source availability, see [Artwork and sources](ASSET-LICENSE.md).
