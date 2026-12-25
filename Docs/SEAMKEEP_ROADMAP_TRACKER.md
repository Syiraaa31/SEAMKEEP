# SEAMKEEP — Multi-Phase Roadmap Tracker (Phase 4 → Phase 10)

> **Living Execution Map** — Synchronized with [SEAMKEEP_MASTER_BIBLE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_MASTER_BIBLE.md) and enforced by [AGENTS.md](file:///d:/FIRST%203D%20GAME/AGENTS.md).
> **Status Legend:** `[x]` Locked & verified checkpoint · `[~]` Actively in progress · `[ ]` Upcoming milestone
> **Governance Rule:** Every sub-phase MUST pass its required `SeamkeepMCPDiagnostics` + `read_console` (`0 errors, 0 warnings`) + visual screenshot gate, AND update this tracker before committing a checkpoint.

---

## Executive Milestone Overview

| Phase | Title | Status | Target Milestone Significance |
|---|---|---|---|
| **Phase 4** | Visual Benchmark & Core Character Feel | `[~]` `4A`, `4B-1`, `4B-1.5`, `4B-2.5a`, `4B-2.5b`, `4B-2.6` locked; `4B-3` next | Golden feel, Syira (7–10yo boy) 38×42 Bedroom Hub v4 diorama, 9-probe QA gate, Spool Thread & First Quiet Moment |
| **Phase 5** | Living World Engine & Anti-Corrupt Save System | `[ ]` Planned | `asmdef` architecture, permanent-ID Save/Load, 4-mood House Clock, Scrap & Interdependence layer |
| **Phase 6** | Toy Workshop & Living Base *(Vertical Slice!)* | `[ ]` Planned | **First Public Demo / Steam "Coming Soon" Vertical Slice** (Workshop + Under-Bed Living Base) |
| **Phase 7** | Semi-Open House Expansion (All 5 Zones) | `[ ]` Planned | Additive room streaming + Hallway/Stairs, Living Room, Balcony/Terrace, Memory Attic |
| **Phase 8** | Side-Play, Daily Help & Micro-Stories | `[ ]` Planned | Bespoke Syira puzzles, 4 cross-linked minigames, Sketchbook/Photo Mode, Partner Bond Evolutions |
| **Phase 9** | Commander's Thread View, Evolutions & Cutscenes | `[ ]` Planned | Slow-mo tactical squad diorama, swing-in combat, visual scrap evolutions, real-time Timeline cutscenes |
| **Phase 10** | Full Story Arc, Endless Toybox & 0-Bug Ship Polish | `[ ]` Planned | Acts I–V pacing, climax & credits, Endless Toybox post-game, RTX 2050 60 FPS soak & release build |

---

## Phase 4 — Visual Benchmark & Core Character Feel

- `[x]` **4A — Clean-Slate Hero Doll, Animations, Camera & `unityMCP` Bridge** *(Locked Commit: `2cb2685`)*
  - **Deliverables:** `SK_SeamDoll` (`1.40 UU`) Humanoid T-Pose rig + `CC0_SourceAvatar`, 13 CC0 Mesh2Motion clips, Foot IK, `SeamDollSoulFX` (blinks + scarf/pom-pom springs), zero-drift centered camera, `Gym_MovementTest.unity`, live `unityMCP` v10.3.0 + `unity_cmd.py` fallback.
  - **Emotional Goal:** Moving the 14 cm cloth doll in an empty test gym already feels alive, springy, and lovable.
  - **Cross-System Links:** Locomotion ↔ Procedural SoulFX ↔ Camera Framing.
  - **MCP QA Gate:** `SeamkeepAutoPlaytester` (7/7 PASS), `read_console` 0 errors/warnings.

- `[x]` **4B-1 — Autonomous MCP QA Probes & Push Hand/Foot IK Polish** *(Locked Commit: `1ea7889`)*
  - **Deliverables:** `SeamkeepMCPDiagnostics` (5 live MCP probes), permanent Auto-Bug-Hunt verification gate, Push Hand Surface IK & Foot-Plant IK eliminating push penetration and foot sliding (`0.0000 UU` slip/clipping, `215 FPS` in Gym).
  - **Emotional Goal:** Physical contact with giant props feels solid, weighty, and believable—zero rubbery sliding or clipping.
  - **Cross-System Links:** Locomotion ↔ Physics Pushable Props ↔ Automated QA Gate.
  - **MCP QA Gate:** All 5 `SeamkeepMCPDiagnostics` probes PASS, `SeamkeepSprint1QA` (18/18), `SeamkeepAutoPlaytester` (7/7), visual close-up inspection PASS.

- `[x]` **4B-1.5 — Duplicate T-Pose Doll Fix, LedgeClimb 4-Limb Contact IK & Entity Integrity Probe #6** *(Locked Commit: `f4d8c1c`)*
  - **Deliverables:**
    - Root-caused & eliminated leaked non-preview `HideAndDontSave` `SK_SeamDoll(Clone)` ghost (`scene=''`, `runtimeAnimatorController=null` frozen in T-Pose at `(0,0,0)`) and made both `SeamkeepSprint1GymBuilder` & `SeamkeepSprint2BedroomBuilder` strictly idempotent via `PurgeExistingDollsAndLeakedClones()` + serialized `SeamDollAnimatorIKRelay`.
    - Upgraded `SeamDollController` LedgeClimb to geometry-locked `up-then-over` trajectory with vertical rise headroom capsule check + upgraded `SeamDollAnimatorBridge` (`OnAnimatorIK`, 0 B/frame GC) with 4-limb Ledge Contact IK (top-edge palm lock, wall-braced foot push-up with angled bootie soles, outward knee clearance hints, clean top step-up plant, and mantle head-lift clearance).
    - Added permanent **Probe #6 `seamkeep_entity_integrity_audit`** (Edit + Play Mode) to `SeamkeepMCPDiagnostics` & `AGENTS.md`, expanded `seamkeep_contact_clipping_audit` for both `1.40 UU` & `2.00 UU` ledges (penetration + floating gap), and added multi-frame `qa_closeup_ledge_side.png` & `qa_closeup_ledge_front.png` strips.
  - **Emotional Goal:** Mantling giant bookstacks feels athletic, tactile, and grounded—every palm and bootie visibly grips wood and pages, with zero stray ghost dolls breaking immersion.
  - **Cross-System Links:** Ledge Traversal ↔ 4-Limb IK Contact ↔ Idempotent Scene Builders ↔ Permanent 6-Probe MCP QA Gate.
  - **MCP QA Gate:** All 6 `SeamkeepMCPDiagnostics` probes PASS (`L140`/`L200`: hand pen `0.0000 UU`, hand gap `0.0320 UU`, wall-foot gap `0.0550 UU`, limb/body pen `0.0000 UU`, exit pop `0.0000 UU`; Entity Integrity `1/1` in Edit & Play Mode on both `Gym_MovementTest` and `Seamkeep_Bedroom_v2`; `192.5 FPS`), `SeamkeepSprint1QA` (`18/18`), `SeamkeepAutoPlaytester` (`7/7`), `read_console` (`0 errors, 0 warnings`), visual inspection of all 5 close-ups + filmstrip PASS.

- `[x]` **4B-2 — Global Cozy Semi-Realism Style Guide, Shared PBR Palette, 4-Mood System & Base Tactile Foley *(Scene `BedroomV3` Superseded by `4B-2.5a` / `4B-2.5b`)***
  - **Retained Foundation (Kept Intact):**
    - Global art constitution **[SEAMKEEP_VISUAL_STYLE_GUIDE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md)**, Canonical Shared PBR Material Palette (`Assets/_Project/Seamkeep/Art/Materials/Shared/`), Hero-to-World Style Cohesion calibration on `SK_SeamDoll`'s 9 materials, 12 clamped `<= 1024px` CC0 texture `.meta` configs, **`SeamkeepAtmosphereController.cs`** + 4 eye-comfort `SeamkeepMoodPreset` assets (**Morning `F5`**, **Evening `F6`**, **Night `F7`**, **Rain `F8`**), **`SeamDollFoleyAudio.cs`** + **`SeamSurfaceTag.cs`** + 21 synthesized Foley `.wav` clips, Cinemachine 3 `CinemachineDeoccluder` tuning, and **`Anim_Push` cadence (`3.20×`, `pushSpeed = 0.78 UU/s`)**.
  - **Why `Seamkeep_Bedroom_v3.unity` Was Superseded:** Post-review identified four structural gaps that `4B-2.5a` & `4B-2.5b` permanently solve: (1) wrong owner persona (older student/creator studio with laptop instead of **Syira, a 7–10yo boy**), (2) crude script-blob organic props (chairs, lamps, plants, mugs, books built from basic Python primitives instead of real human-crafted CC0 3D models), (3) flat unbaked lighting without Light/Reflection Probes or a living outside-window vista, and (4) missing prop colliders / QA blind spots on non-pushable prop solidity and layout interpenetration.

- `[x]` **4B-2.5a — Canon Lock (Syira 7–10yo Boy), MCP Probes #7/#8 (Solidity & Layout Sanity), Hybrid CC0 Asset/Texture Curation & 144 Hz Frame-Rate Config** *(Locked Commit: `816b2e4`)*
  - **Deliverables:**
    - Lock Syira's boy (~7–10yo) cool-yet-cute canon, 5 design reference anchors (*Toy Story*, *Unpacking*, *It Takes Two*, *Studio Ghibli*, *Chibi-Robo!/Pikmin 4*), revised ERD data entities (`HouseZone`, `ScrapCatalogItem`, `QuietMomentPerch`, `DailyHouseEvent`, `AudioSurfaceProfile`, Persistent World Weaving, Emergent Toy Community, Workshop Cosmetics), subtle motion-blur policy, and dynamic monitor-matched frame-rate policy (60 FPS floor, up to 144 Hz+) across canonical docs.
    - Upgrade `SeamkeepMCPDiagnostics.cs` & `AGENTS.md` from 6 → **8 mandatory autonomous probes** by adding **Probe #7 (`seamkeep_prop_solidity_audit`)** (missing prop colliders + detached floating sub-parts `> 0.03 UU`) and **Probe #8 (`seamkeep_layout_sanity_audit`)** (furniture interpenetration `> 0.08 UU`, ungrounded props `> 0.01 UU`, missing UVs/placeholder meshes, door-sweep rug clearance, Under-Bed Living Base tunnel capsule clearances, and RTX 2050 budget JSON), proven live against `Seamkeep_Bedroom_v3.unity`.
    - Curate **10–18 genuine human-authored CC0 3D models** via the live Poly Haven API (`Tools/Python/fetch_bedroom_v4_cc0_models.py`, verified provenance in `Docs/SOURCES_MODELS_CC0.md`) normalized to SEAMKEEP 10× scale in Blender 5.3.1 (`Tools/Blender/Seamkeep/BedroomV4/normalize_cc0_models.py`, textures clamped `<= 1024px`).
    - Generate **13 handcrafted kid-room graphic textures** (`Tools/Python/generate_bedroom_v4_textures.py` → `Assets/_Project/Seamkeep/Art/Textures/BedroomV4/Graphics/`, `<= 1024px`, mature warm primary palette, zero AI slop): City Road-Map play rug, Rocket/Dino/Mecha posters, crayon family drawing, *"MARKAS RAHASIA"* fort sign, *"BARANG KEREN"* scrap tray sign, open doodle sketchbook, comic spread, doorframe crayon height chart, star/cloud patchwork quilt, cutting mat, and glow-in-the-dark stickers.
    - Implement zero-GC **`SeamkeepFrameRateConfig.cs`** (`MatchMonitor` VSync/Hz-sync default for 60/120/144 Hz+ panels + optional cap modes) and audit all runtime locomotion/animation/physics scripts for frame-rate independence and `RigidbodyInterpolation.Interpolate`.
    - Visually verify both contact sheets (`QA_Reports/phase4b25a_cc0_catalog.png` & `QA_Reports/phase4b25a_textures_sheet.png`) before pausing at `[STOP-GATE]`.
  - **Emotional Goal:** Lock the authentic childhood warmth of an 8-year-old boy's bedroom and assemble real, tactile building blocks so Bedroom v4 feels like an animated film diorama from frame one.
  - **Cross-System Links:** Canon & ERD Blueprint ↔ 8-Probe MCP Governance Gate ↔ Hybrid CC0 + Graphic Art Pipeline ↔ Dynamic 144 Hz Runtime Config.
  - **MCP QA Gate:** Probes #7 & #8 compile clean and catch real defects on `Seamkeep_Bedroom_v3.unity`, all `BedroomV4` textures `<= 1024px`, both visual contact sheets inspected, `read_console` = `0 errors / 0 warnings`.

- `[x]` **4B-2.5b — Kamar Syira Bedroom Hub v4 Assembly, Custom Kid-Specific Beveled Crafts, Baked Mixed GI + Probes & Full 8-Probe Gate** *(Locked — Phase 4B-2.5b Checkpoint)*
  - **Deliverables:**
    - Assembled **`Seamkeep_Bedroom_v4.unity` (`58 × 52 × 28 UU`)** via `SeamkeepBedroomV4Builder.cs`, fusing all **18 curated Poly Haven CC0 models** (with `CC0_Plant_Terracotta` cleaned of detached decimation flecks and `CC0_Desk_Stationery` repacked into its pencil cup + desk eraser), all **13 handcrafted kid-room graphic textures** (+ 3 procedural VFX textures: `tex_sunbeam_soft_v4.png`, `tex_vista_sky_v4.png`, `tex_dust_mote_v4.png`), and **38 custom Blender 5.3.1 beveled FBXs** (`Tools/Blender/Seamkeep/BedroomV4/build_bedroom_v4_assets.py`): lived-in boy's room shell with baseboards/wainscot/crown molding, ajar paneled South door (`ExitHook_SouthDoor_Hallway`) + doorframe crayon height chart, slatted high air-vent (`ExitHook_AirVent_HighRoad`), twin-bay window alcove (`QuietMoment_WindowSill` + cushion + binoculars), City Road-Map play rug with 4-sided smooth ramp lip, boy's slatted bed (`Y = 4.35`) with rumpled star-cloud quilt & bolster, open `2.05 UU`-clear Under-Bed Cardboard Fort (`LivingBase_UnderBed` + `QuietMoment_FortCorner` + `"MARKAS RAHASIA"` sign + fairy lights + `StitchPoint_FortFlap`), overhead pennant bunting, study desk (`Y = 4.65`) with power strip/cord, cutting mat, open doodle sketchbook, `"BARANG KEREN"` scrap tray, dimmed grey-blue resting tablet, smooth ceramic mug, skewed chair + slumped hoodie, crooked posters & glow-in-the-dark star/moon stickers, double-door ajar wardrobe, tall bookshelf (`CC0_Books_Encyclopedia` + rubber duck), open `SidequestPocket_BrokenToy` pocket, and *Studio Ghibli*-inspired outside-window vista (`ENV_WindowVista_v4.fbx` + swaying botanical `ENV_WindowTreeBranch_v4.fbx` casting real moving dappled leaf shadows).
    - Enabled & tuned URP **SSAO** (`PC_Renderer.asset`, `Intensity = 0.54`, DepthNormals, Downsample), baked **Mixed GI** (`2` lightmaps `<= 1024px`, `122` Light Probes across floor/bed/desk/under-bed/sill, `1` box-projected interior Reflection Probe), configured `BedroomV4_PostProcessProfile.asset` (ACES, Bloom `1.15 / 0.24`, Vignette `0.14`, optional `MotionBlur` `0.09 / Low` gated by `SeamkeepFrameRateConfig`), and added zero-GC **`SeamkeepRoomLife.cs`** (curtain/bunting/tree wind sway, feathered sunbeam shafts, outside vista sky sync, night glow stickers, and all 4 moods `F5` Morning / `F6` Evening / `F7` Night / `F8` Rain).
  - **Emotional Goal:** Stepping into Syira's bedroom v4 triggers immediate childhood wonder—lived-in, warm, tactile, solid everywhere you touch, and effortlessly readable at 144 Hz+.
  - **Cross-System Links:** Bedroom Exploration ↔ Under-Bed Living Base ↔ City Road-Map Rug (Phase 8 Race Track & Phase 9 Tactical Map) ↔ 4-Mood Ecology ↔ Phase 4B-3/7 Anchors (`ThreadAnchor_*`, `StitchPoint_*`, `QuietMoment_*`, `SidequestPocket_BrokenToy`, `ExitHook_*`).
  - **MCP QA Gate:** ALL **8/8** `SeamkeepMCPDiagnostics` probes PASS live in `Seamkeep_Bedroom_v4.unity` (`247,179` tris within `150k–350k`, `maxTex = 1024px`, `1` directional + `2` local shadow lights, `86.6–186.7 FPS` live PlayMode with `MatchMonitor` Hz-sync & `RigidbodyInterpolation.Interpolate`, `1/1` doll Edit & Play, `0` leaked clones, `0` T-Pose, `0` missing prop colliders across 47 solid renderers, `0` detached sub-parts, `0` furniture overlaps, `0` floating props, `0` under-bed blockers, `0/12` camera occlusions, `0.0000 UU` push/crouch/ledge clipping, `0` Console errors/warnings) + all **9** live PlayMode renders (`QA_Reports/phase4b25b_v4_*.png`) visually verified across 3 autonomous polish rounds.

- `[x]` **4B-2.6 — Root-Cause Architectural Overhaul (True 38×42 Kid Room, Ergonomic Coordinates, Bright GI Lighting, Zero Fake Ramps, Probe #9 & Legacy V2/V3 Cleanup)** *(Locked — Phase 4B-2.6 Checkpoint)*
  - **Deliverables:**
    - Upgraded `SeamkeepMCPDiagnostics.cs` & `AGENTS.md` to **9 mandatory probes** by adding **Probe #9 (`seamkeep_collider_fidelity_and_luminance_audit`)** enforcing collider-to-mesh fidelity (`<= 0.15 UU` overhang), floor-walkable prop height (`Rug`/`Gamepad`/`Comic <= 0.25 UU` collider & downward raycast), and live PlayMode default-mood luminance (`Room >= 0.28 sRGB`, `Player_SeamDoll >= 0.20 sRGB`), writing `QA_Reports/diag_collider_luminance.json`.
    - Shrunk oversized `58 × 52` shell to authentic cozy boy's bedroom **`38 × 42 × 26 UU`** (`X: -19..+19, Z: -21..+21, Y: 0..26`) in `Tools/Blender/Seamkeep/BedroomV4/build_bedroom_v4_assets.py` & `SeamkeepBedroomV4Builder.cs` with crisp `8 × 9` light honey-oak floor planks (`#CCA87E`) and warm cream plaster walls (`#F0E8DA`) + off-white ceiling (`#F6F2EA`).
    - Permanently deleted all artificial platformer clutter (`PROP_WoodenRulerRamp_v4`, `ENV_BookStack_Steps_v4`, `ENV_WindowBench_v4`, walkway filler) — all vertical climbs emerge organically from real furniture (`Floor → Stool 1.90 → Nightstand 2.85 → Bed 4.30` and `Floor → Storage Box 1.85 → Chair 3.15 → Desk 4.65 → Window Sill 5.80`) with wide unobstructed walkways around the `15 × 13 × 0.025 UU` City Road-Map Rug.
    - Eliminated "dark brown soup" & black-silhouette doll via **Default Bright Sunny Morning (`F5`)** spawn, crisp directional sunlight (`#FFF2DC`, `2.20`, `shadowStrength 0.45`), **1 Baked Window Portal Area Light** (`#EBF4FF`), lifted Trilight Gradient Ambient (`#D6E4F0 / #EFE3D2 / #BFA992`), soft SSAO (`0.42`), dense 153-probe 3D Light Probe Group (`Y = 0.7 / 2.2 / 4.8 / 8.0`), box-projected Reflection Probe, and balanced `F6` Evening / `F7` Night / `F8` Rain moods.
    - Verified 0 active GUID/symbol references and cleanly removed all superseded legacy `BedroomV2` and `BedroomV3` scenes, models, textures, materials, scripts, and Blender generators.
  - **Emotional Goal:** Stepping into Syira's `38 × 42` bedroom immediately radiates bright, crisp *Toy Story* / *Pikmin 4* warmth—believable human architecture, natural furniture parkour, readable cloth doll, and zero invisible collision snags.
  - **Cross-System Links:** Ergonomic Bedroom Architecture ↔ 9-Probe Autonomous Governance Gate ↔ Under-Bed `LivingBase_UnderBed` ↔ Desk Workshop ↔ East `SidequestPocket_BrokenToy` ↔ Phase 4B-3/7 Anchors.
  - **MCP QA Gate:** ALL **9/9** `SeamkeepMCPDiagnostics` probes PASS live in `Seamkeep_Bedroom_v4.unity` (`217,280` tris within `150k–350k`, `maxTex = 1024px`, `1` dir + `2` local shadow lights, **`185.1 FPS`** live PlayMode, `1/1` doll Edit & Play, `0` missing colliders, `0` detached parts, `0` furniture overlaps, `0` floating props, `0` under-bed blockers, `0/12` camera occlusions, `0.0000 UU` push/crouch/ledge clipping, `L140`/`L200` organic climbs PASS, **Probe #9: `0.000 UU` max overhang across 59 colliders, `0.173 UU` max floor-prop top/raycast, `0.449 sRGB` room luminance, `0.372 sRGB` doll luminance**, `0` Console errors/warnings) + all **6** live PlayMode renders (`QA_Reports/phase4b26_*.png`) visually verified.

- `[ ]` **4B-3 — Clean-Slate Spool Thread System & First Quiet Moment Perch** *(Phase 4 Lock Checkpoint!)*
  - **Deliverables:**
    - Unified **Spool Thread System** anchored to `SK_SeamDoll`'s `SpoolSocket` bone:
      - *Thread Swing & Line-Glide* (free pendulum swinging from curtain rods, lamp arms, corkboard pins, and taut line zipping).
      - *Seam-Stitching & Tether Prototype* (stitching a torn fabric bridge + tethering lightweight props with sewing-thread visual/audio feedback).
    - **First Quiet Moment Perch (*Duduk & Menikmati Suasana*):** Sit interactable on the Bedroom window sill & bookstack overlook with gentle camera pullback, soft acoustic/music-box cue, and relaxed doll sit animation.
    - Lock Phase 4 Golden Vertical Benchmark checkpoint on `main`.
  - **Emotional Goal:** Both soaring freedom (swinging across giant sunbeams by thread) and breathless stillness (sitting on the rainy sill watching dust motes) live side by side.
  - **Cross-System Links:** Spool Thread Traversal ↔ Persistent World Weaving (stitched bridge stays) ↔ Quiet Moment Audio/Mood Ecology.
  - **MCP QA Gate:** All 8 `SeamkeepMCPDiagnostics` probes + Spool Swing/Line-Glide/Sit camera & clipping audit + `read_console` 0 errors/warnings + visual inspection of swing arc, stitched bridge, and Quiet Moment frame.

---

## Phase 5 — Living World Engine & Anti-Corrupt Save System

- `[ ]` **5A — Modular Assembly Definitions (`asmdef`) & Decoupled Event Bus**
  - **Deliverables:** Split `Assets/_Project/Seamkeep/Scripts/` into clean domain assemblies (`Seamkeep.Core`, `Seamkeep.Player`, `Seamkeep.World`, `Seamkeep.Workshop`, `Seamkeep.Base`, `Seamkeep.AI`, `Seamkeep.UI`, `Seamkeep.Editor`) plus a zero-GC ScriptableObject/C# Event Bus.
  - **Emotional Goal:** Fast compiles and rock-solid architecture so ambitious systems never break earlier joy.
  - **Cross-System Links:** Core Infrastructure ↔ All Gameplay Domains.
  - **MCP QA Gate:** Clean recompile (0 errors/warnings), `SeamkeepSprint1QA` + `SeamkeepAutoPlaytester` + `seamkeep_scene_readiness_audit` PASS.

- `[ ]` **5B — Versioned Permanent-ID Save/Load System & Auto-Backup**
  - **Deliverables:** Schema-versioned JSON SaveManager using **permanent string IDs** (`room.bedroom`, `bridge.desk_shelf`, `toy.custom.001`), atomic `.tmp` → `.bak` write rotation, automatic corruption fallback, and `ISaveMigrator` pipeline. Saves player state, mood/time, woven world threads, unlocked parts, and world flags.
  - **Emotional Goal:** Players can invest 100 hours crafting and decorating with total confidence their stitched kingdom is safe forever.
  - **Cross-System Links:** Save System ↔ Persistent World Weaving ↔ Workshop & Base State.
  - **MCP QA Gate:** Automated Save/Reload round-trip EditMode/PlayMode test (including simulated primary-file corruption recovery to `.bak`), `read_console` 0 errors/warnings.

- `[ ]` **5C — Dynamic House Clock & Weather Controller**
  - **Deliverables:** Living `HouseEcologyController` smoothly transitioning **Morning / Evening / Night / Rain** lighting profiles, skyboxes, dust motes, window rain streaks, practical lamp auto-beacons, and ambient soundscapes (plus gentle player-controlled mood rest at Base beds/perches).
  - **Emotional Goal:** Syira's house breathes with quiet passage of time rather than feeling frozen like a static level.
  - **Cross-System Links:** Living Ecology ↔ Quiet Moments ↔ Rain/Weather Exploration Secrets ↔ Toy Community Schedules.
  - **MCP QA Gate:** `seamkeep_scene_readiness_audit` across all 4 moods (`<= 1` dir + `2–3` local shadow lights, `>= 60 FPS`, `0 B/frame` GC), visual screenshot pass of all 4 moods.

- `[ ]` **5D — Household Scrap Catalog, Backpack Capacity & True Interdependence Data Layer**
  - **Deliverables:** Collectible household scrap catalog (`ScrapItemSO` with permanent IDs: buttons, paperclips, pen springs, magnets, bottle caps, cardboard, batteries, thread, patches), tactile pickup physics, modest cloth-doll backpack capacity (reinforcing *Hukum Saling Bergantung*), and `ICapabilityTarget` world-obstacle contracts (HeavyLift, MagnetPull, LightReveal, BulkHaul).
  - **Emotional Goal:** Every stray button or paperclip on the floor sparks creative "ooh, what can I build with this?" excitement while making future companions feel truly indispensable.
  - **Cross-System Links:** Scrap Exploration ↔ Modular Toy Workshop ↔ Living Base Storage Bins.
  - **MCP QA Gate:** `seamkeep_scene_readiness_audit`, Save/Load scrap persistence test, `read_console` 0 errors/warnings.

---

## Phase 6 — Toy Workshop & Living Base *(First Public Demo / Steam Coming Soon Vertical Slice!)*

- `[ ]` **6A — First Awakened Toy Partner & Emotional Mend Puzzle**
  - **Deliverables:** First dormant/frayed companion found in Syira's Bedroom, multi-step tactile Seam-Stitching & part-retrieval rescue, heartfelt awakening moment, follower AI (`NavMeshAgent` + pooled paths), and cooperative obstacle clearance (first True Interdependence showcase).
  - **Emotional Goal:** The first time a mended toy blinks awake, chirps softly, and reaches out a paw/wheel to help you lift a fallen book defines SEAMKEEP's soul.
  - **Cross-System Links:** Spool Seam-Stitching ↔ Companion AI ↔ Quiet Moments (partner sits beside you!).
  - **MCP QA Gate:** `seamkeep_contact_clipping_audit`, `seamkeep_camera_occlusion_audit`, `seamkeep_scene_readiness_audit`, PlayMode rescue-to-follow soak test, `read_console` 0 errors/warnings.

- `[ ]` **6B — Modular 4-Slot Toy Workshop UI & `Single Root Controller + Socketed Modules`**
  - **Deliverables:** Cozy workbench camera & tactile UI for assembling `Core + Chassis + Locomotion + Utility` toys from collected household scraps, deterministic stat/capability computation, personalization layer (thread wraps, fabric patches, stickers, marker doodles, custom toy naming), and rock-solid Single-Root spawning (zero multi-Rigidbody joints).
  - **Emotional Goal:** Endless tinkering joy—building a teacup-bodied spider-legged magnet-carrying companion named "Pip" feels whimsical, intuitive, and personally yours.
  - **Cross-System Links:** Scrap Catalog ↔ Modular Toy Workshop ↔ Persistent Save System.
  - **MCP QA Gate:** Stress-test spawning 20+ randomized 4-slot combinations (0 physics explosions, 0 NaNs, `0 B/frame` GC), `read_console` 0 errors/warnings, close-up visual inspection of assembled toys.

- `[ ]` **6C — Procedural Layer-2 Locomotion & Material Micro-Physics**
  - **Deliverables:** Full procedural C# rigs for all 3 Locomotion families (`Wheels` + spring suspension, `Mechanical Legs / Spider-IK`, `Wings / Gliders`) plus live Material Micro-Physics for all 5 Utilities (`Cargo Carrier` hauling scrap home, `Magnet` attracting metal props/latches, `Lamp/Light` illuminating dark crevices, `Launcher` pen-spring triggers, `Shield` barrier).
  - **Emotional Goal:** Every crafted part visibly *works* the way your childhood imagination expects a real spring, magnet, or paper wing to work.
  - **Cross-System Links:** Modular Toy Workshop ↔ World Exploration Obstacles ↔ Tactical Squad Roles.
  - **MCP QA Gate:** `seamkeep_foot_slide_audit` / locomotion stability audit across ramps & rugs, `seamkeep_contact_clipping_audit`, `>= 60 FPS` with 4 active custom toys, visual close-ups verified.

- `[ ]` **6D — Under-Bed Living Base Builder, Decor & Comfort Tier Unlocks**
  - **Deliverables:** Non-alloc footprint grid placement beneath Syira's bed for cardboard flooring, crafting benches, sorted scrap bins, sponge beds, button/string lamps, patchwork curtains, and play corners; dynamic Base Warmth/Comfort score organically unlocking higher Workshop tiers and squad capacity.
  - **Emotional Goal:** Turning a shadowy under-bed crawlspace into a warm, fairy-lit sanctuary feels deeply rewarding and soothing.
  - **Cross-System Links:** Scrap Gathering ↔ Living Base Comfort ↔ Workshop Crafting Tiers ↔ Save System.
  - **MCP QA Gate:** `seamkeep_camera_occlusion_audit` (under-bed placement & walking), `seamkeep_scene_readiness_audit` (`<= 4` shadow lights total even with many lamps), `read_console` 0 errors/warnings.

- `[ ]` **6E — Emergent Toy Community AI & Vertical Slice Demo Lock**
  - **Deliverables:** Time-sliced (`0.5s`, 0 GC) `ToyResidentDirector` scheduling Base life: sleeping during rain/night, chatting via gesture blips, playing in play corners, sorting hauled scrap, and reacting with curiosity/awe when you introduce a newly built Workshop toy. **Milestone Lock: First Playable Public Demo / Steam Coming Soon Vertical Slice!**
  - **Emotional Goal:** Returning under the bed after an adventure feels like coming home to a warm, bustling family who missed you.
  - **Cross-System Links:** Living Base Decor ↔ Living House Weather/Clock ↔ Modular Workshop Toys.
  - **MCP QA Gate:** 10-minute PlayMode soak with 8 resident toys (`< 0.8 ms` AI CPU, `>= 60 FPS`, `0 B/frame` GC), all 5 `SeamkeepMCPDiagnostics` probes PASS, `read_console` 0 errors/warnings.

---

## Phase 7 — Semi-Open House Expansion (All 5 Zones)

- `[ ]` **7A — Additive Room Streaming & Seamless Passage Portals**
  - **Deliverables:** `Persistent_Core.unity` + `Addressables` async room streaming (`CurrentRoom + AdjacentPreloadRoom`, max 2 rooms resident, VRAM `<= 2.2 GB`), seamless under-door/vent/curtain-rail transition portals with per-room pre-baked `NavMeshData` and mood overrides.
  - **Emotional Goal:** Crossing from bedroom into the hallway feels like stepping through a secret doorway in one continuous real house—zero loading screens breaking the spell.
  - **Cross-System Links:** All 5 Zones ↔ Save System (`activeRoomId`) ↔ Performance/VRAM Budget.
  - **MCP QA Gate:** Automated multi-portal ping-pong streaming soak test (0 leaked textures/scenes, VRAM `<= 2.2 GB`, `>= 60 FPS`), `read_console` 0 errors/warnings.

- `[ ]` **7B — Zone 2: Lorong & Tangga (Hallway & Stairs) + Supply Outpost**
  - **Deliverables:** Towering wooden stairs, sweeping banister thread-glide highway, storage cabinets, subtle early signs of the *Grey Screen / Static* chill, first secondary Room Outpost, and outpost-to-outpost thread zipline shortcut.
  - **Emotional Goal:** The first breath of grand vertical scale outside the safety of Syira's bedroom—exhilarating yet grounded by your new supply outpost.
  - **Cross-System Links:** Spool Line-Glide ↔ Living Base Outpost ↔ Act II Narrative Beats.
  - **MCP QA Gate:** All 5 `SeamkeepMCPDiagnostics` probes in Zone 2 (`150k–350k` tris, `>= 60 FPS`), visual overview & close-up verification.

- `[ ]` **7C — Zone 3: Ruang Keluarga (Living Room & Sofa Canyons)**
  - **Deliverables:** Broad open living room diorama: deep dark sofa-cushion canyons (demanding Lamp/Light & Magnet toys), coffee-table central plaza, bookcase cliffs, giant woven rug valleys, forgotten photos/tickets environmental clues, and Living Room Outpost.
  - **Emotional Goal:** A breathtaking toy-scale wilderness where every companion capability shines together.
  - **Cross-System Links:** True Interdependence Utilities ↔ Environmental Storytelling ↔ Outpost Network.
  - **MCP QA Gate:** All 5 `SeamkeepMCPDiagnostics` probes including sofa-canyon tunnel camera audit, `>= 60 FPS`, visual inspection PASS.

- `[ ]` **7D — Zone 4: Balkon / Teras Semi-Outdoor (Balcony & Terrace)**
  - **Deliverables:** Open-air terrace with real wind sway, dramatic golden hour & rainstorms, giant potted-plant mini-forest, high clothesline thread-swing routes, weather-driven puzzle secrets, and Balcony Quiet Moment perch.
  - **Emotional Goal:** Fresh air, warm sunset wind, and rain drumming on giant terracotta pots create a stark, unforgettable sensory contrast with indoor wood and fabric.
  - **Cross-System Links:** Dynamic Weather Ecology ↔ Spool Thread Swing ↔ Quiet Moments ↔ Rare Outdoor Scraps.
  - **MCP QA Gate:** All 5 `SeamkeepMCPDiagnostics` probes across Sunny & Rain moods, `>= 60 FPS`, visual inspection PASS.

- `[ ]` **7E — Zone 5: Loteng Kenangan (Memory Attic) & Cross-House Shortcuts**
  - **Deliverables:** Volumetric skylight beams, stacked childhood cardboard vaults, halted heirloom toys, emotional environmental artifacts, Attic Sanctuary Outpost, and master house-wide stitched shortcut loop linking all 5 zones.
  - **Emotional Goal:** Hushed, golden, nostalgic awe—climbing into the heart of Syira's childhood memories.
  - **Cross-System Links:** Persistent World Weaving ↔ Act IV Narrative Climax Setup ↔ All 5 Zones Streaming.
  - **MCP QA Gate:** All 5 `SeamkeepMCPDiagnostics` probes in Attic + full 5-zone traversal sanity run (`>= 60 FPS`, VRAM `<= 2.2 GB`), `read_console` 0 errors/warnings.

---

## Phase 8 — Side-Play, Daily Help & Micro-Stories

- `[ ]` **8A — Non-Repetitive Daily Help for Syira (Bespoke Physics Puzzles)**
  - **Deliverables:** Handcrafted multi-zone physics & chain-reaction helper tasks (pulley + hauler keepsake retrieval, Rube-Goldberg desk tidy, peaceful night-lamp rigging) that leave lasting visible proof in Syira's rooms and reward Base comfort + rare scraps.
  - **Emotional Goal:** Secretly making Syira's day a little brighter without him ever knowing who left the neat ribbon on his desk.
  - **Cross-System Links:** Spool Tether/Pulley ↔ Workshop Haulers ↔ Persistent World State ↔ Base Comfort.
  - **MCP QA Gate:** PlayMode puzzle completion + save persistence verification, `read_console` 0 errors/warnings.

- `[ ]` **8B — Cross-Linked Minigames & Free-Play Activities**
  - **Deliverables:** Four joyful, replayable activities strictly obeying the **Anti-Filler Law (`>= 2` linked systems each)**:
    1. *Wheeled-Toy Race Tracks* across rooms (rewards rare Locomotion parts + Base trophies).
    2. *Aerial Thread-Swing Time Trials* (rewards Spool upgrades + Sketchbook badges).
    3. *Full-House Hide-and-Seek* (unlocks playful toy residents + hidden scrap caches).
    4. *Cozy Music Sessions* with household instruments (deepens partner bonds + unlocks acoustic Base themes).
  - **Emotional Goal:** Pure playful delight that makes the house feel like an active toybox you want to linger in for dozens of hours.
  - **Cross-System Links:** Minigames ↔ Workshop Blueprints ↔ Living Base Decor ↔ Partner Bonds.
  - **MCP QA Gate:** `seamkeep_camera_occlusion_audit` during high-speed races/swings, `>= 60 FPS`, `read_console` 0 errors/warnings.

- `[ ]` **8C — Memory Sketchbook & Photo Diorama Mode**
  - **Deliverables:** Diegetic hand-drawn **Memory Sketchbook** recording scenic viewpoints, mended toys, Syira's environmental clues, and crafted blueprints; free-camera **Photo Diorama Mode** with tilt-shift depth, mood preview, and doll/squad emotes.
  - **Emotional Goal:** Encourages slowing down, noticing miniature craftsmanship, and treasuring your custom toys and decorated Base.
  - **Cross-System Links:** Environmental Storytelling ↔ Quiet Moments ↔ Workshop Personalization.
  - **MCP QA Gate:** UI/camera handoff & input-lock test (0 stuck cameras), `read_console` 0 errors/warnings.

- `[ ]` **8D — Damaged-Toy Micro-Stories & Partner Bond Evolution Quests**
  - **Deliverables:** Intimate side stories for forgotten/damaged toys across all 5 zones plus multi-step Bond Quests for core partners that unlock their Phase 9 household-scrap evolutions and enrich Base resident chatter.
  - **Emotional Goal:** Every companion has a quiet heartache and a joyful recovery—making chosen family feel earned and unforgettable.
  - **Cross-System Links:** Companion AI ↔ Living Base Community ↔ Partner Evolution Prerequisites.
  - **MCP QA Gate:** Quest state-machine + Save/Reload verification across all micro-story stages, `read_console` 0 errors/warnings.

---

## Phase 9 — Commander's Thread View, Visual Evolutions & Cutscenes

- `[ ]` **9A — Slow-Mo Diorama Commander Camera & Squad Formation Orders**
  - **Deliverables:** Smooth transition (`0.20×` tactical slow-mo, unscaled camera damping) into elevated **Commander's Thread View** with pooled glowing golden thread arcs connecting `SpoolSocket` to squad toys, issuing `Attack / Hold / Flank / Guard / Use Utility` orders cleanly.
  - **Emotional Goal:** Feeling like a tiny master weaver orchestrating your handcrafted toy family across a sunlit battlefield diorama.
  - **Cross-System Links:** Spool Thread Identity ↔ Workshop Squad Roles ↔ Interdependence Puzzles.
  - **MCP QA Gate:** `seamkeep_camera_occlusion_audit` (overhead transitions), `0 B/frame` GC verification on thread arcs, `read_console` 0 errors/warnings.

- `[ ]` **9B — Direct Swing-In Combat, Mid-Fight Stitching & Squad Synergy**
  - **Deliverables:** Seamless drop from Commander View straight into 14 cm doll POV via Thread Swing; cooperative encounters against the cold *Grey Screen / Static* manifestations (never horror—stylized frost/static constructs threatening warmth), mid-battle Seam-Stitching to revive knocked-down companions, and environmental trap triggers.
  - **Emotional Goal:** Exhilarating, readable, heartfelt teamwork where you protect your toys and they protect you.
  - **Cross-System Links:** Commander View ↔ Spool Swing/Stitch ↔ Workshop Utility Parts (Shield/Launcher/Lamp).
  - **MCP QA Gate:** Multi-squad battle soak (`>= 60 FPS`, pooled VFX/projectiles, `0 B/frame` GC), `seamkeep_contact_clipping_audit`, `read_console` 0 errors/warnings.

- `[ ]` **9C — Household-Scrap Visual Evolution System**
  - **Deliverables:** Bond-earned partner evolutions visibly attaching iconic household upgrades (bottle-cap shields, pen-spring launchers, brass button lanterns, stitched capelets) onto partner rigs with new traversal & tactical abilities—persisted in Save data and visible in Base & cutscenes.
  - **Emotional Goal:** Visible, tactile pride seeing your oldest toy friends grow stronger wearing everyday treasures you helped stitch onto them.
  - **Cross-System Links:** Bond Quests (8D) ↔ Tactical Squad Combat (9B) ↔ In-Engine Cutscenes (9D).
  - **MCP QA Gate:** `seamkeep_contact_clipping_audit` on evolved rigs, Save/Reload visual persistence check, close-up screenshot review.

- `[ ]` **9D — Real-Time In-Engine Cutscene Sequencer (`Timeline` + `Cinemachine 3`)**
  - **Deliverables:** Reusable `CutsceneDirector` with clean `InputLockStack` handoff, `DialogueSequenceSO` data tables (stable string IDs), and authored real-time cutscenes for toy awakenings, partner evolutions, Attic heirloom reinforcements, and key Act beats.
  - **Emotional Goal:** Genuine cinema that reflects *your* live lighting mood, *your* woven room threads, and *your* customized toys—with zero bloated video files.
  - **Cross-System Links:** Narrative Acts I–V ↔ Workshop Custom Toys ↔ Living House Lighting.
  - **MCP QA Gate:** Cutscene start/skip/end control-handoff test (0 frozen input, 0 camera snap bugs), `read_console` 0 errors/warnings.

---

## Phase 10 — Full Story Arc, Endless Toybox & 0-Bug 60 FPS Ship Polish

- `[ ]` **10A — Complete Act I–V Story Integration & Pacing Pass**
  - **Deliverables:** End-to-end story director connecting Acts I–V across all 5 zones, balancing cozy exploration breathers against rising emotional stakes, verifying zero deadlocks or missable dependencies.
  - **Emotional Goal:** A deeply moving, unhurried 50–100+ hour arc that breathes like a classic animated film you live inside.
  - **Cross-System Links:** All 8 Pillars unified across Acts I–V.
  - **MCP QA Gate:** Automated story-flag progression test across all 5 Acts + Save migration check, `read_console` 0 errors/warnings.

- `[ ]` **10B — Act V "The Final Stitch" Climax & Interactive Credits**
  - **Deliverables:** Multi-stage tactical + Thread-Swing + real-time in-engine cinematic finale uniting every mended toy, evolved partner, Workshop creation, and Attic heirloom to restore warmth and full color across Syira's entire home, followed by heartfelt credits.
  - **Emotional Goal:** Cathartic tears of warmth—every hour spent crafting, decorating, and mending toys pays off on screen together.
  - **Cross-System Links:** Squad Combat ↔ Workshop Creations ↔ Attic Reinforcements ↔ Cutscene Director.
  - **MCP QA Gate:** Full climax playthrough profiling (`>= 60 FPS` even at peak squad count), `read_console` 0 errors/warnings, visual frame audit.

- `[ ]` **10C — Endless Toybox Post-Game Mode**
  - **Deliverables:** Seamless post-credits return to the restored, sunlit house with all 5 zones permanently open, unlimited Workshop blueprint slots, optional high-tier tactical rematches, Base perfection unlocks, and full Sketchbook completion.
  - **Emotional Goal:** The world never slams shut after the ending; Syira's home stays yours to visit, tinker, and rest in forever.
  - **Cross-System Links:** Save System (post-game flag) ↔ Workshop ↔ Living Base ↔ Minigames.
  - **MCP QA Gate:** Post-credits save/reload transition test, all 5 zones accessible, `read_console` 0 errors/warnings.

- `[ ]` **10D — Long-Session Stability, Object Pooling, RTX 2050 60 FPS Audit & Release Build**
  - **Deliverables:** Full Unity Profiler memory/GC soak (multi-hour session simulation, 0 memory leaks), shader variant warm-up (zero stutter), VRAM `<= 2.2 GB` audit, accessibility & control remapping polish, clean Windows standalone Release Build validation.
  - **Emotional Goal:** Silky-smooth, bug-free launch quality worthy of a beloved indie classic.
  - **Cross-System Links:** Final Verification across entire repo.
  - **MCP QA Gate:** All 5 `SeamkeepMCPDiagnostics` probes across all 5 zones, `com.unity.test-framework` full green suite, `read_console` 0 errors/warnings, Release Build boot & smoke test PASS.

---

## Visual Feel & Manual Review Notes (Live Walkthrough Backlog)

Items flagged for human-eye feel inspection during upcoming PlayMode walkthroughs (never silently forgotten between sessions):

1. **`Anim_Push` Leg Cadence Review *(Reviewed & Tuned in Phase 4B-2 — Ready for Human PlayMode Feel Check)*:**
   - Inspected `Anim_Push` (`duration 3.29s`) in live PlayMode during Bedroom Hub v3 walkthrough (`phase4b2_push_cadence_strip.png`); tuned playback speed from `4.60× → 3.20×` (`~1.03s` full 2-step heave cycle) and `pushSpeed` from `0.65 → 0.78 UU/s` so leg stride feels deliberately weighty and grounded while maintaining `0.0000 UU` planted-foot slip and `0.0000 UU` hand penetration across oak planks and the beveled rug lip.
2. **Phase 4B-2.5a / 4B-2.5b Human Review Backlog:**
   - **4B-2.5a `[STOP-GATE]` *(Completed — Commit `816b2e4`)*:** Reviewed Poly Haven CC0 catalog (`QA_Reports/phase4b25a_cc0_catalog.png`), 13 kid graphic textures (`QA_Reports/phase4b25a_textures_sheet.png`), Probe #7/#8 proof, and `SeamkeepFrameRateConfig`.
   - **4B-2.6 PlayMode Walkthrough *(Ready at `[STOP-GATE]`)*:** Walk the newly overhauled `38 × 42 × 26 UU` Syira's Bedroom Hub v4 (Default Bright Sunny Morning `F5`, cycle `F5`–`F8`), verify bright readable walls/floor & doll silhouette, zero `Y = 1.53` floor float on City Rug / Gamepad / Comic, natural climbs (`Stool 1.90 → Nightstand 2.85 → Bed 4.30` and `Storage Box 1.85 → Chair 3.15 → Desk 4.65 → Window Sill 5.80`), open `"MARKAS RAHASIA"` Under-Bed Base, and clean `SidequestPocket_BrokenToy` before starting **Phase 4B-3 (Spool Thread System & First Quiet Moment Perch)**.
