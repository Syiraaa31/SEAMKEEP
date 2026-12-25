# SEAMKEEP — Master Design, Lore & Engineering Bible

> **Canonical Source of Truth (Locked Unified Canon — Phase 4R-2.5 → Phase 10)**
> Every developer, designer, and AI agent working on `D:\FIRST 3D GAME` MUST align every scene, script, asset, shader, audio cue, and mechanic with this bible. **SEAMKEEP** is a warm, cozy-magical, slow-paced, deeply emotional **50–100+ hour indie 3D miniature adventure** built across focused, playable milestones. It is **never** a horror game, **never** a stealth-monster prototype, and **never** padded with repetitive fetch quests.

---

## 1. Identity, Premise, Canon Characters & Emotional Spine

### 1.1 Title & Etymology
- **Official Title:** **SEAMKEEP**
  - **Seam** — the hand-stitched threads that mend frayed plush, repair broken mechanisms, and join separate lives back into one family.
  - **Keep** — both the secret miniature sanctuary we build inside the ajar bed drawer (*`"MARKAS RAHASIA"`*) and expand across Syira's home, **and** a quiet promise to *keep* childhood warmth from fading into static.

### 1.2 Genre & Scale Law
- **Genre:** Cozy-Magical 3D Miniature Adventure · Semi-Open-House Exploration · 4-Slot Modular Toy Workshop · Freeform Base Building · Autonomous Toy Community & 14 cm POV Field Squad Rally · Emotional Chapter-Driven Story.
- **Target Playtime:** **50–100+ hours** of interwoven exploration, meaningful toy rescues, modular crafting, freeform base nurturing, and heartfelt story chapters — zero filler.
- **World Scale (10× Toy Scale Law):** `1 Unity unit (UU) = 10 cm` real-world (`10×` miniature proportion). Every wooden drawer track, duvet fold, woven rug stripe, craft scissor, and sunlit dust mote is authored so the player genuinely feels **14 cm tall (`1.40 UU`)** inside a beloved childhood home.

### 1.3 Locked Lore Canon: Syira, the Hero Doll, Bulu & *Grey Screen / Static*
Toys in this world do **not** wake up in stores or factories. Life enters cloth, wood, tin, and plush only when the sincere imagination, bedtime whispers, and care of a child — **Syira** — stitch a warm golden spark into their seams.

- **Syira (~7–10-Year-Old Boy):**
  Syira is a bright, imaginative boy (~7–10 years old) balancing his *cool* cosmic dreams with tender childhood sweetness inside his warm honey-oak & slate-blue bedroom (*Cosmic Kids Bedroom*, `40 × 40 × 28 UU` at `10×` scale):
  - *Cool cosmic side:* glowing astronaut, rocket, and ringed-planet wall art, rocket-doodle wardrobe panels, space-constellation duvet and pillows, craft scissors and marker cups on his shelving, and a secret hideout tucked inside an ajar wooden under-bed drawer (**`"MARKAS RAHASIA"`**).
  - *Sweet everyday side:* a giant well-loved blue bunny plush sitting faithfully beside his bed, mustard star and space-dot floor cushions scattered by the woven striped center rug, a yellow duckling lamp, and bedtime storybooks stacked on high shelves.
- **You (`SK_SeamDoll`, `1.40 UU` / 14 cm Handmade Cloth Doll):**
  Syira's very first handmade linen-and-denim cloth doll wearing a terracotta knit beanie with cream pom-pom, trailing knit scarf, glossy button eyes, and a turned wooden thread spool strapped to your back (`SpoolSocket`). Whenever Syira is away at school or resting, his room awakens into a towering, honey-gold miniature kingdom.
- **Bulu (`toy.bulu` — `Plush_BlueBunny`, Mentor & Heart of `"MARKAS RAHASIA"`):**
  The giant blue bunny plush beside Syira's bed is officially canonized as **Bulu** — Syira's oldest bedtime guardian toy. When Chapter 1 begins, Bulu sits gentle, breathing softly, blinking drowsily, and leaning with quiet warmth toward `SK_SeamDoll`, though a frayed seam keeps him sluggish (`isBroken = true`). Stitching Bulu's loose seam in Phase `4B-3` awakens him as the emotional mentor, storyteller, and anchor of the under-drawer **`"MARKAS RAHASIA"`** community.
