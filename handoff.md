# Cozy Valley (UASARVRURP) — Agent Handoff

## 1. Project Overview & Current State
- **Engine / Pipeline:** Unity `2022.3.62f1`, Universal Render Pipeline (`URP 14.0.12`), cross-platform Linux (Vulkan) & Windows (DX11/DX12).
- **Main Scene:** `Assets/Scenes/overworld.unity` (saved, clean).
- **Git State:** `main` synced with `origin/main` at commit `5f19d11` (`Remove non-interactive forageable lookalike props from overworld`).
  - Recent commits:
    - `5f19d11` Remove non-interactive forageable lookalike props from overworld
    - `b1cd92a` Mark binary TerrainData `.asset` files as binary in `.gitattributes`
    - `c96db9c` Add day-night cycle, farming/market/NPC loop, 27-slot bag UI, and GPU low-poly grass
    - `2968870` Expand overworld terrain, farms, outskirt houses, foliage, and region boundaries
- **Untracked local files:** `.ai-game-dev/` and `.agent/mcp.json` (do not commit).
- **Core Game Loop (Implemented End-to-End):**
  `Forage -> Sell at Shop / Ship in Bin -> Talk & Gift NPCs -> Unlock Relationship Perks -> Buy Seeds -> Plant & Water -> Sleep -> Repeat` (Story of Seasons-inspired slow-living + economics first-person game).
- **Target Deadline:** December 9, 2026.

---

## 2. Implemented Systems & File Map

### A. World, Terrain & Environment (`Assets/Scenes/overworld.unity`)
- **Terrain:** `Assets/Terrain/OverworldTerrain.asset` (`900m x 140m x 900m`, origin `(-225, 0, -225)`, heightmap `1025x1025`, alphamap `1024x1024`).
  - **6 URP TerrainLayers (`Assets/Terrain/Layers/`):**
    - `0`: `TL_Grass` (`PP_Ground_Green`)
    - `1`: `TL_DirtPath`
    - `2`: `TL_Cobblestone`
    - `3`: `TL_Riverbed`
    - `4`: `TL_CliffRock`
    - `5`: `TL_ForestSoil` (also painted beneath tilled farm plots)
- **Boundaries & Landmarks:** Natural bounding mountains, region transition boundaries (keeping players on paths between regions while free inside each region), rivers/waterfalls, outskirt cottages, town plaza.
- **Clutter Cleanup:** Removed `1,575` non-interactive decorative props (mushrooms, flowers, fallen logs/sticks, small plants, legacy static grass clumps) so players don't confuse decorative props with real forageables. All `52` real `ForageableNode`s and `352` decorative `Bush_*` props remain intact.

### B. Day-Night Cycle & Time (`Assets/Scripts/Time/`)
- **Hierarchy:** `Environment/Lighting/TimeSystem`
- **Scripts:**
  - `GameTimeManager.cs` (`CozyValley.TimeSystem`) — Tracks in-game `CurrentDay`, `TimeOfDay`, `NormalizedTime`, `OnMinuteChanged`, `OnDayChanged`, `OnPhaseChanged`, `SkipToNextMorning(float)`.
  - `DayNightPreset.cs` + `Assets/Settings/CozyValleyDayNightPreset.asset` — Sun/moon curves, ambient Trilight colors, fog, procedural skybox curves.
  - `DayNightLightingController.cs` — Rotates Sun/Moon lights, updates ambient/fog/runtime-cloned skybox.
  - `NightLightController.cs` — Smoothly fades street lamps & campfires on at dusk (`18:00–19:30`) and off at dawn (`05:00–06:30`).
  - `TimeHud.cs` — `showHud = false` (replaced by `GameHudUI`); debug hotkeys enabled (`[T]` speed, `[P]` pause, `[N]` next day).

