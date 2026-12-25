# AGENTS.md — SEAMKEEP Engineering & Creative Constitution

> **Project:** **SEAMKEEP** (`D:\FIRST 3D GAME`) — Cozy-Magical 3D Miniature Adventure (50–100+ Hour Indie Adventure, Phase 4 → Phase 10).
> **Engine Baseline:** Unity `6000.0.84f1` · URP `17.0.4` (Shader Graph `17.0.4`) · Input System `1.20.0` · AI Navigation `2.0.14` · Cinemachine `3.1.8` · Timeline `1.8.13` · Test Framework `1.6.0` · Blender `5.3.1` (`D:\SteamLibrary\steamapps\common\Blender\blender.exe`) · `unityMCP` `v10.3.0`.
> **Canonical Locked Checkpoints:** `2cb2685` (Phase 4A) · `1ea7889` (Phase 4B-1) · `281091c` (Governance) · `f4d8c1c` (Phase 4B-1.5).

---

## 1. Mandatory Session Boot Protocol (Run Before ANY Plan or Edit)

Before designing, coding, or modifying assets in **any** session, every agent MUST:
1. Read **`Docs/SEAMKEEP_MASTER_BIBLE.md`** (emotional soul, spoiler-free canon, 8 pillars, RTX 2050 budgets, 7 mega-project risk mitigations).
2. Read **`Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md`** (Global **"Cozy Tactile Semi-Realism"** law, Canonical PBR Calibration Table, Eye-Comfort lighting/shadow/post-FX ranges, and `SK_SeamDoll` style cohesion).
3. Read **`Docs/SEAMKEEP_ROADMAP_TRACKER.md`** (confirm exact active sub-phase, deliverables, Cross-System links, and queued Visual Feel notes).
4. Run a quick `git status --short` check, and if the Unity Editor is open, run `read_console` via `unityMCP` (or `Tools/Python/unity_cmd.py`) to confirm a clean baseline before starting work.

---

## 2. Absolute Creative Red Lines (Zero Drift Back to Legacy Prototypes)

- **ZERO Horror or Stealth-Monster Tropes:** SEAMKEEP is warm, cozy-magical, slow-paced, and deeply emotional. Never introduce jumpscares, stalking shadow entities, "noisy prop alerts scary monster" stealth loops, dark grimdark tones, or petty toy-jealousy plots. Danger is always stylized (the subtle cold *Grey Screen / Static* drain) and strictly on the player's terms.
- **ZERO Bare Symmetrical Boxes or AI-Slop Plastic:** Every room must meet the **"Handcrafted Diorama"** bar—10× real-world scale (`1 UU = 10 cm`; player cloth doll `SK_SeamDoll` = `1.40 UU`), lived-in asymmetric composition, warm tactile CC0 PBR materials, multi-layer verticality, and environmental storytelling instead of text walls.
- **Mandatory Dual Design Filter (Before Adding Any Side Feature or Mechanic):**
  1. **Cross-System Synergy Check (Anti-Filler Law):** Every side activity, minigame, or collectible MUST meaningfully feed into **at least 2 other core systems** (e.g., Workshop blueprints + Base comfort, or Partner bond + Sketchbook lore). Zero disposable filler.
  2. **Human Soul Check:** Must deliver genuine warmth, tactility, agency, wonder, chosen-family care, or quiet delight (*Duduk & Menikmati Suasana*).

---

## 3. Architecture, Workspace & Performance Laws

### 3.1 Workspace Isolation & File Safety
- **Active Production Zone:** Create and edit custom SEAMKEEP code and assets exclusively inside **`Assets/_Project/Seamkeep/`** (and companion generators/tools inside `Tools/Blender/Seamkeep/` and `Tools/Python/`).
- **Strictly Protected Files (NEVER Manually Text-Edit):** Do NOT hand-edit `.meta`, `.unity`, `.prefab`, `.inputactions`, `Packages/manifest.json`, `ProjectSettings/`, `Library/`, `Logs/`, `Temp/`, or `Builds/` unless explicitly approved by the user. Mutate scenes, prefabs, URP profiles, and assets strictly via Unity Editor C# APIs / `unityMCP`.
- **Open Editor Safety:** **NEVER** run `Unity.exe -batchmode` against an already open Unity Editor workspace.
- **Context Hygiene:** Exclude `Library/`, `Temp/`, `Logs/`, `Builds/`, and raw binary art files from broad context scans.
- **Workflow Discipline:** Present a brief plan before multi-file changes. Fix compile errors surgically without rewriting unrelated working scripts. Verify installed package namespaces before writing Unity 6 URP / Cinemachine 3 / Input System code.

