# AGENTS.md — SEAMKEEP Engineering & Creative Constitution

> **Project:** **SEAMKEEP** (`D:\FIRST 3D GAME`) — Cozy-Magical 3D Miniature Adventure (50–100+ Hour Indie Adventure, Phase 4 → Phase 10).
> **Engine Baseline:** Unity `6000.0.84f1` · URP `17.0.4` (Shader Graph `17.0.4`) · Input System `1.20.0` · AI Navigation `2.0.14` · Cinemachine `3.1.8` · Timeline `1.8.13` · Test Framework `1.6.0` · Blender `5.3.1` (`D:\SteamLibrary\steamapps\common\Blender\blender.exe`) · `unityMCP` `v10.3.0`.
> **Canonical Locked Checkpoints:** `2cb2685` (Phase 4A) · `1ea7889` (Phase 4B-1) · `281091c` (Governance) · `f4d8c1c` (Phase 4B-1.5) · **Phase 4R-1 / 4R-1.5A / 4R-1.5B** (Prefab-Socket Architecture, Lean 3-Probe QA, Custom URP 17 HLSL Shaders & 5-Asmdef Core) · `3af4dea` (Phase 4R-2 Unified *Cosmic Kids Bedroom* 10× Integration) · **Phase 4R-2.5** (Legacy Purge, Unified Canon, SaveData v2, 4-Slot/Freeform Base/Autonomous Toy AI/Field Squad Rally Foundations, Warm Honey-Gold LookDev, Ajar-Drawer `"MARKAS RAHASIA"` Hideout, Living **Bulu**, Smooth Knee IK, Head Look-At & Cloth/Scarf Motion).

---

## 1. Mandatory Session Boot Protocol (Run Before ANY Plan or Edit)

Before designing, coding, or modifying assets in **any** session, every agent MUST:
1. Read **`Docs/SEAMKEEP_MASTER_BIBLE.md`** (emotional soul, Syira & **Bulu** canon, *Grey Screen / Static* theme, 8 pillars, `SaveData v2` ERD, RTX 2050 budgets, 7 mega-project risk mitigations).
2. Read **`Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md`** (Global **"Soft Semi-Realism"** law — Pixar *Toy Story 4* / *Pikmin 4* / *It Takes Two*, Warm Honey-Gold Late Afternoon Master Lighting, razor-sharp far-only DoF, custom URP 17 HLSL shaders, and the High-Craft Custom Blender Asset Law).
3. Read **`Docs/SEAMKEEP_ROADMAP_TRACKER.md`** (confirm exact active sub-phase, deliverables, Cross-System links, and queued Visual Feel notes).
4. Run a quick `git status --short` check, and if the Unity Editor is open, run `read_console` via `unityMCP` (or `Tools/Python/unity_cmd.py`) to confirm `0 errors / 0 warnings` before starting work.

---

## 2. Absolute Creative Red Lines & Hard Production Bans

### 2.1 Hard Pipeline Bans (Zero Exceptions)
- **BANNED — Python Procedural Room/Furniture Generators:** NEVER generate 3D furniture, clothes, shoes, or room layouts via primitive-blob Python Blender scripts.
- **BANNED — Hardcoded C# Room Builders:** NEVER hardcode room layouts in C# `Builder.cs` scripts that wipe and re-place furniture via `Vector3` coordinates.
- **BANNED — Disconnected Asset Soup:** NEVER mix disconnected photoreal scans (e.g., antique Poly Haven scans) with stylized low-poly meshes and flat 2D procedural rugs.
- **BANNED — Raw Untextured Primitives:** NEVER ship untextured Blender cubes/cylinders/spheres as story props, scrap items, or crafted toy parts.
- **BANNED — Arbitrary `F5–F8` Weather/Prop-Shuffling Sprawl:** NEVER bolt random daily prop teleportation or manual `F5–F8` weather hotkeys onto the core loop. Lighting and atmosphere transitions are strictly **Story-Chapter Driven** across Acts I–V.

