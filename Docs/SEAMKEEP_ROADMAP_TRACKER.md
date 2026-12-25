# SEAMKEEP — Multi-Phase Roadmap Tracker (Phase 4 → Phase 10)

> **Living Execution Map** — Synchronized with [SEAMKEEP_MASTER_BIBLE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_MASTER_BIBLE.md), [SEAMKEEP_VISUAL_STYLE_GUIDE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md), and enforced by [AGENTS.md](file:///d:/FIRST%203D%20GAME/AGENTS.md).
> **Status Legend:** `[x]` Locked & verified checkpoint · `[~]` Actively in progress · `[ ]` Upcoming milestone
> **Governance Rule:** Every sub-phase MUST pass all **3 Lean `SeamkeepMCPDiagnostics` Probes** (`seamkeep_core_integrity_audit`, `seamkeep_locomotion_ik_audit`, `seamkeep_perf_budget_audit`) on both `Seamkeep_Bedroom.unity` & `Gym_MovementTest.unity` + `read_console` (`0 errors, 0 warnings`) + critical PlayMode render inspection before committing.

---

## Executive Milestone Overview

| Phase | Title | Status | Target Milestone Significance |
|---|---|---|---|
| **Phase 4** | Visual Benchmark, Unified Bedroom, Canon Overhaul & Spool Stitching | `[~]` `4A`–`4R-2.5` locked; **`4B-3` next** | Golden 14 cm locomotion & smooth-knee IK, camera Head Look-At & scarf/curtain motion, Warm Honey-Gold LookDev, *Cosmic Kids Bedroom* `10×` with Ajar-Drawer `"MARKAS RAHASIA"` hideout & living **Bulu**, Hand-Stitching & Quiet Moments |
| **Phase 5** | Core Architecture, `SaveData v2`, Scrap Catalog & First Broken Toy | `[~]` `5A` & `5B` `[x]` complete; `5C`–`5D` next | 5-`asmdef` architecture, permanent-ID `SaveData v2` (`v1 -> v2` migration), Story-Chapter Atmosphere Director, Scrap Catalog & First Broken Toy rescue |
| **Phase 6** | 4-Slot Toy Workshop, Freeform Base & Autonomous Toy AI *(Vertical Slice!)* | `[ ]` Foundations wired in `4R-2.5`; UI/gameplay next | **Chapter 1 Bedroom Vertical Slice Demo**: 4-Slot Workshop (`Core/Chassis/Locomotion/Utility`), Freeform Base Building (`"MARKAS RAHASIA"` + Rug), Autonomous Living Toy AI |
| **Phase 7** | Field Squad Rally vs *Grey Screen / Static* & Multi-Room Streaming | `[ ]` Planned | 14 cm POV Field Squad Rally (`Follow/Charge/Defend/Repair`) + seamless additive streaming into Zones 2–5 (*Lorong/Tangga, Ruang Keluarga, Balkon, Loteng*) |
| **Phase 8** | Unique Broken-Toy Side Stories, Memory Sketchbook & Partner Bonds | `[ ]` Planned | Strict `1 broken toy = 1 unique story = 1 roster recruitment` across all 5 zones, Memory Sketchbook, Photo Diorama Mode, household-scrap partner evolutions |
| **Phase 9** | Real-Time In-Engine Cutscenes & Multi-Zone Static Incursions | `[ ]` Planned | `Timeline 1.8.13` + `Cinemachine 3.1.8` live cutscenes showing custom 4-slot toys & freeform base builds, deep house Static defense encounters |
| **Phase 10** | Act V *"The Final Stitch"*, Endless Toybox & 0-Bug Ship Polish | `[ ]` Planned | House-wide Field Squad Rally climax against *Grey Screen / Static*, interactive credits, Endless Toybox post-game, RTX 2050 60 FPS soak & release build |

---

## Phase 4 — Visual Benchmark, Unified Bedroom & Core Character Feel

- `[x]` **4A — Clean-Slate Hero Doll, Animations, Camera & `unityMCP` Bridge** *(Locked Commit: `2cb2685`)*
  - **Deliverables:** `SK_SeamDoll` (`1.40 UU`) Humanoid T-Pose rig + `CC0_SourceAvatar`, 13 CC0 Mesh2Motion clips, Foot IK, `SeamDollSoulFX`, zero-drift centered camera, `Gym_MovementTest.unity`, live `unityMCP` v10.3.0.

- `[x]` **4B-1 — Autonomous MCP QA Probes & Push Hand/Foot IK Polish** *(Locked Commit: `1ea7889`)*
  - **Deliverables:** Automated QA probes, Push Hand Surface IK & Foot-Plant IK (`0.0000 UU` slip/clipping).

- `[x]` **4B-1.5 — Duplicate T-Pose Doll Fix & LedgeClimb 4-Limb Contact IK** *(Locked Commit: `f4d8c1c`)*
  - **Deliverables:** Idempotent doll spawner (`PurgeExistingDollsAndLeakedClones()`), geometry-locked `up-then-over` `LedgeClimb` trajectory (`L140` & `L200`) with 4-limb Contact IK.

- `[x]` **4R-1 / 4R-1.5A / 4R-1.5B — Pipeline Overhaul, Lean 3-Probe Gate, Custom URP 17 Shaders, HDRI IBL & 5-Asmdef Core** *(Locked Commits: `98b3f3b` series)*
  - **Deliverables:** Retired procedural room builders; refactored `SeamkeepMCPDiagnostics.cs` into **3 lean technical probes**; built ERD Semantic Socket prefabs; authored `Seamkeep/PlushCloth` & `Seamkeep/TactileEnvironment` URP 17.0.4 HLSL shaders + Poly Haven CC0 HDRI IBL (`LookDev_SoftSemiRealism.unity`, `205+ FPS`); established 5-`asmdef` architecture, `SeamGameBootstrap`, zero-GC `SeamEventBus`, `SeamSaveService`, `SeamInteractionSensor`, cream-paper `SeamHudController`, and `SeamEnvironmentPackAdapter`.

- `[x]` **4R-2 — Unified Artist Bedroom Pack Integration (`Cosmic Kids Bedroom` at `10×` Toy Scale)** *(Locked Commit: `3af4dea`)*
  - **Deliverables:** Integrated *Cosmic Kids Bedroom* by `nova 3d blender` (`ENV_BedroomPack_Unified.fbx`, `<= 1024px` textures) into `Seamkeep_Bedroom.unity` (`40 × 40 × 28 UU`) with tight 14 cm colliders, `SeamSurfaceTag` Foley mapping, Mixed GI bake, and canonical `bedroom.*` ERD sockets.

- `[~]` **4R-2.5 — Full System & Lore Overhaul (Legacy Purge, SaveData v2, 4-Slot/Base/AI/Rally Foundations, Warm Honey-Gold Lighting, Ajar-Drawer Hideout, Living Bulu, Smooth Knee IK, Head Look-At & Cloth/Scarf Motion)** *(Active Sub-Phase)*
  - **Deliverables:**
    - **Complete Legacy & Feature-Bloat Purge:** Purged all quarantined horror/stealth folders (`Assets/_Project/Scripts`, `Scenes`, `Prefabs`, `Art`, `ScriptableObjects`), unused `SampleScene`, `ARCHITECTURE_LivingHouse.md`, `SOURCES_MODELS_CC0.md`, legacy root Blender scripts, `SeamThreadAnchorSocket` / `PF_Socket_ThreadAnchor`, wheeled-racing/top-down-RTS references (repurposing `SeamPlayArenaSocket` to `bedroom.rally.center_rug` `BaseExpansionAndRally`), and `F5–F8` manual weather hotkeys (converting `SeamkeepAtmosphereController` to Story-Chapter Driven). Wired `Unity.AI.Navigation` into `Seamkeep.World`, `Gameplay`, and `Editor` `asmdef`s and set `EditorBuildSettings` to `[Seamkeep_Bedroom, LookDev_SoftSemiRealism, Gym_MovementTest]`.
    - **Unified Canon Lock:** Rewrote `SEAMKEEP_MASTER_BIBLE.md`, `SEAMKEEP_VISUAL_STYLE_GUIDE.md`, `SEAMKEEP_ROADMAP_TRACKER.md`, and `AGENTS.md` locking Syira's space/honey-oak bedroom, **Bulu** (`Plush_BlueBunny`), *Grey Screen / Static* screen-distraction desaturation, `1 broken toy = 1 unique story = 1 roster recruitment`, 4-Slot Workshop, Freeform Base Building, Autonomous Toy AI, 14 cm POV Field Squad Rally, and the High-Craft Custom Blender Asset Law.
    - **`SaveData v2` & Core Foundations (`0 B/frame GC`):** Upgraded `SeamSaveData` to `schemaVersion = 2` with lossless `v1 -> v2` migration (`corePartId`, `chassisPartId`, `locomotionPartId`, `utilityPartId`, `placedBaseItems`, `toyRoster` seeded with `toy.bulu`, `storyChapterIndex`, `discoveredStoryBeats`); added `SeamToyRole`, `SeamRallyCommand`, `SeamToyDefinitionSO`, `SeamBasePropDefinitionSO`, `SeamSquadRallyEvent`, `SeamBaseBuildZone`, `SeamLivingPlushNpc` (attached to **Bulu**'s 6-part hierarchy), and NavMesh-ready `SeamToyAgent`; gated `SeamStitchSocket` & `SeamQuietPerchSocket` with `hasActiveGameplayHandler = false` so zero dummy `[E] Sit` / `[F] Stitch` prompts appear before Phase `4B-3`.
    - **Blender `5.3.1` Ajar-Drawer `"MARKAS RAHASIA"` Surgery & Prop Grounding:** Separated `Bed_Drawer_Ajar` (`~38%` open track travel, natural `~1.6–1.9 UU` climb step onto bed), carved hollow honey-oak `"MARKAS RAHASIA"` interior inside `Bed_FrameMain` (`>= 2.1 UU` clearance, walkable concave collider, `Wood` `SeamSurfaceTag`s), grounded `Pillow_FloorStar` (`0.000 UU` air gap on rug) and all floor/shelf props, cleaned `Curtain_Window` self-intersecting faces + top-pinned gradient, and re-anchored all `10` reachable `bedroom.*` sockets (`livingbase.underbed` & `quiet.fort_corner` inside the hideout, `stitch.fort_flap` beside **Bulu**, lower reachable `stitch.curtain_hem`, `quiet.window_sill`, `rally.center_rug`).
    - **Warm Honey-Gold Late Afternoon Lighting & Razor-Sharp DoF:** Removed washed-out `4.20`/`4.50` fill lights, lowered `ambientIntensity` to `0.50`, tuned `Sun_GoldenAfternoon_Key` to `#FFCA7A` (`intensity 3.35`, raking `~23.5°` window shafts), tucked cozy non-shadow `#FFB454` amber light inside the ajar-drawer hideout (`1 dir + 0 local` shadow casters), boosted tactile normal contrast (`_BumpScale ~1.18–1.25`), tuned filmic `ACES` + `ColorAdjustments` + `SplitToning` (`#FFE0A8` / `#7889A6`), rebaked Mixed GI + hideout Light Probes + Reflection Probe, and retuned `SeamDynamicDofFocus` (`gSharp = 40f`, `gSpan = 80f`, `gMaxRad = 0.26f`, `HighQualitySampling = true`) for 100% razor-sharp toy/room clarity.
    - **Alive Character IK, Head Look-At, Curtain Wind & Scarf Secondary Motion (`0 B/frame GC`):** Added explicit forward-outward knee pole IK hints (`AvatarIKHint.LeftKnee`/`RightKnee`) + smooth `SmoothStep` 4-limb curves + organic hip-pull lift & subtle idle breathing/run lean; added `SeamDollHeadLook` (`yaw ±55°`, `pitch ±25°`, smooth front-orbit & climb fade); authored 5-pass URP 17 `Seamkeep/SoftCurtainWind` shader applied to `Curtain_Window`; added non-humanoid `ScarfTail_L`, `ScarfTail_R`, `Beanie_Pom` child bones in `build_seamdoll_rigged.py` (`28/28` core bones & `CC0_SourceAvatar` preserved) driven by `SeamDollSecondaryMotion`.
  - **Cross-System Links:** Unified Canon ↔ `SaveData v2` ↔ Ajar-Drawer `"MARKAS RAHASIA"` Freeform Base ↔ Living **Bulu** (`toy.bulu`) ↔ Autonomous `SeamToyAgent` & Field Squad Rally ↔ Warm Honey-Gold LookDev.

- `[x]` **4R-2.8 — Root-Cause Fix (Rug Collider Height, Drawer Walk-In Doorway & MeshColliders, Curtain Stripes/Wind, Skinned Scarf Bones, 14 cm Micro-Detail Normals & SSAO Sunlit Pool)** *(Verified & Locked)*
  - **Deliverables:**
    - Fixed `Rug_StripedCenter` axis-rotated collider (`BoxCollider` now flush with `MeshRenderer.bounds.max.y = 0.1492` across all `21.11 × 16.25 UU`, `0.0005 UU` boot contact gap — zero sinking boots).
    - Destroyed every drawer walk-in barrier: swapped `Bed_FrameMain` & `Bed_Drawer_Ajar` from solid `BoxCollider` to exact concave `MeshCollider`, carved a `3.4 UU` wide `"MARKAS RAHASIA"` walk-in doorway through `Bed_Drawer_Ajar`, lowered tray floor to `0.34 UU` (`<= 0.38 UU`, `2.73 UU` clear headroom), and cleared `Pillow_Floor_01` out of the approach lane.
    - Fixed `Curtain_Window` stripes & wind: set `StaticEditorFlags = 0`, `lightmapIndex = -1`, `ShadowCastingMode = Off`, `receiveShadows = false`, assigned `Seamkeep/SoftCurtainWind` (zero lightmap/shadow-map sampling, world-Y pin `0.0` at rod -> `0.45 UU` flowing wave at hem, woven linen micro-detail).
    - Fixed frozen scarf/pom-pom: rebound `SeamDollSecondaryMotion` from zero-weight dummy bones (`Scarf_01`/`Scarf_02`/`PomPom`) to real skinned bones `ScarfTail_L` (206 verts), `ScarfTail_R` (150 verts), and `Beanie_Pom` (1206 verts), verified `43.6°+` live swing.
    - Added 14 cm high-frequency world-space triplanar micro-detail normal + roughness tiling (`_DetailNormalMap`, `_DetailTiling`, `_DetailNormalScale`, `_DetailRoughnessVar`) to `SeamkeepTactileEnvironment.shader` with seamless 512px `T_Detail_WovenFabric_N`, `T_Detail_WoodGrain_N`, `T_Detail_PlasterMatte_N` under `Art/Environment/DetailMaps/`.
    - Upgraded URP SSAO (`Intensity = 0.65`, `Radius = 0.35`, `DirectLightingStrength = 0.25`, `AfterOpaque = false`) and sculpted sunlit pool contrast (`ambientIntensity = 0.36`, `Sun_GoldenAfternoon_Key` `#FFE7BC` @ `4.45`, `shadowStrength = 0.82`, `Euler(45.5, 94, 0)` shining cleanly through `Window_Frame`, `1d+0l` shadow lights, `200+ FPS`).
    - Hardened `SeamkeepMCPDiagnostics` (real Rug visual-top boot check, non-teleport Walk-In Drawer test, Curtain `flags=0/lm=-1/SoftCurtainWind` check, weighted scarf bone & `>= 12°` live swing check) — 3/3 PASS on both `Seamkeep_Bedroom.unity` and `Gym_MovementTest.unity`.

- `[ ]` **4B-3 — Hand-Stitching Bulu & World Seams, Light Thread Pull & Real Quiet Moment Sit/Camera** *(Next Sub-Phase — Phase 4 Golden Lock!)*
  - **Deliverables:**
    - Back-spool (`SpoolSocket`) **Hand-Stitching** handler (`hasActiveGameplayHandler = true` on `SeamStitchSocket`): real sewing needle/thread animation & visual seam mend awakening **Bulu** (`toy.bulu` `isBroken -> false`, `isRestored -> true`) and mending `bedroom.stitch.curtain_hem`.
    - **Light Thread Pull:** Tactile thread tug on lightweight drawer loops, latches, and nearby loose scraps.
    - **Real Quiet Moment Sit & Camera (`SeamQuietPerchSocket`):** Authentic doll sit/stand animations, smooth Cinemachine framing blend at `bedroom.quiet.fort_corner` (inside `"MARKAS RAHASIA"`) and `bedroom.quiet.window_sill`, soft music-box/acoustic swell, and HUD fade.
  - **MCP QA Gate:** All 3 lean probes PASS on Bedroom & Gym + Stitch/Pull/Sit PlayMode verification + `read_console` 0 errors/warnings.

---

## Phase 5 — Core Architecture, `SaveData v2`, Chapter Clock & Scrap Layer

- `[x]` **5A — Modular 5-Assembly Architecture (`asmdef`) & Zero-GC `SeamEventBus`** *(Completed in `4R-1.5B` & expanded with `Unity.AI.Navigation` + `SeamSquadRallyEvent` in `4R-2.5`)*
  - **Deliverables:** `Seamkeep.Core`, `Seamkeep.World`, `Seamkeep.Gameplay`, `Seamkeep.UI`, `Seamkeep.Editor` strict one-way assemblies + zero-boxing struct `SeamEventBus` + `SeamGameBootstrap`.

- `[x]` **5B — Versioned Permanent-ID Save/Load (`SaveData v2`) & Atomic `.bak` Recovery** *(Completed in `4R-1.5B` & upgraded to `v2` with `v1 -> v2` migration in `4R-2.5`)*
  - **Deliverables:** `SeamSaveData` (`schemaVersion = 2`: 4-slot `core/chassis/locomotion/utility` blueprints, `placedBaseItems`, `toyRoster` with `toy.bulu`, `storyChapterIndex`, `discoveredStoryBeats`), lossless `v1 -> v2` migrator, atomic `.tmp -> .bak -> .json` `SeamSaveService`, and automated self-test inside `seamkeep_core_integrity_audit`.

- `[ ]` **5C — Story-Chapter Atmosphere Director & *Grey Screen / Static* Visual/Audio Grammar**
  - **Deliverables:** Wire `SeamkeepAtmosphereController` to chapter milestones (`storyChapterIndex` & `discoveredStoryBeats`), author stylized frost-desaturation shader/VFX boundary for *Grey Screen / Static* pockets (zero horror), and smooth chapter transitions.

- `[ ]` **5D — High-Craft Household Scrap Catalog, Backpack Interdependence & First Broken Toy Sidequest**
  - **Deliverables:** High-craft Blender `5.3.1` PBR scrap props (`<= 1024px` baked maps: wooden buttons, pen springs, bottle caps, magnets, batteries, toy wheels, cardboard), modest doll carry capacity (*Hukum Saling Bergantung*), and the Bedroom's first unique Broken Toy rescue at `bedroom.sidequest.broken_toy` (`1 broken toy = 1 unique story problem = 1 new roster recruitment`).

---

## Phase 6 — 4-Slot Toy Workshop, Freeform Base & Autonomous Toy AI *(Chapter 1 Vertical Slice!)*

- `[ ]` **6A — 4-Slot Modular Toy Workshop (`Core`, `Chassis`, `Locomotion`, `Utility`) & Practical Tool Crafting**
  - **Deliverables:** Tactile workbench camera & storybook UI at `bedroom.workshop.desk`, high-craft Blender module meshes, `Single Root Controller + Socketed Modules` spawning, Layer-2 procedural wheel/spider-leg/wing animations, and custom toy naming/thread-color personalization persisted in `SaveData v2`.

- `[ ]` **6B — Freeform Base Building Inside `"MARKAS RAHASIA"` & Center Rug (`SeamBaseBuildZone`)**
  - **Deliverables:** Live freeform surface placement, smooth Y-rotation, zero-GC overlap validation, and runtime `NavMeshObstacle` carving inside the Ajar-Drawer `"MARKAS RAHASIA"` hideout and `bedroom.rally.center_rug` expansion zone, persisted via `placedBaseItems`.

- `[ ]` **6C — Autonomous Living Toy AI Routines & Chapter 1 Bedroom Vertical Slice Lock**
  - **Deliverables:** Full NavMesh bake across Bedroom floor, ajar-drawer hideout, and ramps; live `SeamToyAgent` routines (`Rest`, `Wander`, `HaulScrap`, `WorkStation`, `ChatWithBulu`, `Guard`) interacting with placed base furniture and **Bulu**; **Playable Chapter 1 Vertical Slice Demo Lock!**

---

## Phase 7 — 14 cm POV Field Squad Rally & Multi-Room House Expansion (Zones 2–5)

- `[ ]` **7A — 14 cm POV Field Squad Rally & *Grey Screen / Static* Skirmishes**
  - **Deliverables:** Live whistle command wheel/hotkeys (`Follow`, `Charge`, `Defend`, `Repair`, `Dismiss` via `SeamSquadRallyEvent`) snapping autonomous toys into tactical squad formations right around `SK_SeamDoll`, cooperative Static frost clearing, and mid-rally hand-stitching revives.

- `[ ]` **7B — Additive Room Streaming & Zone 2: Lorong & Tangga (Hallway & Stairs)**
  - **Deliverables:** Seamless async portal streaming (`bedroom.exit.south_door`, max 2 rooms resident, VRAM `<= 2.2 GB`) into unified artist Hallway & Stairs at `10×` scale + forward outpost.

- `[ ]` **7C — Zone 3: Ruang Keluarga (Living Room) & Zone 4: Balkon / Teras (Balcony)**
  - **Deliverables:** Sofa-cushion dark canyons (requiring `Utility` Lamp & Magnet toys), downstairs *Grey Screen* source encounters, and breezy semi-outdoor Balcony diorama.

- `[ ]` **7D — Zone 5: Loteng Kenangan (Memory Attic via `bedroom.exit.air_vent`)**
  - **Deliverables:** Sunbeam-lit Memory Attic, Syira's earliest childhood keepsake vaults, dormant heirloom toy recruitments, and full 5-zone interconnected shortcut network.

---

## Phase 8 — Unique Broken-Toy Stories, Partner Evolutions & Memory Sketchbook

- `[ ]` **8A — House-Wide Broken-Toy Side Stories (`1 Broken Toy = 1 Unique Story = 1 Recruitment`)**
  - **Deliverables:** Bespoke narrative/physical rescue arcs across Zones 2–5 where each healed toy brings a distinct personality, base routine, and Field Squad Rally specialty.

- `[ ]` **8B — Household-Scrap Partner Evolutions, Memory Sketchbook & Photo Diorama Mode**
  - **Deliverables:** Visible household-scrap upgrades earned through companion trust (`trustLevel`), hand-drawn **Memory Sketchbook** linked to Quiet Moments & story beats, and free-camera **Photo Diorama Mode** (`PhotoBokeh` DoF).

---

## Phase 9 — Real-Time In-Engine Cutscenes & Act IV Escalation

- `[ ]` **9A — Real-Time Cutscene Director (`Timeline 1.8.13` + `Cinemachine 3.1.8`)**
  - **Deliverables:** Clean input-lock handoff & real-time in-engine cutscenes featuring the player's actual customized 4-slot toys, woven stitches, and freeform base decor.

- `[ ]` **9B — Act IV House-Wide *Grey Screen / Static* Surge**
  - **Deliverables:** Story-chapter atmosphere escalation (`Night` / `Rain` static chill) testing base defenses and multi-squad interdependence leading into the finale.

---

## Phase 10 — Act V *"The Final Stitch"*, Endless Toybox & 0-Bug Ship Polish

- `[ ]` **10A — Act V *"The Final Stitch"* Climax & Interactive Credits**
  - **Deliverables:** Unforgettable bedroom-to-house 14 cm POV Field Squad Rally uniting **Bulu**, every rescued toy, and every crafted 4-slot companion to stitch honey-gold warmth back through Syira's home.

- `[ ]` **10B — Endless Toybox Post-Game, RTX 2050 60 FPS Soak & Release Build**
  - **Deliverables:** Seamless post-credits free-play across all 5 sunlit zones, multi-hour `0 B/frame GC` / `<= 2.2 GB VRAM` soak audit, full 3-probe suite green across every zone, and Windows Release Build verification.

---

## Visual Feel & Manual Review Notes

1. **`Anim_Push` Leg Cadence (`3.20×`, `pushSpeed = 0.78 UU/s`):** Grounded stride with `0.0000 UU` planted-foot slip and `0.0000 UU` hand penetration verified on `Gym_MovementTest.unity`.
2. **Phase 4R-2.5 `[STOP-GATE]` Visual Review Queue:** Inspect all 5 sharp PlayMode renders (`QA_Reports/phase4r25_warm_honey_overview.png`, `phase4r25_grounded_drawer_hideout.png`, `phase4r25_doll_headlook_scarf.png`, `phase4r25_bulu_living_curtain.png`, `phase4r25_climb_knee_check.png`) verifying rich honey-gold sunlight contrast, zero floating props, warm amber-lit ajar-drawer `"MARKAS RAHASIA"` hideout, razor-sharp far-only DoF, living **Bulu** + swaying backlit curtain, smooth forward-pole knee climbing, camera head look-at + scarf/pom-pom motion, and zero dummy `[E] Sit` / `[F] Stitch` HUD prompts before starting **Phase `4B-3`**.
