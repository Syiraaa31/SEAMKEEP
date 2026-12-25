# AGENTS.md — SEAMKEEP Engineering & Creative Constitution

> **Project:** **SEAMKEEP** (`D:\FIRST 3D GAME`) — Cozy-Magical 3D Miniature Adventure (50–100+ Hour Indie Adventure, Phase 4 → Phase 10).
> **Engine Baseline:** Unity `6000.0.84f1` · URP `17.0.4` (Shader Graph `17.0.4`) · Input System `1.20.0` · AI Navigation `2.0.14` · Cinemachine `3.1.8` · Timeline `1.8.13` · Test Framework `1.6.0` · Blender `5.3.1` (`D:\SteamLibrary\steamapps\common\Blender\blender.exe`) · `unityMCP` `v10.3.0`.
> **Canonical Locked Checkpoints:** `2cb2685` (Phase 4A) · `1ea7889` (Phase 4B-1) · `281091c` (Governance) · `f4d8c1c` (Phase 4B-1.5) · `0e8dec9` / `ce4daf5` (Archived Procedural BedroomV4 Exploration) · **Phase 4R-1** (Prefab-Socket Architecture, Lean 3-Probe QA & Soft Semi-Realism LookDev).

---

## 1. Mandatory Session Boot Protocol (Run Before ANY Plan or Edit)

Before designing, coding, or modifying assets in **any** session, every agent MUST:
1. Read **`Docs/SEAMKEEP_MASTER_BIBLE.md`** (emotional soul, spoiler-free canon, 8 pillars, RTX 2050 budgets, 7 mega-project risk mitigations).
2. Read **`Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md`** (Global **"Soft Semi-Realism"** law — Pixar *Toy Story 4* / *Pikmin 4* / *It Takes Two*, URP Detail Normal maps, Master Materials, Warm Key vs Cool Shadow lighting, and `SK_SeamDoll` tactile cohesion).
3. Read **`Docs/SEAMKEEP_ROADMAP_TRACKER.md`** (confirm exact active sub-phase, deliverables, Cross-System links, and queued Visual Feel notes).
4. Run a quick `git status --short` check, and if the Unity Editor is open, run `read_console` via `unityMCP` (or `Tools/Python/unity_cmd.py`) to confirm a clean baseline before starting work.

---

## 2. Absolute Creative Red Lines & Hard Production Bans

### 2.1 Hard Pipeline Bans (Zero Exceptions)
- **BANNED — Python Procedural 3D Props:** NEVER generate 3D furniture, clothes, shoes, or room props via Python Blender scripts.
- **BANNED — Hardcoded C# Room Builders:** NEVER hardcode room layouts in C# `Builder.cs` scripts that wipe and re-place furniture via `Vector3` coordinates.
- **BANNED — Disconnected Asset Soup:** NEVER mix disconnected photoreal scans (e.g., antique Poly Haven scans) with stylized low-poly meshes and flat 2D procedural rugs.
- **BANNED — Premature Multi-Mood Lighting Sprawl:** NEVER build multi-mood lighting presets (Morning / Evening / Night / Rain) for a scene before **1 Master Lighting setup** (Golden-Bright Afternoon benchmark) is visually proven and approved.

### 2.2 New Production Laws (Professional Indie Workflow)
- **Art Direction — Soft Semi-Realism (Pixar *Toy Story 4* / *Pikmin 4* / *It Takes Two*):** Real physical PBR material response (tactile wood, woven cloth, matte plaster, satin painted toy wood) paired with soft rounded bevels, genuine **Warm Sunlit Key vs Cool Sky Shadow** contrast (zero flat ambient soup), subtle miniature Depth of Field, and **URP Detail Normal maps** (`Assets/_Project/Seamkeep/Art/Textures/DetailMaps/`) so surfaces stay rich and crisp at 14 cm doll scale (`1 UU = 10 cm`; `SK_SeamDoll = 1.40 UU`).
- **Art/Code Separation (Prefab + Semantic Socket Architecture):** All ERD and Roadmap gameplay hooks attach as lightweight modular **Socket Prefabs** (`Assets/_Project/Seamkeep/Prefabs/Sockets/`, inheriting `Seamkeep.World.SeamWorldSocketBase`) with permanent string `socketId` keys. Swapping, upgrading, or rearranging artist-made environment packs in Unity Scene View MUST NEVER break gameplay code or Save/Load IDs.
- **AI vs Human Ownership:**
  - **AI Owns:** C# systems, modular sockets, shaders & URP detail/master materials, lighting & post-processing profiles, physics/animation/IK bug fixes, technical QA probes, and clean Git checkpoints.
  - **Unified Human-Authored Art & Scene Composition:** Environment packs and spatial room composition use unified, artist-authored asset packs arranged cleanly in Unity Scene View (never script-generated room blobs).