### 2.2 Production & Art Craft Laws (Professional Indie Workflow)
- **Art Direction — Soft Semi-Realism (Pixar *Toy Story 4* / *Pikmin 4* / *It Takes Two*):** Real physical PBR material response (`Seamkeep/TactileEnvironment`, `Seamkeep/PlushCloth`, `Seamkeep/SoftCurtainWind`) paired with soft rounded bevels, rich **Warm Honey-Gold Sunlit Key (`#FFCA7A`) vs Cool Indigo Sky Shadow (`#7889A6`)** contrast (zero washed-out overpowered fill lights!), and **razor-sharp far-only Depth of Field** (`gSharp >= 38f`, `gSpan >= 75f`, `gMaxRad <= 0.30f`) at 14 cm doll scale (`1 UU = 10 cm`; `SK_SeamDoll = 1.40 UU`).
- **High-Craft Custom Blender Asset Law:** Whenever a bespoke story prop, household scrap, Workshop module, or base item is authored in Blender `5.3.1`, it MUST match *Cosmic Kids Bedroom*'s Soft Semi-Realism fidelity using full Blender production craft — Subdivision Surface, weighted bevels, Cloth/Displace folds, and multi-layer procedural PBR shader nodes baked cleanly into `<= 1024px` Albedo / Normal / Roughness / AO maps.
- **Art/Code Separation (Prefab + Semantic Socket Architecture):** All ERD and Roadmap gameplay hooks attach as lightweight modular **Socket Prefabs** (`Assets/_Project/Seamkeep/Prefabs/Sockets/`, inheriting `Seamkeep.World.SeamWorldSocketBase`) with permanent string `socketId` keys. Swapping, upgrading, or rearranging artist-made environment packs in Unity Scene View MUST NEVER break gameplay code or Save/Load IDs.
- **AI vs Human Ownership:**
  - **AI Owns:** C# systems, modular sockets, `SaveData v2`, NavMesh & autonomous Toy AI, shaders & URP master materials, lighting & post-processing profiles, physics/animation/IK polish, surgical pack prep, technical QA probes, and clean Git checkpoints.
  - **Unified Human-Authored Environment Packs:** Room architecture and spatial composition derive from unified, artist-authored environment packs (*Cosmic Kids Bedroom*) arranged cleanly at `10×` Toy Scale.

### 2.3 Creative Soul Red Lines (Locked Canon — Zero Drift!)
- **ZERO Horror or Stealth-Monster Tropes:** SEAMKEEP is warm, cozy-magical, slow-paced, and deeply emotional. Never introduce jumpscares, stalking shadow entities, or "noisy prop alerts scary monster" stealth loops.
- **The Antagonist (*Grey Screen / Static*):** Represents the creeping cold desaturation and screen-distraction pull slowly causing **Syira** (~7–10yo boy) to forget his childhood toys — manifested as stylized frost/static constructs that drain warmth and color, countered on the player's terms through stitching, warmth, and toy companionship.
- **Focused Gameplay Scope (No Dropped Distractions):**
  - **Spool Thread (`SpoolSocket`):** Strictly for **Hand-Stitching**, **Light Thread Pull**, and **Toy Repair** (NO pendulum Spider-Man thread swinging or aerial swing time-trials).
  - **Bulu & Broken Toys (*Mainan Rusak*):** **Bulu** (`Plush_BlueBunny`) is Syira's oldest bedtime guardian plush and mentor of the Ajar-Drawer `"MARKAS RAHASIA"` hideout. Every broken toy obeys **`1 broken/lost toy = 1 unique story problem = 1 new bond/ability/roster recruitment`** (zero repetitive fetch filler).
  - **Field Squad Rally (14 cm POV, Zero Top-Down RTS / Zero Wheeled Racing):** Players command recruited and 4-slot crafted toys directly from the 14 cm cloth-doll's perspective (`Follow`, `Charge`, `Defend`, `Repair`, `Dismiss` rally whistle commands) rather than shifting into a detached top-down RTS view.
- **Mandatory Dual Design Filter:**
  1. **Cross-System Synergy Check (Anti-Filler Law):** Every side activity or collectible MUST meaningfully feed into **at least 2 other core systems** (e.g., Broken Toy rescue → Living Base resident + Field Squad Rally role + Memory Sketchbook).
  2. **Human Soul Check:** Must deliver genuine warmth, tactility, agency, wonder, chosen-family care, or quiet presence (*Duduk & Menikmati Suasana*).

---

## 3. Architecture, Workspace & Performance Laws