- **The Antagonist — *Grey Screen / Static* (Emotional Desaturation, ZERO Horror!):**
  As Syira grows busier and the cold hypnotic pull of modern glowing screens (*Grey Screen*) distracts his evenings, forgotten corners of the house begin losing their saturated color, tactile warmth, and memory. This creeping chill crystallizes into ***Grey Screen / Static*** — stylized frost-grey static constructs and desaturated zones that numb dormant toys and threaten to sever the warm spark connecting Syira to his childhood companions.
  - **Strict Tone Law:** *Grey Screen / Static* is poetic, melancholy, and stylized — **never** jumpscares, **never** stalking horror monsters, and **never** petty toy-jealousy plots. Safe sanctuaries (`"MARKAS RAHASIA"`, calm perches, Workshop benches) remain peaceful until the player chooses to push back the Static.

### 1.4 Five-Act Narrative & Chapter-Driven Atmosphere Arc
Lighting and house atmosphere evolve **organically through Story Chapters** (retiring arbitrary `F5–F8` manual weather toggles and random daily prop shuffling), escalating emotionally toward Act V:

| Act / Chapter Tier | Setting Focus | Emotional, Gameplay & Atmosphere Arc |
|---|---|---|
| **Act I — The First Spark** | **Zone 1: Kamar Syira (Bedroom Vertical Slice)** | Warm Honey-Gold Late Afternoon sunlight pouring through the bedroom window. Mastering agile 14 cm locomotion, discovering the ajar-drawer **`"MARKAS RAHASIA"`** hideout, stitching **Bulu**'s frayed seam, rescuing the first broken bedroom toy, founding your Freeform Base, and crafting your first 4-slot companion at the desk Workshop. |
| **Act II — A Widening House & Fading Corners** | **Zone 2: Lorong & Tangga (Hallway & Stairs)** | Crisp daylight mixed with the first unsettling patches of pale *Grey Screen / Static* frost beyond the bedroom door (`bedroom.exit.south_door`). True interdependence with 4-slot Workshop toys unlocks vertical stair climbs and supply routes. |
| **Act III — Gathering the Forgotten Family** | **Zone 3: Ruang Keluarga & Zone 4: Balkon / Teras** | Overcast rain murmurs and cool twilight creeping closer as Syira spends longer hours captivated by screens downstairs. Every rescued broken toy (`1 broken toy = 1 unique story problem = 1 new bond & roster member`) moves into your living base and expands your Field Squad Rally capabilities. |
| **Act IV — The Memory Attic & The Coldest Hour** | **Zone 5: Loteng Kenangan (`bedroom.exit.air_vent`)** | Deep indigo night and dusty skylight beams among childhood keepsake boxes. Uncovering the oldest memories of how Syira made `SK_SeamDoll` and Bulu while *Grey Screen / Static* presses toward the bedroom heart. |
| **Act V — The Final Stitch** | **Bedroom-to-House Convergence** | Epic **14 cm POV Field Squad Rally**! Blowing rally whistle commands (`Follow`, `Charge`, `Defend`, `Repair`) right alongside Bulu, every healed toy resident, and your custom 4-slot Workshop squad in a cathartic bedroom-to-house defense + real-time `Timeline` cinematic finale that stitches golden warmth and living color back across Syira's home. |
| **Post-Game — Endless Toybox** | **All 5 House Zones Open** | Restored honey-gold warmth across all 5 interconnected zones: unlimited 4-slot Workshop tinkering, expanded Freeform Base building across hideout and rug, complete Memory Sketchbook, and peaceful Quiet Moments. |

---

## 2. The Eight Core Design Pillars (Focused, Deep, Zero Bloat)