### C. First-Person Player, Controls & Held-Item View (`Assets/Scripts/Player/`, `Assets/Scripts/Interaction/`)
- `FirstPersonController.cs` (`CozyValley.Player`) — Walk/sprint/crouch/jump/head-bob, `IsControlsLocked` + `SetControlsLocked(bool)` (automatically unlocks/shows cursor when UI modals are open), zone teleports on `F1–F5` (Home / Town / Forest / Lookout / Lake), fly toggle `F`, legacy telemetry overlay on `F9` (off by default).
- `FirstPersonHeldItem.cs` (`CozyValley.Player`) — Attached to `Player/CameraRoot/Main Camera` (`HandSocket`, `nearClipPlane = 0.05`). Renders the currently selected hotbar item in the player's right hand with sway, walk bob, equip raise, and pour/use animations (`PlayUseAnimation`).
- `IInteractable.cs` & `PlayerInteractor.cs` (`CozyValley.Interaction`) — Center-screen `RaycastAll` (`4.2m`), `[E]` or Left-Click to interact; Left-Click with no target eats held edible items to restore Energy.

### D. Core Items, 27-Slot Inventory & Bag UI (`Assets/Scripts/Core/`, `Assets/Data/Items/`, `Assets/Scripts/UI/`)
- `ItemDefinition.cs` (`CozyValley.Core`) — ScriptableObject (`Tool, Forage, Seed, Crop, Gift`, buy/sell prices, `staminaRestore`, seed `harvestItem`/`growthDays`/`cropVisualPrefab`, FPS `heldVisualPrefab`/transform offsets).
- **15 Item Assets (`Assets/Data/Items/`):**
  - Tool (1): `Item_WateringCan`
  - Forageables (4): `Item_WildBerry` (12g, +12E), `Item_ForestMushroom` (16g, +10E), `Item_Wildflower` (14g), `Item_FallenTimber` (18g)
  - Crops (5): `Item_Carrot` (28g, +15E), `Item_Wheat` (22g), `Item_Tomato` (34g, +16E), `Item_Pumpkin` (65g, +22E), `Item_Watermelon` (85g, +30E)
  - Seeds (5): `Item_CarrotSeed` (10g, 1d), `Item_WheatSeed` (8g, 1d), `Item_TomatoSeed` (14g, 2d), `Item_PumpkinSeed` (25g, 3d), `Item_WatermelonSeed` (34g, 3d)
  - Starter loadout: `Watering Can`, `Carrot Seeds x3`, `Wheat Seeds x2`.
- `PlayerInventory.cs` (`CozyValley.Core`) — **27 total slots** (`HotbarSlotCount = 9` [0..8], `BagSlotCount = 18` [9..26]). Supports atomic `AddItem`/`RemoveItem`, `SwapOrMergeSlots`, `QuickMoveSlot` (Hotbar <-> Bag), `RemoveAtSlot` (protects Tools), and `SortBag`.
- `GameHudUI.cs` (`CozyValley.UI`) — Top-left controls hint (`[H]`), top-right Day/Time/Phase/Gold/Energy bar, center crosshair & `[E]` prompt, toast feed, bottom 9-slot hotbar + selected item hint. Uses uGUI `UnityEngine.UI.Text` with `LegacyRuntime.ttf` (`Arial.ttf` fallback) — no TMP Essential Resources dependency.
- `InventoryBagUI.cs` (`CozyValley.UI`) — Wired to `GameHudCanvas/InventoryBagPanel`. Toggle with `[I]` or `[Tab]` (`[Esc]` closes). Inspect items, **Move/Swap/Merge**, **To Bag / To Hotbar**, **Eat**, **Drop 1 / Drop All**, and **Sort Bag**.

### E. Foraging & Tweakable Proximity Highlight (`Assets/Scripts/World/`)
- `ForageableNode.cs` — **52 nodes** under `Environment/Forageables` across HomeMeadow, ForestWoods, LakeShore, EastMeadow (`-4` Energy to gather, respawns daily on `OnDayChanged`).
- `PickupHighlightSettings.cs` + `Assets/Settings/PickupHighlightSettings.asset` — Single live-tweakable asset controlling pickup glow radius, color, emission intensity, pulse speed, scale boost, and floating beacon dot.
- `ProximityHighlight.cs` — Attached to all 52 `ForageableNode`s.