### 3.1 Workspace Isolation, 5-Asmdef Boundary & File Safety
- **Active Production Zone:** Create and edit custom SEAMKEEP code and assets exclusively inside **`Assets/_Project/Seamkeep/`** (plus companion scripts inside `Tools/Python/` and `Tools/Blender/Seamkeep/`).
- **Strict 5-Assembly One-Way Architecture:**
  - `Seamkeep.Core` (zero internal deps: SaveData v2, SaveService, EventBus, Bootstrap, FrameRateConfig, Toy/Base definitions)
  - `Seamkeep.World` (`-> Core`, `Unity.AI.Navigation`, URP: Semantic Sockets, `SeamBaseBuildZone`, `SeamLivingPlushNpc`, `SeamSurfaceTag`, chapter atmosphere)
  - `Seamkeep.Gameplay` (`-> Core, World`, `Unity.AI.Navigation`, InputSystem, Cinemachine, URP: `SeamDollController`, IK, `SeamDollHeadLook`, `SeamDollSecondaryMotion`, `SeamToyAgent`, `SeamDynamicDofFocus`)
  - `Seamkeep.UI` (`-> Core`, InputSystem, TMP, uGUI: `SeamHudController` cream-paper diegetic HUD)
  - `Seamkeep.Editor` (`-> all runtime`, `Unity.AI.Navigation`, `MCPForUnity.Editor`: Pack Adapter, LookDev Setup, Gym Builder, Lean 3-Probe Diagnostics)
- **Strictly Protected Files (NEVER Manually Text-Edit):** Do NOT hand-edit `.meta`, `.unity`, `.prefab`, `.inputactions`, `Packages/manifest.json`, `ProjectSettings/`, `Library/`, `Logs/`, `Temp/`, or `Builds/` unless explicitly approved by the user. Mutate scenes, prefabs, build settings, URP profiles, and assets strictly via Unity Editor C# APIs / `unityMCP`.
- **Open Editor Safety:** **NEVER** run `Unity.exe -batchmode` against an already open Unity Editor workspace.

### 3.2 Live Unity MCP & Fallback Bridge
- **Primary Channel:** Native `unityMCP` (`v10.3.0`, `com.coplaydev.unity-mcp`, `Stdio` port `6400`).
- **Documented Fallback:** `Tools/Python/unity_cmd.py` (`python Tools/Python/unity_cmd.py list` / `call <tool_name> '<json_args>'`).

### 3.3 Hard Engineering & RTX 2050 (4 GB VRAM, 60 FPS Floor / Dynamic 144 Hz+ Sync) Budgets
- **Frame Rate & Hz-Sync:** **60 FPS** minimum worst-case floor on RTX 2050 4 GB; runtime display target dynamically matches monitor refresh rate (up to **144 Hz+** via `SeamkeepFrameRateConfig` `MatchMonitor`, `dt`-independent math, and `RigidbodyInterpolation.Interpolate` on physics props).
- **Zero Hot-Path GC:** Strictly **`0 B/frame GC`** inside `Update`, `FixedUpdate`, `LateUpdate`, and `OnAnimatorIK` across all Core, World, Gameplay, and UI scripts (`*NonAlloc` physics, cached delegates, `MaterialPropertyBlock`, object pooling).
- **Room Geometry & Lighting Caps:** `<= 350k` triangles per active room zone (`150k–350k` full-room target); **max `1` directional shadow-casting light + `<= 2` local shadow-casting lights** per active zone (`Seamkeep_Bedroom.unity` runs strictly **`1 dir + 0 local`** shadow casters!).
- **Texture & VRAM Caps:** **`1024px` max** for standard world PBR textures (panoramic skybox HDRI `2048px` exempt); active VRAM `<= 2.2 GB` via additive room streaming (max 2 rooms resident).
- **Workshop, Base & Toy AI Scalability Laws:**
  - **SaveData v2 (`SeamSaveData`):** Permanent human-readable string IDs (`socketId`, `toy.bulu`, `corePartId/chassisPartId/locomotionPartId/utilityPartId`), safe `v1 -> v2` forward migration, and atomic `.tmp -> .bak -> .json` rotation.
  - **4-Slot Modular Toy Workshop:** Strictly **`Single Root Controller + Socketed Modules`** (one root `Collider`/motor + 4 collider-free visual/procedural child modules — **zero** chained multi-Rigidbody joints).
  - **Freeform Base & Autonomous Toy AI:** Free surface placement + overlap validation + runtime NavMesh carving inside `SeamBaseBuildZone` volumes; time-sliced (`0.25–0.5s`, 0 GC) `SeamToyAgent` routine state machine with instant `SeamRallyCommand` Field Squad Rally override.

---

## 4. Autonomous MCP Verification & Governance Gate (Lean 3-Probe Gate — Non-Negotiable)

