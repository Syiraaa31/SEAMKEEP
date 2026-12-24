> [!CAUTION]
> **DEPRECATED — DO NOT EXTEND OR REFERENCE**
> This is an outdated pre-SEAMKEEP v1 draft (retired "Bedroom Doll Game" working title, outdated room list `Kitchen_Pantry`/`Study_AtticNook`, cramped `40 × 50 × 29 UU` bedroom, 3 moods missing `Rain`, outdated roadmap order, and references to legacy horror/stealth-era scripts like `NoiseSystem` and `Dev_Greybox.unity`).
>
> **Use the canonical living documents instead:**
> - [SEAMKEEP_MASTER_BIBLE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_MASTER_BIBLE.md)
> - [SEAMKEEP_ROADMAP_TRACKER.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_ROADMAP_TRACKER.md)
> - [AGENTS.md](file:///d:/FIRST%203D%20GAME/AGENTS.md)

# Living House Architecture Bible — Bedroom Doll Game (Phase 4 → Phase 10)

> **Document Purpose**: Permanent, spoiler-free engineering & technical design reference for the **Bedroom Doll Game** (working title). All future sprints (Phase 4B through Phase 10) build directly onto these interfaces, budgets, and data contracts so systems compose cleanly without rewrites or regressions.

---

## 1. Core Game Identity & Creative Pillars

| Pillar | Specification |
|---|---|
| **Genre & Tone** | Cozy-magical 3D miniature open-world adventure — warm, tactile, hopeful, and handcrafted. |
| **Protagonist** | A handmade cloth doll devoted to their owner **Syira** — nimble, expressive, resourceful, and armed with a back-mounted wooden thread spool for traversal, crafting, and tactical guidance. |
| **World Scale** | **10× real-world scale** (`1 Unity unit = 10 cm` real-world). The player doll stands **1.40 UU** tall (`0.85 UU` crouched); a bedroom spans `40 × 50 × 29 UU`. |
| **Visual Benchmark** | **Tactile Handcrafted Miniature Diorama**: beveled forms, readable woven fabrics, honey-oak & walnut woods, warm practical lamps, atmospheric sunbeams & dust motes, soft crevice SSAO, and gentle far-only diorama Depth of Field. Never stiff greybox plastic; never heavy noisy photorealism. |
| **Core Emotional Loop** | Explore Syira's giant everyday house → rescue, recruit & build modular toy companions → cooperate across vertical/scale obstacles → nurture cozy under-bed & room outposts → complete meaningful daily helper tasks and heartwarming side stories. |
| **Target Baseline** | Unity `6000.0.84f1` (URP `17.0.4`, Input System `1.20.0`, AI Navigation `2.0.14`, Cinemachine `3.1.8`, Timeline `1.8.13`), locked **60 FPS** on **RTX 2050 (4 GB VRAM)** PC. |

---

## 2. Interconnected 5-Room House & Additive Scene Streaming

The full house is authored as **one persistent core scene** plus **5 modular room scenes** joined by physical miniature passageways (under-door gaps, air vents, baseboard mouse-holes, stair banisters, and shelf bridges).

### 2.1 Scene Topology
1. **`Persistent_Core.unity`** (Always loaded):
   - `GameRoot` (SaveManager, TimeOfDay / `RoomMoodController`, QuestDirector, SquadManager, AudioManager, UI Canvas/HUD).
   - `Player_Doll` + `Main Camera` + `CinemachineBrain` + Global Post-Process `Volume`.
   - `EventBus` / centralized ScriptableObject channels (`NoiseSystem`, `LightZoneRegistry`, `WorldStateRegistry`).
2. **5 Interconnected Room Scenes** (Additive streaming — max **2 rooms** active in memory simultaneously: `CurrentRoom` + `AdjacentPreloadRoom`):
   - `Room_01_Bedroom` — Syira's bedroom & primary **Under-Bed Home Hub** (vertical furniture parkour, sunbeam desk, curtain-rod grapple highway).
   - `Room_02_Hallway_Stairs` — Central spine connecting all rooms (high banister swings, coat-rack verticality, floorboards & rug runners).
   - `Room_03_LivingRoom` — Broad open vista (sofa canyon, bookshelf cliff, sunlit bay window, coffee-table workshop outpost).
   - `Room_04_Kitchen_Pantry` — High-elevation counters, warm tile acoustics, appliance-top traversal, spice-rack puzzle routes.
   - `Room_05_Study_AtticNook` — Syira's craft corner & cozy reading nook (rich crafting materials, blueprint discoveries, skylight vistas).

### 2.2 Streaming Contract (Phase 5+)
- **Package Plan**: Adopt `com.unity.addressables` in Phase 5 for async room scene & heavy art-pack loading (`Addressables.LoadSceneAsync(key, LoadSceneMode.Additive)`), keeping peak VRAM well under 2.5 GB.
- **Boundary Portals (`RoomPortalTrigger`)**:
  - Every doorway/vent has a lightweight **Inner Trigger** (commits active room + lighting mood profile) and an **Outer Preload Trigger** (async-loads neighbor room while player approaches; unloads non-adjacent rooms once distance > threshold).
  - Each room scene owns its own pre-baked `NavMeshData` asset and `RoomDescriptorSO` (stable `RoomId`, default lighting overrides, spawn anchors, local `Volume` overrides).
  - **Occlusion**: Closed doors/vents use lightweight portal shutter meshes during async handoff if a fast grapple swing outruns streaming; normal traversal transitions are seamless with zero loading screens.

---

## 3. Modular Toy Workshop (4-Slot Socket Architecture)

Custom crafted toys must feel endlessly creative **without** ever suffering multi-Rigidbody joint explosions, tunneling, or physics jitter.

### 3.1 Single Root Controller + Socketed Visual/Stat Modules
Every assembled toy spawns as **one single root `GameObject`** carrying:
- **1** `ModularToyController` (owns state machine, `NavMeshAgent` / kinematic movement, stats aggregator, energy/durability, and `IToySquadMember`).
- **1** root `CapsuleCollider` / `CharacterController` (or single root `Rigidbody` when physically thrown) sized dynamically from the chosen Chassis bounds. **Child module meshes NEVER carry independent `Rigidbody` components.**
- **4 Deterministic Sockets** driven purely by `ToyBlueprintSO` / runtime `ToyBuildConfig`:

| Slot | Role | Examples | Mechanical Contribution |
|---|---|---|---|
| **1. Core** | Personality, AI behavior & energy source | Wind-Up Spring, Button Battery, Sunbeam Crystal, Music-Box Heart | Energy capacity, squad behavior archetype (Helper / Scout / Lifter / Guardian), audio chime |
| **2. Chassis** | Body silhouette, anchor sockets & durability | Wooden Block Frame, Tin Teacup Hull, Felt Plush Body, Spool Tower | Carrying capacity, weight class, collider profile, visual attachment points |
| **3. Locomotion** | Movement capability & terrain access | Button Wheels, Spring Hopper Legs, Spool Treads, Paper-Glider Wings | Speed, climb/jump reach, quietness (noise profile), gap crossing |
| **4. Utility** | Active cooperative tool triggered by player or AI | Magnet Claw, Mini Lantern, Thread Winch, Acoustic Bell, Duster Brush | Unlocks world interactions (`ICapabilityTarget`: HeavyLift, HighReach, DarkReveal, Tidy, Distract) |

### 3.2 Stat Aggregation & Validation
- Each part is a `ToyPartSO` with a stable string `PartId`, prefab visual mesh (`Collider`-free), normalized stat modifiers, capability tags (`ToyCapabilityFlags`), and socket offset transform.
- Assembling a toy computes deterministic aggregate stats via pure C# struct math (`ToyComputedStats`), instantiates the 4 visual child meshes under the Chassis's named socket transforms (`Socket_Core`, `Socket_Locomotion`, `Socket_Utility`), and updates the single root collider & `NavMeshAgent` radius/height once on build — **0 joint solvers, 0 physics explosions**.

---

## 4. Living Base Building & Toy AI Residents

### 4.1 Under-Bed Hub & Room Outposts
- **Primary Hub**: Beneath `ENV_Bed` (`1.25 UU` ceiling clearance — cozy hidden sanctuary safe from big-world foot traffic), expanding later to mini outposts in other rooms (e.g., under the sofa, inside a bottom pantry crate).
- **Placement System (`BasePlacementGrid` / `OutpostSocket`)**:
  - Uses lightweight world-space snapped footprints + clearance volume checks (`Physics.OverlapBoxNonAlloc`) rather than brittle physics placement.
  - Placeable structures (`BaseModuleSO` with stable `ModuleId`): Workbench, Thread Loom, Toy Bed/Pillow Nook, Lantern Post, Storage Crate, Comfort Decor (rugs, fairy lights, teacup tables).
  - Building structures unlocks passive benefits (faster craft unlocks, toy morale/energy recovery, fast-travel thread ziplines between discovered outposts).

### 4.2 Living Toy AI Residents
- Recruited and crafted toys live in the hub when not actively deployed in the player's squad.
- Driven by a lightweight **Utility Slot Scheduler (`ToyResidentDirector`)** updating at staggered intervals (`0.5s` tick, 0 GC allocations):
  - **Rest / Recharge** (napping on cushions, winding springs).
  - **Tinker / Craft Assist** (working at the Workbench or Thread Loom).
  - **Socialize / Play** (reacting to Syira's room mood, gathering around warm lamps at night, waving when the player doll walks past).
  - **House Chores** (tidying miniature scraps, tending fairy lights).
- All resident movement shares the existing `NavMesh` and strictly reuses pooled paths/buffers so `6–10` active toys stay under `0.8 ms` CPU total.

---

## 5. True Interdependence & Non-Repetitive Gameplay Loop

### 5.1 True Interdependence (No Solo-Everything Power Creep)
The player cloth doll is agile, expressive, and the **heart & tactician** of the team (climbing, thread-swinging, fitting tight gaps, spotting clues, directing companions), **not** an omnipotent superhero:
- **Weight & Leverage**: Heavy buttons, fallen books, or jammed drawers require a high-torque **Chassis + Lifter** companion or two toys pulling in tandem with the player's thread winch.
- **Illumination & Warmth**: Dark nooks behind furniture need a **Mini-Lantern** companion or practical lamp switching (`ILightZone`).
- **Simultaneous Triggers**: Two-point mechanisms (holding a latch while threading a latch pin) require positioning a squad member via Commander's Thread View.
- **Terrain Synergy**: A bouncy plush or wooden-block toy can act as a living stepping-stone / springboard for the doll, while the doll swings overhead to drop thread bridges for wheeled toys.

### 5.2 Non-Repetitive Daily Helper, Side Quests & Free-Play Director
- **Zero Radiant Grind**: Every task is authored around **tangible physical changes in Syira's house** — finding a lost keepsake, straightening a miniature corner of her desk, repairing a favorite toy, preparing a cozy surprise before evening.
- **State-Driven World Memory**: Completing a helper task leaves persistent visual proof in the room (a mended ribbon, a tidy stack, a new wall drawing, a newly lit fairy-light strand) recorded in `WorldStateFlags`.
- **Three Interwoven Play Modes** (always player-paced, zero fail-state timers):
  1. **Daily Helper Moments**: Small, bespoke room-aware opportunities tied to Morning / Golden Hour / Night moods.
  2. **Companion Side Quests**: Multi-step handcrafted arcs that introduce new toy personalities, unlock new `ToyPartSO` blueprints, and deepen the living house.
  3. **Free-Play Sandbox**: Grapple-swinging across rooms, experimenting with Modular Toy Workshop builds, decorating under-bed outposts, and staging cozy photo moments across the 3 lighting moods.

---

## 6. Commander's Thread View (Tactical Squad + Grapple Action)

Holding or toggling **Commander's Thread View** (e.g., `[Tab]` / `[Q]` / Left Bumper in Phase 6+) smoothly transitions between agile third-person action and tactical orchestration:

| Aspect | Action Mode | Commander's Thread View |
|---|---|---|
| **Time Scale** | `1.0×` real-time | Smooth damp to `0.20×` tactical slow-mo (`Time.timeScale` + scaled `fixedDeltaTime`, unscaled UI/camera damping) |
| **Camera** | Cinemachine 3 `OrbitalFollow` behind doll | Elevated Cinemachine tactical blend framing the doll, active squad toys, nearby `GrappleAnchor`s, and `ICapabilityTarget`s |
| **Visual Language** | Clean HUD, subtle grapple reticle | Glowing golden thread arcs linking the doll's back spool to squad members, valid grapple anchors, and interactive objectives |
| **Controls** | Move, Jump, Crouch, `[RMB]` Swing, `[E]` Interact | Click/select squad toy → assign Move / Hold / Use Utility / Follow / Regroup command; releasing immediately snaps back into mid-air grapple action |

All tactical overlays use pooled `LineRenderer` / instanced indicator meshes — zero per-frame allocations.

---

## 7. In-Engine Cutscenes (`Timeline` + `Cinemachine 3.1.8`)

- **Verified Installed Packages**: `com.unity.timeline` (`1.8.13`) and `com.unity.cinemachine` (`3.1.8`).
- **Cutscene Architecture (`CutsceneDirector`)**:
  - Every story beat is a self-contained `PlayableAsset` (`TimelineAsset`) referencing virtual `CinemachineCamera` shots, `SignalReceiver` cues (mood shifts, doll emotes, UI caption beats), and animation tracks.
  - **Control Handoff**: On cutscene start, `DollInputReader` suspends locomotion input cleanly (`DollMotor.SetEncounterFrozen(true)` or dedicated `InputLockStack`), cameras blend smoothly via `CinemachineBrain` default ease-in-out curves, and gameplay resumes seamlessly from the doll's exact pose.
  - **Spoiler-Free Tooling**: Story text lives in data tables (`DialogueSequenceSO`) referenced by stable string IDs — never hardcoded in gameplay scripts or architectural docs.

---

## 8. Versioned JSON Save System (Stable String IDs)

### 8.1 Core Principles
- **Never serialize Unity instance IDs, scene build indices, or volatile array indices.** Every saveable entity uses a deterministic, human-readable **Stable String ID** (e.g., `room.bedroom`, `lamp.bedroom.desk`, `toy.custom.001`, `part.chassis.woodblock`, `quest.desk_ribbon`).
- **Versioned Envelope**:
  ```json
  {
    "schemaVersion": 1,
    "savedUtc": "2026-12-24T05:30:00Z",
    "activeRoomId": "room.bedroom",
    "activeMood": "Morning",
    "player": { "position": [-9.5, 7.52, 20.0], "yaw": 145.0 },
    "unlockedPartIds": ["part.core.spring", "part.chassis.spool"],
    "craftedToys": [],
    "basePlacements": [],
    "roomInteractableStates": {},
    "worldFlags": {}
  }
  ```
- **Atomic Safe Writes**: Write to `<slot>.json.tmp` → flush → rotate previous valid save to `<slot>.json.bak` → atomic replace `<slot>.json`. Corrupted primary files auto-recover from `.bak`.
- **Forward Migration Pipeline**: Sequential `ISaveMigrator` steps (`v1 → v2 → v3`) run before deserialization populates live managers via `ISaveParticipant` (`CaptureState` / `RestoreState`).

---

## 9. Strict 60 FPS Performance & Quality Budgets (RTX 2050 4 GB VRAM)

| Category | Hard Budget / Standard | Verification Method |
|---|---|---|
| **Frame Rate** | Locked **60 FPS** (`<= 16.6 ms` frame time; target `< 11 ms` GPU, `< 6 ms` CPU) | Unity Profiler + `PipelineSelfCheck` automated assertions |
| **VRAM Ceiling** | `<= 2.2 GB` active (leaving generous headroom on 4 GB GPU) | Mipmaps + BC7/DXT compression, <= 2 rooms streamed |
| **Realtime Shadow-Casting Lights** | **`<= 4` active simultaneously** (1 Directional Sun/Moon + up to 3 practical Point/Spot lamps) | Automated `PipelineSelfCheck` assertion across all moods |
| **URP Batching & Rendering** | **SRP Batcher ON**, Forward+, HDR + HDR Color Grading (LUT 32), **SMAA High**, Downsampled **SSAO** (`DepthNormals`) | Automated `PipelineSelfCheck` URP audit |
| **Post-Processing** | Single Global `Volume` (`ACES` Tonemapping, soft Bloom, warm Color Adjustments, soft Vignette, subtle far-only Gaussian DoF `Start >= 28`) | Verified on `Bedroom_PostProcessProfile.asset` & cameras |
| **GC Allocations** | **0 B/frame** in `Update`, `FixedUpdate`, and `LateUpdate` across all gameplay, animation, mood, and AI scripts | Non-alloc physics (`OverlapSphereNonAlloc`, `RaycastNonAlloc`), cached delegates/strings, `MaterialPropertyBlock` |
| **Geometry Budgets** | Hero Doll: `2,500–6,000` tris; Room Furniture: `500–3,500` tris; Props: `< 500` tris; Convex hulls `< 255` tris | `Tools/Blender/blender_qa_helper.py` JSON audit |
| **Texture Budgets** | Tileable Room PBR sets: `512×512` (Albedo + NormalMap + Smoothness), Trilinear + Aniso `8`; Hero Character maps: `512–1024`; VFX/Sky: `512` | Enforced via `BedroomLookDevAssetGenerator` `TextureImporter` |
| **Zero-Bug Asset Rules** | Never text-edit `.meta`, `.unity`, `.prefab`, or `.inputactions`; all asset/scene/URP mutations via Unity Editor C# APIs (`AssetDatabase` / `SerializedObject`). `Dev_Greybox.unity` stays untouched. | Enforced by Editor pipeline tools & `PipelineSelfCheck` |

---

## 10. Master Roadmap (Phase 4 → Phase 10)

| Phase | Milestone | Key Deliverables |
|---|---|---|
| **4A** *(Current)* | **Golden Visual Benchmark & Hero Doll** | Architecture Bible, stylized articulated `CHAR_PlayerDoll` + `DollProceduralAnimator`, procedural PBR texture suite, URP HDR/SSAO/Post-Processing, 3-Mood `RoomMoodController`, cozy Bedroom showcase & 5-shot automated QA |
| **4B** | **Tactile Game Feel & Cozy Audio Pass** | Footstep/cloth/grapple/lamp Foley & ambient room soundscape, collectible feedback, grapple targeting polish, cozy micro-interactions |
| **5** | **Living Base Hub & Modular Toy Workshop** | Under-bed base placement grid, `ToyPartSO` catalog, 4-slot Single-Root Workshop UI & assembler, first 2 companion archetypes |
| **6** | **Commander's Thread View & Interdependence Puzzles** | Slow-mo tactical squad mode, capability-tag world interactions, toy resident hub schedules |
| **7** | **Multi-Room Streaming & Versioned Save System** | Add `com.unity.addressables`, `Persistent_Core` + Hallway/Living Room streaming portals, atomic JSON Save/Load with Stable String IDs |
| **8** | **House Expansion, Daily Helper & Side Quests** | Kitchen & Study rooms, bespoke Daily Helper director, companion side-quest arcs |
| **9** | **In-Engine Cutscenes & Narrative Polish** | Timeline + Cinemachine 3 story sequences, full UI/UX polish, accessibility & control remapping |
| **10** | **Optimization, QA Hardening & Release Candidate** | PlayMode automated test suite (`com.unity.test-framework`), RTX 2050 60 FPS soak profiling, build & packaging |