### F. Farming, Watering, Wells & Sleep (`Assets/Scripts/Farming/`, `Assets/Scripts/UI/`)
- `FarmPlotTile.cs` — Attached to **44 flush tilled dirt plots** (`PlantingArea/EmptyPlots` [8] + `PlayerWestFarmland/EmptyPlots` [36]) using persisted `Assets/Settings/TilledSoilBorder.mat` & `TilledSoilDry.mat`. Supports Plant (`-3E`), Water (`-2E`, `-1W`, darkens soil), Overnight growth on `OnDayChanged`, and Harvest (`-2E`).
- `WateringCanState.cs` (`12/12` water synced to `GameHudUI`) & `WaterSourceInteractable.cs` on **8 Wells** across the valley (`HomeWell`, `WestFarmWell`, `PlazaWell`, etc.).
- `SleepDoorInteractable.cs` (`MainFarmerHouse/SleepDoorTrigger` with `Assets/Settings/PorchWelcomeMat.mat`) + `SleepSummaryUI.cs` (`GameHudCanvas/SleepSummaryPanel`) — Advances to `06:30 AM` next day, restores full Energy, reports crop growth, Shipping Bin payout, Mayor Arthur's stipend, and the new day's Hot Demand item.

### G. Dynamic Market Economy, Shops & Shipping Bin (`Assets/Scripts/Economy/`, `Assets/Scripts/UI/`)
- `PlayerEconomyAndStamina.cs` — Starting `100g`, `100/100` Energy, events for HUD & toasts.
- `MarketEconomyManager.cs` (`Environment/Economy/MarketEconomyManager`, 14-item catalog) — Daily supply/demand multipliers (`0.70x–1.35x`), daily **Hot Demand** (`1.45x` sell price), oversell penalties via `RecordSale`, daily rebound for unsold goods, relationship sell bonus & seed discount support.
- `ShopInteractable.cs` & `ShopUI.cs` (`GameHudCanvas/ShopPanel`) — Buy/Sell uGUI panel scanning all **27** inventory slots:
  - **`GeneralStoreCounter`** at `(276.0, 12.0, 177.2)` — *Bram's General Store* (sells Carrot/Wheat/Tomato seeds, buys goods).
  - **`FloristCounter`** at `(318.2, 12.0, 168.0)` — *Flora's Seed Shop* (sells starter seeds; unlocks Pumpkin & Watermelon seeds at **2♥ with Flora**).