Before concluding or pausing at `[STOP-GATE]` on **any** gameplay, animation, physics, camera, shader/lookdev, or scene task, you MUST run all **3 lean technical probes** via `unityMCP` (`SeamkeepMCPDiagnostics.cs`) on BOTH **`Seamkeep_Bedroom.unity`** AND **`Gym_MovementTest.unity`** and critically inspect real PlayMode renders:

1. **`seamkeep_core_integrity_audit`:** Verifies `0` Console errors/warnings, `0` missing scripts, `0` missing/pink materials, strictly `1/1 Player_SeamDoll` (`0` leaked clones, `0` invalid or T-Pose-stuck Animators in Edit & Play Mode, `28/28` core Humanoid/Soul bones intact), `1/1` MainCamera & AudioListener & `CM_SeamkeepCamera`, valid unique permanent `socketId`s across all `SeamWorldSocketBase` components, and **`SaveData v2` JSON round-trip + `v1 -> v2` backward migration PASS**.
2. **`seamkeep_locomotion_ik_audit`:** Live PlayMode regression check verifying Walk/Run/CrouchWalk/Push foot-slide (`<= 0.06 UU` Walk/Crouch/Push, `<= 0.09 UU` Run, zero pre-brace push drift), Push hand/head/chest contact (`<= 0.025 UU`), Crouch ceiling clearance, smooth-knee 4-limb `LedgeClimb` IK (`L140` & `L200` on `Gym_MovementTest.unity`), and `CinemachineDeoccluder` orbit clearance (`0` occluded angles / `0` near-plane clips).
3. **`seamkeep_perf_budget_audit`:** Verifies active triangle budget (`<= 350k` tris), texture max-size cap (`<= 1024px`), shadow-casting light cap (`<= 1` dir + `<= 2` local), `SeamkeepFrameRateConfig` `MatchMonitor` Hz-sync & `RigidbodyInterpolation.Interpolate`, `0 B/frame` hot-path GC static & Gen0 runtime verification, and live PlayMode `>= 60 FPS` RTX 2050 floor.
4. **Console, Visual & Roadmap Sync Gate:** Confirm `read_console` = `0 errors / 0 warnings`, inspect every captured PlayMode PNG via `read_file` (autonomously fixing any visual flaw up to 3 attempts before committing), and keep `Docs/SEAMKEEP_ROADMAP_TRACKER.md` & `Docs/SEAMKEEP_MASTER_BIBLE.md` 100% synchronized.

### 4.1 Zero-Blindspot Physical & Visual QA Laws (Permanent — Phase 4R-2.7+)
- **Neighbor Clearance Law:** Whenever ANY mesh is moved, scaled, or opened in Blender/Unity (e.g., sliding a drawer out), you MUST verify zero bounding-box/mesh overlap with neighboring props (`>= 0.35 UU` clearance) and zero pinched cloth/bedding.
- **Flat Walkable Cavity Law:** Any interior hideout/walkable tray MUST have a single flat, continuous walkable floor collider (ZERO phantom interior steps/lips that leave feet hanging) AND a solid sealed underside/ceiling (ZERO hollow air gaps beneath floating duvets/mattresses).
- **Single-Sided Cloth Shadow Law:** Thin wind-displaced cloth (`Curtain_Window`) MUST NEVER produce jagged self-shadow acne stripes (`Cast Shadows = Off`, `Receive Shadows = Off`, non-`BatchingStatic`) and MUST clear supporting ledges/sills (`>= 0.15 UU` vertical margin).
- **Close-Up Proof Law:** Never declare visual PASS from wide room shots alone — always inspect close-up contact renders at the exact edited joints/feet/cloth!

---

## 5. Legacy Purge Record (Completed in Phase 4R-2.5)

All early horror/stealth prototype assets (`Assets/_Project/Scripts/`, `Assets/_Project/Scenes/`, `Assets/_Project/Prefabs/`, `Assets/_Project/Art/`, `Assets/_Project/ScriptableObjects/`), unused `Assets/Scenes/SampleScene.unity`, retired `SeamThreadAnchorSocket` / `PF_Socket_ThreadAnchor`, legacy root Blender furniture scripts (`Tools/Blender/bedroom_layout.py`, `build_bedroom_blockout.py`, `build_player_doll.py`), and obsolete docs (`Docs/ARCHITECTURE_LivingHouse.md`, `Docs/SOURCES_MODELS_CC0.md`) have been **permanently purged** from the working tree. **NEVER** resurrect or copy patterns from historical prototype commits.