### 2.1 Pillar A — Semi-Open House Exploration (Bedroom Mastered First → 5 Zones)
We master **Zone 1 — Kamar Syira (`Seamkeep_Bedroom.unity`, `40 × 40 × 28 UU`)** to complete vertical-slice perfection first, while preserving clean `SeamZoneExitSocket` portals for seamless additive streaming across all 5 house zones:
1. **Zone 1 — Kamar Syira (Bedroom Hub):** Honey-oak plank floors, space-constellation bed (`Bed_Mattress`, `Bed_Duvet`), hollow ajar-drawer **`"MARKAS RAHASIA"`** sanctuary tucked inside `Bed_FrameMain` (lit by a warm amber hideout glow, with the ajar drawer rim forming a natural `~1.6–1.9 UU` climb step up onto the bed!), **Bulu** (`Plush_BlueBunny`) standing watch beside the bed, woven striped center rug (`bedroom.rally.center_rug`), sunlit window & swaying ombre linen curtain, wooden kids desk/bench (`bedroom.workshop.desk`), open shelving tower with books/scissors/duck lamp/markers, rocket-doodle wardrobe, South Door hallway portal (`bedroom.exit.south_door`), and high wardrobe Air Vent attic portal (`bedroom.exit.air_vent`).
2. **Zone 2 — Lorong & Tangga (Hallway & Stairs):** Towering wooden stair risers, banister catwalks, and forward outpost linking upstairs and downstairs.
3. **Zone 3 — Ruang Keluarga (Living Room):** Deep sofa-cushion canyons (requiring lantern-bearing toys), coffee-table plazas, and the source of the downstairs *Grey Screen* chill.
4. **Zone 4 — Balkon / Teras (Semi-Outdoor Balcony):** Fresh breeze, giant terracotta plant pots, and rain-washed miniature vistas.
5. **Zone 5 — Loteng Kenangan (Memory Attic):** Angled skylight sunbeams, childhood memory boxes, and dormant heirloom toys.

### 2.2 Pillar B — Tactile 14 cm Movement & Focused Back-Spool Thread (`SpoolSocket`)
- **Grounded, Alive 14 cm Locomotion:** Zero-drift centered Cinemachine 3 orbit camera, responsive walk/run/brake, smooth stair stepping, under-furniture crouch, physical box pushing (`0.0000 UU` foot slip & hand penetration), natural forward-knee 4-limb `LedgeClimb` IK, camera-driven `SeamDollHeadLook`, button-eye blinks, and spring-driven scarf/pom-pom secondary motion.
- **Focused Spool Thread Verbs (Strictly Sewing & Craft — Zero Spider-Man Swinging!):**
  The wooden spool on `SK_SeamDoll`'s back (`SpoolSocket`) is dedicated strictly to tactile needle-and-thread craft:
  1. **Hand-Stitching (`SeamStitchSocket`):** Sewing **Bulu**'s frayed plush seam, mending torn fabric shortcuts/curtain hems, and reviving downed companions.
  2. **Light Thread Pull:** Tugging lightweight latches, drawer loops, paperbridges, and loose household scraps within reach.
  3. **Toy Repair:** Stitching restored parts onto broken toys during story rescues and mid-rally field repairs.

### 2.3 Pillar C — 4-Slot Modular Toy Workshop (`Core`, `Chassis`, `Locomotion`, `Utility`) + Practical Tools
Players gather household scraps (wooden buttons, pen springs, bottle caps, fridge magnets, cardboard, paperclips, AA/button batteries, toy wheels, colored thread) and craft both **practical doll tools** and **custom 4-slot autonomous toy companions** at `bedroom.workshop.desk`:

| Canonical Slot (`SeamToyBlueprintData`) | Field Key | Example Household Parts | Mechanical & AI Role |
|---|---|---|---|
| **1. Core** | `corePartId` | Wind-Up Spring, Button Battery, Music-Box Heart, Sunbeam Marble | Energy pool, autonomous routine temperament, voice chime |
| **2. Chassis** | `chassisPartId` | Cardboard Box Hull, Wooden Block Frame, Tin Teacup Shell, Felt Bolster | Durability, carry capacity, deterministic root collider bounds, module sockets |
| **3. Locomotion** | `locomotionPartId` | Toy Wheels, Mechanical Spider-IK Legs, Folded Glider Wings | Speed, step/slope traversal, Layer-2 procedural C# locomotion animation |
| **4. Utility** | `utilityPartId` | Cargo Basket, Fridge Magnet, Warm Micro-Lamp, Pen-Spring Launcher, Bottle-Cap Shield | Co-op world capability (`HaulScrap`, magnet pull, dark-crevice light) & Field Squad Rally role |