### 3.2 Live Unity MCP & Fallback Bridge
- **Primary Channel:** Native `unityMCP` (`v10.3.0`, `com.coplaydev.unity-mcp`, `Stdio` port `6400`).
- **Documented Fallback:** If native `unityMCP` tools are not attached in a session, use `Tools/Python/unity_cmd.py` (connects directly via stdio to Unity's `StdioBridgeHost` on port `6400`):
  - List tools: `python Tools/Python/unity_cmd.py list`
  - Call tool: `python Tools/Python/unity_cmd.py call <tool_name> '<json_args>'`

### 3.3 Hard Engineering & RTX 2050 (4 GB VRAM, 60 FPS Floor / Dynamic 144 Hz+ Sync) Budgets
- **Frame Rate & Hz-Sync:** **60 FPS** is the minimum worst-case floor on RTX 2050 4 GB; runtime display target dynamically matches the player's monitor refresh rate (up to **144 Hz+** via `SeamkeepFrameRateConfig` `MatchMonitor` VSync/Hz-sync, `Time.deltaTime` / `Time.fixedDeltaTime` everywhere, and `RigidbodyInterpolation.Interpolate` on physics props).
- **Zero Hot-Path GC:** Strictly **`0 B/frame GC`** inside `Update`, `FixedUpdate`, and `LateUpdate` across locomotion, IK, camera, AI, weather, and VFX scripts (use `*NonAlloc` physics, cached delegates, `MaterialPropertyBlock`, object pooling).
- **Room Geometry & Lighting Caps:** `150k–350k` triangles per active room zone; **max `1` directional shadow-casting light + `2–3` local shadow-casting lights** per active zone (use baked/non-shadow warm bounce fills freely).
- **Texture & VRAM Caps:** **`1024px` max** for standard world PBR textures (hero exceptions only with Profiler VRAM headroom verified); keep active VRAM `<= 2.2 GB` via additive room streaming (max 2 rooms resident).
- **Scalability Laws (Phase 5 → Phase 10):**
  - *Phase 5+:* Split scripts into modular **Assembly Definitions (`asmdef`)** + decoupled event bus; author **Versioned JSON Save/Load** using **permanent string IDs** (never Unity instance IDs) with atomic `.tmp` → `.bak` backup rotation.
  - *Phase 6+:* All Modular Toy Workshop creations MUST use **`Single Root Controller + Socketed Modules`** (one root `Collider`/motor + collider-free visual/procedural Layer-2 child modules — **zero** chained multi-Rigidbody joints).
  - *Phase 7+:* Use **Object Pooling**, time-sliced resident AI (`0.25–0.5s` ticks, 0 GC), **additive room streaming**, and real-time in-engine `Timeline` + `Cinemachine 3` cutscenes (never bloated pre-rendered videos).

---

## 4. Autonomous MCP Verification & Governance Gate (Every Task — Non-Negotiable)

Before concluding or pausing at `[STOP-GATE]` on **any** gameplay, animation, physics, camera, or level-design task, you MUST run an automated bug-hunt via `unityMCP` (or `Tools/Python/unity_cmd.py`):

1. **Run Relevant `SeamkeepMCPDiagnostics` Probes (9 Mandatory Probes)** (native MCP tools or `Tools/Seamkeep/QA/*` menu items):
   - `seamkeep_foot_slide_audit` — Walk/Crouch/Push planted-foot slip `<= 0.06 UU`, Run `<= 0.09 UU`, zero pre-brace Push sliding.
   - `seamkeep_contact_clipping_audit` — Push hand/head/chest penetration `<= 0.025 UU`, Crouch ceiling clearance, and `LedgeClimb` (`1.40 UU` & `2.00 UU`) hand gap `<= 0.045 UU`, wall-foot gap `<= 0.060 UU`, limb/body penetration `<= 0.025 UU`, and grounded top finish.
   - `seamkeep_camera_occlusion_audit` — `0` occluded orbit angles & `0` near-plane clips in open space and crouch tunnels.
   - `seamkeep_capture_contact_closeups` — Saves `QA_Reports/qa_closeup_push_hands.png`, `qa_closeup_push_feet.png`, `qa_closeup_crouch.png`, `qa_closeup_ledge_side.png`, and `qa_closeup_ledge_front.png`.
   - `seamkeep_scene_readiness_audit` — `0` missing/pink materials, `0` missing scripts, `0` props floating `> 0.01 UU`, `0` missing walkable colliders, `>= 60 FPS` after warmup.
   - `seamkeep_entity_integrity_audit` — **(Mandatory Probe #6 on every scene build & gameplay task)** Audits BOTH Edit Mode and Play Mode; hard-fails if `Player_SeamDoll` count `!= 1`, total `SK_SeamDoll`/`CC0_SourceAvatar` rigged visual hierarchies (including leaked non-preview `HideAndDontSave` clones) `!= 1`, `SeamDollAnimatorIKRelay` `!= 1`, any active `Animator` lacks controller/valid avatar or stays stuck in T-Pose during Play Mode, or duplicate `MainCamera`/`AudioListener`/`CM_SeamkeepCamera`/singleton managers exist.
   - `seamkeep_prop_solidity_audit` — **(Mandatory Probe #7 on every scene build)** Scans all visible solid furniture/prop renderers (excluding explicitly tagged non-solid FX/background/decal layers/prefixes and `Player_SeamDoll`); hard-fails if any solid furniture/prop lacks an enabled non-trigger `Collider` OR if multi-part assembly sub-meshes float detached by `> 0.03 UU`.
   - `seamkeep_layout_sanity_audit` — **(Mandatory Probe #8 on every scene build)** Hard-fails on unintended solid-furniture interpenetration (`> 0.08 UU` core overlap between distinct furniture roots), ungrounded floor props hovering `> 0.01 UU`, missing UVs or untextured single-color placeholder meshes on organic props, rugs blocking the ajar door sweep path, invisible collider slabs blocking Under-Bed `Living Base` standing (`1.40 UU`) / crouched (`0.88 UU`) entry tunnels, or RTX 2050 budget violations (`150k–350k` tris, `<= 1024px` textures, `<= 1 dir + 3 local` shadow lights).
   - `seamkeep_collider_fidelity_and_luminance_audit` — **(Mandatory Probe #9 on every scene build)** Hard-fails if any solid-prop collider extends `> 0.15 UU` beyond its visible mesh bounds, if any floor-walkable prop (`Rug`/`Gamepad`/`Comic`) has collider top or downward raycast `> 0.25 UU`, or if live PlayMode default-mood interior room luminance (excluding outside window sky) `< 0.28 sRGB` or `Player_SeamDoll` screen-space bbox luminance `< 0.20 sRGB`.
2. **Console & Visual Gate:**
   - Run `read_console` and verify **`0` errors and `0` warnings**.
   - Visually inspect live PlayMode close-up (`qa_closeup_*.png`) and overview/filmstrip screenshots with `read_file` before reporting success.
3. **Autonomous Self-Correction Loop:**
   - If **any** probe hard-fails or visual inspection reveals clipping, foot-sliding, camera occlusion, floating props, or Console warnings, diagnose and fix the root cause autonomously (up to **3 attempts**) and re-verify until all gates pass — never hand a buggy build to the user.
4. **Governance & Roadmap Sync Gate (6th Gate Law):**
   - Before committing any sub-phase checkpoint, update the corresponding checkbox, commit hash, and Visual Feel notes in **`Docs/SEAMKEEP_ROADMAP_TRACKER.md`** AND verify zero creative or technical drift against **`Docs/SEAMKEEP_MASTER_BIBLE.md`**.

---

## 5. Legacy Quarantine Map — `DEPRECATED — DO NOT EXTEND OR REFERENCE`

The repository still retains early prototype files outside `Assets/_Project/Seamkeep/` for historical/compile safety. **Do NOT delete them without explicit approval, and NEVER extend, reference, copy architecture from, or resurrect them in SEAMKEEP:**

### Deprecated Documentation
- `Docs/ARCHITECTURE_LivingHouse.md` — **`DEPRECATED`** pre-SEAMKEEP v1 architecture doc (outdated "Bedroom Doll Game" title, wrong Room 4/5 names `Kitchen_Pantry`/`Study_AtticNook`, cramped `40×50×29 UU` bedroom, 3 moods missing `Rain`, outdated roadmap order, references legacy `NoiseSystem`/`CHAR_PlayerDoll`/`Dev_Greybox.unity`). Superseded completely by `Docs/SEAMKEEP_MASTER_BIBLE.md` and `Docs/SEAMKEEP_ROADMAP_TRACKER.md`.

### Deprecated Horror/Stealth-Era & Pre-Seamkeep Scripts/Configs (`Assets/_Project/Scripts/` & `ScriptableObjects/`)
- `Assets/_Project/Scripts/AI/` (`ShadowEntityAI.cs`, `EntityAIConfig.cs`) & `Assets/_Project/ScriptableObjects/DefaultEntityAIConfig.asset` — **`DEPRECATED`** abandoned scary-entity stealth prototype.
- `Assets/_Project/Scripts/Systems/` (`NoiseSystem.cs`, `ChildSleepSystem.cs`, `ILightZone.cs`, `DebugHudOverlay.cs`, `RoomMoodController.cs`) — **`DEPRECATED`** legacy stealth/v1 systems.
- `Assets/_Project/Scripts/Interactions/` (`NoisyProp.cs`, `GrappleAnchor.cs`, `IInteractable.cs`, `LampSwitchInteractable.cs`) — **`DEPRECATED`** legacy pre-`Seamkeep/` interactions (`NoisyProp` is a retired horror-stealth concept).
- `Assets/_Project/Scripts/Player/` (`DollInputReader.cs`, `DollMotor.cs`, `DollMovementConfig.cs`, `DollProceduralAnimator.cs`, `DollSwingConfig.cs`, `DollSwingController.cs`, `DollThreadVisual.cs`, `PlayerInteractor.cs`) & `Assets/_Project/ScriptableObjects/` (`DefaultDollMovementConfig.asset`, `DefaultDollSwingConfig.asset`) — **`DEPRECATED`** superseded by `Assets/_Project/Seamkeep/Scripts/Player/` (`SK_SeamDoll` + `SeamDollController` + Phase 4B-3 clean-slate Spool Thread).
- `Assets/_Project/Scripts/Editor/` (`BedroomBlockoutSceneMenu.cs`, `BedroomLookDevAssetGenerator.cs`, `DevGreyboxSetupMenu.cs`, `PipelineSelfCheck.cs`, `BlenderFbxPrefabMenu.cs`, `BlenderModelImportPostprocessor.cs`, `BlenderPipelineRules.cs`) — **`DEPRECATED`** superseded by `Assets/_Project/Seamkeep/Scripts/Editor/`.

### Deprecated Legacy Scenes, Settings & Blender Generators
- `Assets/_Project/Scenes/` (`Dev_Greybox.unity`, `Dev_Greybox_NavMesh.asset`, `Bedroom_Blockout.unity`, `Bedroom_Blockout_NavMesh.asset`) & `Assets/_Project/Settings/Bedroom_PostProcessProfile.asset` — **`DEPRECATED`** frozen pre-`Seamkeep/` scenes.
- `Tools/Blender/` root scripts (`bedroom_layout.py`, `build_bedroom_blockout.py`, `build_player_doll.py`) — **`DEPRECATED`** superseded by `Tools/Blender/Seamkeep/`.
