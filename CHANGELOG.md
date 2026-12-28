# Changelog

## 0.4.1 (local release; not published)

- CombatFX: four Cache1 art sets (1-2ccc, 1-3c, 1-3cc, 1-3ccc), independent per visual instance. Optional hot-empty-skip is loaded on demand and retired after existing smoke clears. HQ and Low are separate install packages.
- Ocean: merged the 0.4.4 experimental line (sustained frame-rate gate, sinking residue, event handling) and subsequent V-wing continuity candidate; 0.4.1 is the formal shared release number, not a feature downgrade.
- Checkout-relative source and asset restoration, separate verification of production packs and editable art. No game installation or remote release is performed by the build.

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