- **Non-Negotiable Physics Contract (`Single Root Controller + Socketed Modules`):** Every crafted toy spawns as **one single root `GameObject`** (`SeamToyAgent` + single root `Collider` + `NavMeshAgent`) with 4 **collider-free visual/procedural child modules** — **zero** chained multi-Rigidbody joints.

### 2.4 Pillar D — Freeform Base Building (`SeamBaseBuildZone`)
Starting inside the cozy amber-lit **Ajar-Drawer `"MARKAS RAHASIA"` Hideout** (`bedroom.livingbase.underbed`) and expanding naturally out onto the **Center Striped Bedroom Rug** (`bedroom.rally.center_rug`):
- **True Freeform Surface Placement:** Players freely position and smoothly rotate (`rotY`) handcrafted miniature furniture, button lanterns, sponge beds, scrap storage bins, repair stations, and warm decor anywhere on valid floor surfaces inside designated `SeamBaseBuildZone` volumes (validated with zero-GC footprint overlap checks + runtime `NavMeshObstacle` carving so autonomous toys path cleanly around every placed item!).
- **Meaningful Cozy Progression:** Growing base warmth, beds, and crafting stations shelters more rescued toys and raises squad readiness for deeper chapters against *Grey Screen / Static*.

### 2.5 Pillar E — Broken Toys (*Mainan Rusak*), True Interdependence & Anti-Repetition Law
- **Strict Broken-Toy Law:** **`1 broken/lost toy = 1 unique story problem = 1 new bond, traversal/base ability, and permanent roster recruitment (`SeamToyRosterEntry`)`**. Zero generic "collect 10 gears" fetch quests!
- **Living Redemption:** Once mended, every rescued toy moves permanently into your `"MARKAS RAHASIA"` Living Base, converses with **Bulu**, helps haul scraps or tend stations, and answers your whistle during Field Squad Rallies.
- **True Interdependence (*Hukum Saling Bergantung*):** A 14 cm cloth doll is nimble and stitches seams, while heavy lifting, bulk scrap hauling, dark-canyon illumination, and holding back Static surges require your toy companions.

### 2.6 Pillar F — Autonomous Living Toy AI & Slow-Paced Humanity
- **Autonomous Daily Toy Routines (`SeamToyAgent`, `0 B/frame GC`):** Recruited and Workshop-crafted toys are never lifeless turrets or menu icons. Inside the base and bedroom they live autonomous routines (`Idle`, `Rest` on sponge beds, `Wander`, `HaulScrap`, `WorkStation`, `ChatWithBulu`, `Guard`) driven by time-sliced NavMesh ticks.
- **Quiet Moments (*Duduk & Menikmati Suasana* — `SeamQuietPerchSocket`):** Sitting inside the warm `"MARKAS RAHASIA"` hideout nook (`bedroom.quiet.fort_corner`) or perched high on the sunlit window sill (`bedroom.quiet.window_sill`) fades out all HUD chrome, eases the camera back, swells gentle acoustic/music-box notes, and invites nearby companions to rest beside you.

### 2.7 Pillar G — Cross-System Synergy (The Anti-Filler Law)
Every side story, collectible, or quiet discovery **MUST meaningfully feed into at least 2 core systems** (for example: mending a broken toy unlocks a new Field Squad Rally specialist *and* adds a living resident with unique base interactions; discovering a Quiet Moment perch records a Memory Sketchbook illustration *and* deepens companion trust). Disconnected arcade distractions (wheeled racing minigames, aerial swing time-trials) are permanently excluded so every hour deepens Syira's home and your toy family.