- `ShippingBinInteractable.cs` — **`HomeShippingBin`** beside `MainFarmerHouse` at `(132.5, 27.0, 239.5)` for overnight selling at live market prices (+ Bram's sell bonus).

### H. 4 Named NPCs, Dialogue, Gifting & Perks (`Assets/Scripts/NPC/`, `Assets/Data/NPCs/`, `Assets/Scripts/UI/`)
- `NpcDefinition.cs`, `NpcRelationshipManager.cs` (`Environment/NPCs/NpcRelationshipManager`, `0–500` pts / `0–5♥`, `+15` daily chat, `+35` favorite / `+20` liked / `+10` neutral gift), `NpcCharacter.cs` (stylized low-poly villager with persisted materials in `Assets/Settings/NpcMaterials/`, breathing bob, turns toward player, billboard nameplate), and `NpcDialogueUI.cs` (`GameHudCanvas/NpcDialoguePanel`).
- **4 Spawned NPCs (`Environment/NPCs/`):**
  1. **`NPC_Bram`** `(276.0, 12.0, 178.7)` — General Storekeeper | Perk: `+5%` sell price bonus per heart (Shops + Shipping Bin) + direct `[Open Shop]`.
  2. **`NPC_Flora`** `(319.1, 12.0, 169.4)` — Seed Florist | Perk: `-5%` seed discount per heart + unlocks Pumpkin/Watermelon seeds at `2♥` + direct `[Open Shop]`.
  3. **`NPC_Arthur`** `(273.5, 12.0, 160.2)` — Town Mayor (by `PlazaWell`) | Perk: `+15g/heart` daily Town Stipend on wakeup + daily Hot Demand market tip.
  4. **`NPC_Milo`** `(452.0, 20.19, 187.5)` — Outskirt Farmer (at `EastCottageB`) | Perk: At `1♥+`, daily chat grants `+15` Energy + 1 bonus seed packet.

### I. GPU Instanced Low-Poly 3D Stylized Grass (`Assets/Shaders/Grass/`, `Assets/Scripts/World/`)
- **Hierarchy:** `Environment/Foliage/StylizedGrassSystem` (`StylizedGrassRenderer.cs`, `[ExecuteAlways]`)
- **Material:** `Assets/Settings/Grass/Mat_StylizedGrass_LowPoly.mat` (mono-color green: darker stem `#143814` blending into vibrant green top `#52B838`–`#61C742`; `widthRange = (0.13, 0.16)`, `heightRange = (0.18, 1.05)`).
- **Geometry:** Procedural low-poly 3D tapered blades (`bladeSegments = 2` -> 3 tris/blade, `bladesPerClump = 3` -> 9 tris/clump), **Opaque** queue with **zero alpha-clipping**, rendered in a **single** `Graphics.DrawMeshInstancedIndirect` call.
- **Compute Shader (`StylizedGrassPlacement.compute`):** 2D Simplex noise clumping & height variance, splatmap masking (grass only on `TL_Grass`, excluded from roads/stone/rocks/water/tilled soil), 4-tap bilinear heightmap decode supporting both Linux Vulkan `R8G8_UNorm` and Windows DX11 `R16_UNorm`, GPU frustum/distance/horizon occlusion culling, and mid-to-far progressive thinning.
- **URP Shader (`StylizedGrassURP.shader`):** Vertex-shader frustum/distance cull, coherent wind driven by CPU `_GrassTime` + world XZ + deterministic cell `inst.hash` (frozen in Edit Mode unless `animateInEditMode = true`), radial player bend (`_GrassInteractorPos`), terrain root color blending (`_TerrainColorMap`), wind-wave & cloud-shadow tinting, and 2-band soft cel shading.

---

## 3. Critical Conventions & Gotchas (Do Not Regress!)
1. **Namespaces:** Always use `CozyValley.<SubSystem>` (use `CozyValley.TimeSystem`, **never** `CozyValley.Time` to avoid colliding with `UnityEngine.Time`).
2. **Unity Null Checks:** Never use C# `??` or `?.` on Unity `Object`/`Component` references where lifetime/destroyed checks matter; use explicit `!= null`.
3. **Persisted Materials:** Never leave inline `new Material(shader)` references on scene objects in Edit Mode (they vanish on reload). Save materials as `.mat` assets in `Assets/Settings/`.
4. **uGUI Font:** Never call `Text.FontTextureChanged()` manually in Edit Mode (desyncs dynamic glyph atlas UVs until reload).
5. **`.gitattributes` Binary Terrain Rule:** Unity serializes `TerrainData` `.asset` files in **binary**. Keep `*Terrain*.asset binary` and `Assets/Terrain/*.asset binary` in `.gitattributes` — otherwise Git's `*.asset unity-yaml` (`eol=lf`) corrupts `OverworldTerrain.asset` on checkout/commit (this caused the Windows missing-terrain bug, fixed in `b1cd92a`).
6. **Grass Shader Safety:**
   - **Never** use `SV_InstanceID` in wind phase (an `AppendStructuredBuffer` changes thread append order every frame, causing erratic blade flickering). Always use `inst.hash`.
   - **Never** call `pow(0.0, y)` on Vulkan SPIR-V — keep `pow(max(saturate(...), 1e-4), p)` and `Main Camera` `UniversalAdditionalCameraData.stopNaN = true` + `SampleSceneProfile` `Bloom` `clamp = 4.0`, `intensity = 0.30`, `threshold = 1.15`, `highQualityFiltering = true` (prevents full-screen NaN Bloom flashes).
7. **Git Commits:** Do not add AI attribution / `Co-Authored-By` trailers to commit messages.

---

## 4. Suggested Next Steps (Pre-Deadline Polish)
- **Save / Load System:** JSON persistence in `Application.persistentDataPath` for Day/Time, Gold/Energy, 27-slot Inventory, FarmPlot states, Market prices, and NPC Hearts.
- **Audio & Feedback:** Footsteps, forage pop, watering splash, coin jingle, dialogue blip, and cozy day/night ambient music.
- **Title / Pause Menu & Controls Guide:** Simple Start screen + Pause menu (`Resume`, `Save`, `Settings`, `Quit`) and Build Settings verification on Windows.
- **Optional Cleanup:** Unused legacy grass files (`Assets/Settings/Grass/Mat_StylizedGrass_LOD0.mat`, `Mat_StylizedGrass_LOD1.mat`, `Assets/Textures/Grass/StylizedGrassBlade.png`) from the earlier billboard pass can be deleted if not needed.