### 2.3 Creative Soul Red Lines (Zero Drift Back to Legacy Prototypes)
- **ZERO Horror or Stealth-Monster Tropes:** SEAMKEEP is warm, cozy-magical, slow-paced, and deeply emotional. Never introduce jumpscares, stalking shadow entities, "noisy prop alerts scary monster" stealth loops, dark grimdark tones, or petty toy-jealousy plots. Danger is always stylized (the subtle cold *Grey Screen / Static* drain) and strictly on the player's terms.
- **Mandatory Dual Design Filter (Before Adding Any Side Feature or Mechanic):**
  1. **Cross-System Synergy Check (Anti-Filler Law):** Every side activity, minigame, or collectible MUST meaningfully feed into **at least 2 other core systems** (e.g., Workshop blueprints + Base comfort, or Partner bond + Sketchbook lore). Zero disposable filler.
  2. **Human Soul Check:** Must deliver genuine warmth, tactility, agency, wonder, chosen-family care, or quiet delight (*Duduk & Menikmati Suasana*).

---

## 3. Architecture, Workspace & Performance Laws

### 3.1 Workspace Isolation & File Safety
- **Active Production Zone:** Create and edit custom SEAMKEEP code and assets exclusively inside **`Assets/_Project/Seamkeep/`** (and companion tooling inside `Tools/Python/` or `Tools/Blender/Seamkeep/` strictly for character rigging/animation utilities — never procedural furniture).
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
- **Room Geometry & Lighting Caps:** `<= 350k` triangles per active room zone (`150k–350k` target for full rooms); **max `1` directional shadow-casting light + `<= 2` local shadow-casting lights** per active zone (use baked GI, Light Probes, and non-shadow bounce fills freely).
- **Texture & VRAM Caps:** **`1024px` max** for standard world PBR textures (hero exceptions only with Profiler VRAM headroom verified); keep active VRAM `<= 2.2 GB` via additive room streaming (max 2 rooms resident).
- **Scalability Laws (Phase 5 → Phase 10):**
  - *Phase 5+:* Split scripts into modular **Assembly Definitions (`asmdef`)** + decoupled event bus; author **Versioned JSON Save/Load** using **permanent string IDs** (`SeamWorldSocketBase.socketId`, never Unity instance IDs) with atomic `.tmp` → `.bak` backup rotation.
  - *Phase 6+:* All Modular Toy Workshop creations MUST use **`Single Root Controller + Socketed Modules`** (one root `Collider`/motor + collider-free visual/procedural Layer-2 child modules — **zero** chained multi-Rigidbody joints).
  - *Phase 7+:* Use **Object Pooling**, time-sliced resident AI (`0.25–0.5s` ticks, 0 GC), **additive room streaming**, and real-time in-engine `Timeline` + `Cinemachine 3` cutscenes (never bloated pre-rendered videos).

---

## 4. Autonomous MCP Verification & Governance Gate (Lean 3-Probe Gate — Non-Negotiable)

Before concluding or pausing at `[STOP-GATE]` on **any** gameplay, animation, physics, camera, shader/lookdev, or scene task, you MUST run our **3 lean, honest technical probes** via `unityMCP` (`SeamkeepMCPDiagnostics.cs`) and visually inspect real PlayMode renders (probes verify technical correctness; human-eye visual review judges art beauty — never inflate fake visual-score probes):

1. **Run the 3 Mandatory `SeamkeepMCPDiagnostics` Technical Probes** (native MCP tools or `Tools/Seamkeep/QA/*` menu items):
   - **`seamkeep_core_integrity_audit`:** Verifies `0` Console errors/warnings, `0` missing scripts, `0` missing/pink materials, strictly `1/1 Player_SeamDoll` (`0` leaked non-preview `HideAndDontSave` clones, `0` invalid or T-Pose-stuck Animators in Edit & Play Mode), `1/1` MainCamera & AudioListener & `CM_SeamkeepCamera`, and **valid non-empty unique permanent `socketId`s** across every `SeamWorldSocketBase` component in the scene.
   - **`seamkeep_locomotion_ik_audit`:** Live PlayMode regression check verifying Walk/Run/CrouchWalk/Push foot-slide (`<= 0.06 UU` Walk/Crouch/Push, `<= 0.09 UU` Run, zero pre-brace push drift), Push hand/head/chest contact (`<= 0.025 UU`), Crouch ceiling clearance, 4-limb `LedgeClimb` IK (`L140` & `L200` on `Gym_MovementTest.unity`), and `CinemachineDeoccluder` orbit clearance (`0` occluded angles / `0` near-plane clips).
   - **`seamkeep_perf_budget_audit`:** Verifies active triangle budget (`<= 350k` tris), texture max-size cap (`<= 1024px`), shadow-casting light cap (`<= 1` directional + `<= 2` local), `SeamkeepFrameRateConfig` `MatchMonitor` Hz-sync & `RigidbodyInterpolation.Interpolate` on pushable physics props, `0 B/frame` hot-path GC allocation sampling on core runtime scripts, and live PlayMode `>= 60 FPS` RTX 2050 floor.
