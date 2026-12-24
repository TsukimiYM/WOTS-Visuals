# Changelog

## 0.4.0

Initial public release of *WOTS-Visuals*, containing two standalone visual plugins (**WotsOcean** and **WotsCombatFX**) that can be updated independently going forward.

### WotsOcean
- **Ocean Optics & Ship Wakes:** Reworked ocean lighting, color tone, whitecap foam, and ship wakes targeting Direct3D 11 / Shader Model 5.0.
- **Three Ocean Presets:** Added `A Natural`, `B Crisp`, and `C Swell` presets selectable from the settings panel.
- **Dynamic Surface Interactions:** Added water foam and light windblown mist from naval gunfire, along with surface ripples and boiling foam from shell, bomb, and depth charge impacts. Does not interfere with torpedoes or external 3D explosion mods, and each effect can be toggled separately.
- **Live Settings Panel:** Press `Ctrl+F9` to open the panel, save settings, or switch back to vanilla ocean for comparison.

### WotsCombatFX
- **Volumetric Combat Effects:** Replaced stock explosions, smoke, fire, water plumes, mist, and muzzle flashes with volumetric animated effects while keeping original audio, gameplay, and save files untouched.
- **Stability & Fallback:** Improved display stability when multiple transparent volumes overlap, with effect budgets, automatic cleanup, and native effects for unclaimed events; supported paths also fall back when a replacement cannot be submitted.
- **Low / HQ Quality Packs:** Added `Low` and `HQ` asset packs sharing the same plugin assembly (`NavalFX.dll`). Press `Ctrl+Shift+F11` during combat to toggle replacement effects.