### 2.8 Pillar H — 14 cm POV Field Squad Rally & Real-Time In-Engine Cutscenes
- **Field Squad Rally (Direct 14 cm Doll-Scale Leadership — Zero Top-Down RTS!):**
  When *Grey Screen / Static* frost seeps into a room — culminating in Act V (*The Final Stitch*) — you never leave `SK_SeamDoll`'s intimate 14 cm perspective. From the ground right beside your toys, you blow tactile rally commands (`SeamRallyCommand`: **`Follow`**, **`Charge`**, **`Defend`**, **`Repair`**, **`Dismiss`** via `SeamSquadRallyEvent`). Autonomous toys dynamically snap out of home routines into responsive squad formations around you (`RallyFollow`, `RallyCharge`, `RallyDefend`, `Repair`) while you fight, dodge, and hand-stitch damaged friends right in the heart of the diorama!
- **Real-Time In-Engine Cutscenes (`Timeline 1.8.13` + `Cinemachine 3.1.8`):** All awakenings (starting with **Bulu**), broken-toy reunions, and Act V's finale render live in-engine so your custom 4-slot creations and freeform base builds appear inside every cinematic moment.

---

## 3. Canonical ERD Data Schema (`SeamSaveData v2`)

All persistent state lives in `Assets/_Project/Seamkeep/Scripts/Core/Save/SeamSaveData.cs` (`CurrentSchemaVersion = 2`, with automatic lossless `v1 -> v2` migration and atomic `.tmp -> .bak -> .json` writes):

| `SeamSaveData v2` Field / Entity | Permanent Key Pattern | Persistence Role |
|---|---|---|
| `activeHouseZoneId` | `zone.<slug>` (`zone.bedroom`) | Current streamed room zone |
| `storyChapterIndex` & `discoveredStoryBeats` | `chapter.1..5`, `beat.<zone>.<id>` | Drives narrative progression & chapter atmosphere transitions |
| `completedWorldFlags` | `<zone>.<kind>.<id>` (`bedroom.stitch.fort_flap`) | Permanent world stitches, unlocked portals, completed sidequests |
| `discoveredQuietPerches` | `<zone>.quiet.<id>` | Discovered *Duduk & Menikmati Suasana* perches & Sketchbook links |
| `scrapInventory` (`SeamScrapEntry`) | `scrap.<category>.<id>` | Collected household parts for 4-slot Workshop & Freeform Base |
| `toyBlueprints` (`SeamToyBlueprintData`) | `toy.custom.<id>` | **4-Slot aligned:** `corePartId`, `chassisPartId`, `locomotionPartId`, `utilityPartId` + custom name, thread color, sticker (`v1` `powerPartId`/`toolPartId` auto-migrated!) |
| `placedBaseItems` (`SeamPlacedBaseItemData`) | `baseitem.<guid_or_slug>` | **Freeform Base Building:** `instanceId`, `propDefId`, `zoneId`, `posX/Y/Z`, `rotY`, `scale` |
| `toyRoster` (`SeamToyRosterEntry`) | `toy.<id>` (`toy.bulu`) | **Toy Collector & Broken Toys:** `toyId`, `displayName`, `archetype`, `homeZoneId`, `assignedRole`, `isBroken`, `isRestored`, `trustLevel` |
| `settings` (`SeamPlayerSettingsData`) | Singleton player prefs | `MatchMonitor` 144 Hz+ mode, `SoftGaussian` far-only DoF, audio volumes |

---

## 4. Visual Craft, Audio Direction & Hard RTX 2050 Technical Budgets

### 4.1 Visual Bar — Warm Honey-Gold Soft Semi-Realism & High-Craft Blender Law
Every visual decision obeys **[SEAMKEEP_VISUAL_STYLE_GUIDE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md)**:
- **Warm Honey-Gold Late Afternoon Master Lighting:** Rich honey-gold key sunlight (`#FFCA7A`, raking `~22°–25°` through the real window) contrasted against cool sky-indigo shadows (`#7889A6`, `ambientIntensity ~0.50` — zero washed-out overpowered fill lights!), paired with a cozy non-shadow amber hideout light (`#FFB454`) glowing warmly inside the Ajar-Drawer **`"MARKAS RAHASIA"`**.
- **Razor-Sharp Toy & Room Readability:** Ultra-subtle far-only Depth of Field (`gSharp >= 38f`, `gSpan >= 75f`, `gMaxRad <= 0.30f`) keeps `SK_SeamDoll`, **Bulu**, the bed, striped rug, and desk 100% crisp while softening only the farthest corners.
- **High-Craft Custom Blender Asset Law:** Any custom story/craft 3D asset authored in Blender `5.3.1` MUST use Subdivision Surface, weighted bevels, Cloth/Displace folds, and multi-layer procedural PBR node baking (`<= 1024px` Albedo/Normal/Roughness/AO) matching *Cosmic Kids Bedroom* — zero raw untextured primitives!