2. **Console & Visual Gate:**
   - Run `read_console` and verify **`0` errors and `0` warnings**.
   - Visually inspect live PlayMode renders with `read_file` before reporting success.
3. **Autonomous Self-Correction Loop:**
   - If **any** probe hard-fails or visual inspection reveals defects or Console warnings, diagnose and fix the root cause autonomously (up to **3 attempts**) and re-verify until all gates pass — never hand a buggy build to the user.
4. **Governance & Roadmap Sync Gate:**
   - Before committing any sub-phase checkpoint, update the corresponding checkbox, commit hash, and Visual Feel notes in **`Docs/SEAMKEEP_ROADMAP_TRACKER.md`** AND verify zero creative or technical drift against **`Docs/SEAMKEEP_MASTER_BIBLE.md`**.

---

## 5. Legacy Quarantine Map — `DEPRECATED — DO NOT EXTEND OR REFERENCE`

The repository still retains early prototype files outside `Assets/_Project/Seamkeep/` for historical/compile safety. **Do NOT delete them without explicit approval, and NEVER extend, reference, copy architecture from, or resurrect them in SEAMKEEP:**

### Deprecated Documentation
- `Docs/ARCHITECTURE_LivingHouse.md` — **`DEPRECATED`** pre-SEAMKEEP v1 architecture doc. Superseded completely by `Docs/SEAMKEEP_MASTER_BIBLE.md` and `Docs/SEAMKEEP_ROADMAP_TRACKER.md`.

### Deprecated Horror/Stealth-Era & Pre-Seamkeep Scripts/Configs (`Assets/_Project/Scripts/` & `ScriptableObjects/`)
- `Assets/_Project/Scripts/AI/` (`ShadowEntityAI.cs`, `EntityAIConfig.cs`) & `Assets/_Project/ScriptableObjects/DefaultEntityAIConfig.asset` — **`DEPRECATED`** abandoned scary-entity stealth prototype.
- `Assets/_Project/Scripts/Systems/` (`NoiseSystem.cs`, `ChildSleepSystem.cs`, `ILightZone.cs`, `DebugHudOverlay.cs`, `RoomMoodController.cs`) — **`DEPRECATED`** legacy stealth/v1 systems.
- `Assets/_Project/Scripts/Interactions/` (`NoisyProp.cs`, `GrappleAnchor.cs`, `IInteractable.cs`, `LampSwitchInteractable.cs`) — **`DEPRECATED`** legacy pre-`Seamkeep/` interactions (`NoisyProp` is a retired horror-stealth concept).
- `Assets/_Project/Scripts/Player/` (`DollInputReader.cs`, `DollMotor.cs`, `DollMovementConfig.cs`, `DollProceduralAnimator.cs`, `DollSwingConfig.cs`, `DollSwingController.cs`, `DollThreadVisual.cs`, `PlayerInteractor.cs`) & `Assets/_Project/ScriptableObjects/` (`DefaultDollMovementConfig.asset`, `DefaultDollSwingConfig.asset`) — **`DEPRECATED`** superseded by `Assets/_Project/Seamkeep/Scripts/Player/` (`SK_SeamDoll` + `SeamDollController` + Phase 4B-3 clean-slate Spool Thread).
- `Assets/_Project/Scripts/Editor/` (`BedroomBlockoutSceneMenu.cs`, `BedroomLookDevAssetGenerator.cs`, `DevGreyboxSetupMenu.cs`, `PipelineSelfCheck.cs`, `BlenderFbxPrefabMenu.cs`, `BlenderModelImportPostprocessor.cs`, `BlenderPipelineRules.cs`) — **`DEPRECATED`** superseded by `Assets/_Project/Seamkeep/Scripts/Editor/`.

### Deprecated Legacy Scenes, Settings & Blender Generators
- `Assets/_Project/Scenes/` (`Dev_Greybox.unity`, `Dev_Greybox_NavMesh.asset`, `Bedroom_Blockout.unity`, `Bedroom_Blockout_NavMesh.asset`) & `Assets/_Project/Settings/Bedroom_PostProcessProfile.asset` — **`DEPRECATED`** frozen pre-`Seamkeep/` scenes.
- `Tools/Blender/` root scripts (`bedroom_layout.py`, `build_bedroom_blockout.py`, `build_player_doll.py`) — **`DEPRECATED`** superseded by `Tools/Blender/Seamkeep/` (character rigging only; procedural furniture generation is permanently banned).