### 4.2 Audio Soul
- **Surface-Matched Tactile Foley (`SeamSurfaceTag` + `SeamDollFoleyAudio`):** Crisp honey-oak footsteps, soft woven rug thuds, hollow drawer wood clacks, gentle plush rustles, and taut embroidery-thread plucks.
- **Tender Acoustic & Music-Box Score:** Warm acoustic guitar, felt piano, and celesta motifs — zero harsh horror stingers.

### 4.3 Hard RTX 2050 (4 GB VRAM, 60 FPS Floor / Dynamic 144 Hz+ Sync) Budgets

| Domain | Hard Cap | Enforcement |
|---|---|---|
| **Frame Rate & Hz-Sync** | **`>= 60 FPS` worst-case floor** on RTX 2050 4 GB; dynamic **`MatchMonitor` 144 Hz+ sync** | `SeamkeepFrameRateConfig` + `seamkeep_perf_budget_audit` |
| **Active Scene Geometry** | **`<= 350k` triangles** per active zone (`150k–350k` full room target) | `seamkeep_perf_budget_audit` |
| **Shadow-Casting Lights** | **Max `1` Directional + `<= 2` Local** (`Seamkeep_Bedroom`: `1 dir + 0 local`) | `seamkeep_perf_budget_audit` |
| **Textures & VRAM** | **`<= 1024px`** world PBR textures; **`<= 2.2 GB`** active VRAM | `seamkeep_perf_budget_audit` |
| **Hot-Path Memory / GC** | **`0 B/frame` GC** (`0` steady-state Gen0 collections) across `Update`/`FixedUpdate`/`LateUpdate`/`OnAnimatorIK` | `seamkeep_perf_budget_audit` |

---

## 5. The 7 Mega-Project Risks & Locked Architectural Mitigations

| # | Mega-Project Risk | Locked SEAMKEEP Mitigation |
|---|---|---|
| **1** | **Exploding Crafted-Toy Physics** | **`Single Root Controller + Socketed Modules`** (`SeamToyAgent` + 1 root collider + 4 collider-free visual modules). |
| **2** | **Cascading Code Regressions** | Strict **5-Assembly (`asmdef`)** one-way dependency graph + zero-boxing `SeamEventBus` + mandatory **3-Probe MCP Gate** on Bedroom & Gym. |
| **3** | **Save Corruption or Schema Drift** | **`SeamSaveData v2`** with permanent human-readable string IDs, lossless `v1 -> v2` migration, and atomic `.tmp -> .bak -> .json` rotation verified on every probe run. |
| **4** | **FPS Drops in Busy Bases & Rallies** | `0 B/frame GC` hot paths, time-sliced `SeamToyAgent` routines (`0.25–0.5s`), `Unity.AI.Navigation` NavMesh + runtime carving, and object pooling. |
| **5** | **Visual Mismatch Across Assets** | Unified artist room packs + `Seamkeep/TactileEnvironment`, `PlushCloth`, `SoftCurtainWind` URP 17 shaders + High-Craft Custom Blender Asset Law. |
| **6** | **Shallow Feature Bloat** | Purged Thread Swinging, Racing, Top-Down RTS, and `F5–F8` sprawl; enforced **Cross-System Synergy (`>= 2` systems)** and **`1 broken toy = 1 unique story`**. |
| **7** | **Multi-Session Drift** | Clean, verified Git checkpoints pushed on `master` at every `[STOP-GATE]` with live PlayMode render inspection. |
