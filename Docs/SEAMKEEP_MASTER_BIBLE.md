# SEAMKEEP — Master Design, Lore & Engineering Bible

> **Canonical Source of Truth (Living Document — Phase 4 → Phase 10)**
> Every developer, designer, and AI agent working on `D:\FIRST 3D GAME` MUST align every scene, script, asset, audio cue, and mechanic with this bible. **SEAMKEEP** is a grand, cozy-magical, slow-paced, deeply emotional **50–100+ hour indie 3D adventure** built across dozens to hundreds of focused milestones. It is **not** a horror game, **not** a stealth-monster prototype, and **not** a disposable 15-minute tech demo.

---

## 1. Identity, Premise & Emotional Soul (Zero Horror!)

### 1.1 Title & Etymology
- **Official Title:** **SEAMKEEP**
  - **Seam** — the stitched threads that join separate, frayed, or broken pieces back into one whole.
  - **Keep** — both the cozy shelter/fortress we build together beneath the bed and across the house, **and** a quiet promise to *keep* what matters most from fading away.
- **Historical Working Titles (Retired, Noted for Continuity):** *Loomkin*, *Stitchward*, *Mendhome*, and the earliest prototype working name *Bedroom Doll Game*. All active folders, scripts, menus, and docs standardize on **SEAMKEEP**.

### 1.2 Genre & Scale Definition
- **Genre:** Cozy-Magical 3D Adventure · Semi-Open-House Exploration · Modular Toy Crafting & Living Base · Tactical Diorama Squad · Deeply Emotional Slow-Paced Story.
- **Target Playtime:** **50–100+ hours** of organically interwoven exploration, crafting, base nurturing, companionship, side stories, and main narrative—with zero artificial filler or padding.
- **World Scale (10× Toy Scale Law):** `1 Unity unit (UU) = 10 cm` real-world (`10×` miniature proportion). Every doorknob, bookstack, teacup, sofa canyon, and sunlit dust mote is authored so the player feels genuinely **14 cm tall (`1.40 UU`)** inside a beloved lived-in home.

### 1.3 Core Premise & Owner Canon (Spoiler-Free)
Toys in this world do **not** wake up on factory assembly lines. Fresh from a workshop or store shelf, they are simply cloth, wood, button, and tin. Life enters a toy only when the sincere affection, care, and imagination of a child—**Syira**—leaves a warm spark stitched into its seams.

- **Who Is Syira? (Locked Canon — ~7–10-Year-Old Boy):** Syira is a young boy (~7–10 years old) who tries hard to act *cool*, yet remains undeniably sweet and kid-like:
  - *Cool side:* retro space, mecha, and dinosaur posters taped slightly crooked to the wall, a favorite cap and kicked-off sneakers, a hand-lettered corrugated cardboard ***"MARKAS RAHASIA"*** fort sign, and a ***"BARANG KEREN"*** scrap tray where he hoards household parts for building robots.
  - *Cute side:* a faded star-and-cloud patchwork blanket, a battered bolster pillow, crooked glow-in-the-dark ceiling/wall stickers, colorful crayon height marks along the doorframe (`6 thn`, `7 thn`, `8 thn`), and an innocent pencil doodle sketchbook.

You play as **Syira's very first handmade cloth doll** (`SK_SeamDoll`, 14 cm / `1.40 UU` tall), wearing a wooden thread spool strapped to your back (`SpoolSocket`). Whenever Syira is busy with school, sleeping peacefully, or away from the room, his home awakens into a sunlit, towering miniature kingdom. Rooms become valleys and skylines; furniture becomes cliffs and catwalks; forgotten household scraps become treasures waiting to be mended into purpose.

### 1.4 Emotional North Star & Creative Red Lines
- **Core Emotional Pillars:** Warmth, repair, belonging, tender memory, quiet wonder, tactile craft, and **chosen family**.
- **What SEAMKEEP Is NEVER Allowed to Become:**
  - **Zero Horror or Cheap Tension:** No jumpscares, no stalking shadow monsters, no "make a noise and get caught by a scary entity" loops, no dark/edgy grimdark aesthetics.
  - **Zero Toy Jealousy Tropes:** Toys do not betray, resent, or sabotage each other out of petty rivalry; friction comes from damage, fear of being forgotten, loneliness, and the cold creeping drain affecting the house—healed through empathy, teamwork, and repair.
  - **Danger Strictly on the Player's Terms:** Safe zones (the Under-Bed Living Base, calm perches, sunlit exploration routes, Workshop crafting) remain genuinely peaceful and unpressured. Players always choose when to relax, decorate, explore, or step forward to lead their squad against larger threats.

### 1.5 Narrative Arc & Thematic Structure (Spoiler-Safe Internal Framing)
Story beats unfold slowly through environmental craft, gentle character gestures, expressive sound blips, Memory Sketchbook pages, and **real-time in-engine cutscenes**—never walls of dry exposition.

| Act | Setting Focus | Emotional & Gameplay Arc |
|---|---|---|
| **Act I — The First Spark** | **Kamar Syira (Bedroom Hub)** | Pure wonder at 10× scale. Mastering agile cloth-doll locomotion, bookstack climbs, and back-spool thread-work. Quietly helping Syira's everyday life, awakening the first dormant/frozen toys, and founding the cozy **Under-Bed Living Base**. |
| **Act II — A Widening House & The First Cracks** | **Lorong & Tangga (Hallway & Stairs)** | Stepping beyond the bedroom threshold reveals separated, frayed, and forgotten toys across the house. Subtle, unsettlingly quiet signs appear: warmth and saturated color are slowly leaching out of corners of the home, leaving faint frosted desaturation (internal thematic codename: the ***Grey Screen* / *Static* drain**—kept emotionally resonant and poetic, never cartoonish evil). The **Modular Toy Workshop** and cooperative crafting become essential. |
| **Act III — Gathering the Family** | **Ruang Keluarga (Living Room) & Balkon / Teras** | Challenges outgrow what a single 14 cm cloth doll can solve. Recruiting distinct companions, mending their broken parts, evolving partners with real household items, and building specialized Workshop squads become the heart of protecting shared memories across Syira's home. |
| **Act IV — The Memory Attic & The Coldest Hour** | **Loteng Kenangan (Memory Attic)** | Ascending into dusty sunbeam shafts and stacked childhood cardboard vaults reveals the oldest echoes of Syira's growing up, deepest revelations about the fading warmth, genuine leadership tests in Commander's Thread View, and heartfelt emotional stakes and sacrifices. |
| **Act V — The Final Stitch & A Promise Kept** | **House-Wide Convergence** | Every mended toy, evolved partner, custom Workshop creation, and awakened heirloom reinforcement from the Attic unites in an unforgettable playable tactical + real-time in-engine cinematic climax that stitches warmth, color, and living memory back through the house. |
| **Post-Game — Endless Toybox** | **All 5 Zones Seamlessly Open** | Seamless continuation after the ending credits with zero lockouts: all 5 interconnected zones open, unlimited Modular Workshop experimentation, advanced optional tactical challenges, Living Base perfection, Sketchbook completion, and peaceful free-play. |

---

## 2. Core Design Pillars & Player Verbs (50–100+ Hour Target)

Every feature in SEAMKEEP belongs to one or more of the eight interlocking pillars below. Each pillar is designed to feel tactile, human, and mutually reinforcing.

### 2.1 Pillar A — Semi-Open World Exploration (5 Interconnected 10× Zones)
The entire house is a seamless vertical and horizontal playground stitched together through plausible miniature passages: under-door clearances, wall air-vents, baseboard gaps, curtain-rod skyways, banister slides, and laundry chutes. Rooms stream dynamically in the background—**never** jarring empty loading corridors.

1. **Zone 1 — Kamar Syira (Bedroom Hub)**
   - The warm, lived-in emotional anchor (`58 × 52 × 28 UU` release-quality boy's bedroom diorama).
   - Landmarks: Syira's boy-scale study & robot-tinkering desk with lamp beacon & *"BARANG KEREN"* scrap tray, cavernous **Under-Bed Living Base** sanctuary fronted by his crooked *"MARKAS RAHASIA"* cardboard fort sign, classic City Road-Map play rug (doubling as Phase 8's race track & Phase 9's tactical map), sunlit curtain rails & living Ghibli-inspired outside-window vista, floating wall-shelf skyways, stacked books, crayon doorframe height marks, and unlockable passages leading onward.
2. **Zone 2 — Lorong & Tangga (Hallway & Stairs)**
   - Vertical mountain-pass feel: cliff-like wooden stair risers, sweeping banister thread-rails, towering hallway storage cabinets, umbrella-stand coves, and the first **Supply-Route Outpost** linking upstairs and downstairs.
3. **Zone 3 — Ruang Keluarga (Living Room)**
   - Sweeping open diorama vista: vast sofa-cushion treasure canyons (dark interior crevices requiring light-bearing toys), broad coffee-table plazas, towering TV/bookcase cliffs, and a thick woven rug plain with deep fabric valleys.
4. **Zone 4 — Balkon / Teras Semi-Outdoor (Balcony & Terrace)**
   - Genuine fresh air and atmospheric drama: wind gusts swaying leaves, dramatic golden-hour shafts and real rainstorms, a giant potted-plant mini-forest, high clothesline zip-routes, and **weather-driven secrets** (puddles reflecting clues, rain-activated drainage passages, sun-warmed resin latches).
5. **Zone 5 — Loteng Kenangan (Memory Attic)**
   - Cathedral-like dusty sanctuary lit by angled volumetric skylight beams, towering cardboard memory vaults labeled with childhood doodles, halted heirloom toys frozen mid-pose, and the emotional culmination of Syira's history.

### 2.2 Pillar B — Tactile Movement & Unified Spool Thread System (`SpoolSocket`)
Movement must feel joyful even when the player has zero objectives—like running fingers across real fabric and carved wood.
- **Agile 14 cm Locomotion:** Zero-drift centered third-person camera, snappy walk/jog/run, weighted bookstack climbs, silky ledge mantling (`LedgeClimb`), tight under-furniture crouch tunnels, and grounded physical push/pull with exact hand-surface IK and zero foot sliding.
- **Dual-Use Spool Thread (Anchored to `SpoolSocket` on the doll's back):**
  - **1. Thread Swing & Line-Glide:** Free physics-assisted pendulum swinging across open rooms using curtain rods, lamp arms, corkboard pins, brass hooks, and clothespins; high-speed zipping and gliding along taut thread lines the player strings across heights.
  - **2. Seam-Stitching & Tether:** Tactilely sewing torn fabric bridges back together, stitching frayed companions and broken clockwork mechanisms, fastening improvised pulley contraptions, and tethering lightweight household props.
  - **Identity Rule:** Every visual, sound, and UI cue MUST read as **sewing, woven yarn, needlework, and wooden spool tension**—never a sci-fi laser grapple or superhero web-shooter.

### 2.3 Pillar C — Modular Toy Workshop (4-Slot Free-Function Crafting)
Players gather real household scraps across all 5 zones—plastic toy wheels, ballpoint pen springs, fridge magnets, bottle caps, wooden buttons, paperclips, corrugated cardboard, salvaged AA/button batteries, colored thread spools, fabric patches, and vinyl stickers—and assemble functioning custom toy companions at the Workshop bench.

#### The 4-Slot Architecture
| Slot | Responsibility | Example Household Parts | Mechanical Impact |
|---|---|---|---|
| **1. Core** | Heart, power & AI temperament | Wind-Up Spring, Button Battery, Music-Box Heart, Sunbeam Marble | Energy pool, command personality (Hauler / Scout / Guardian / Tinker), harmonic voice blip |
| **2. Chassis** | Frame, silhouette & load capacity | Cardboard Box Hull, Wooden Block Frame, Tin Teacup Shell, Felt Bolster | Scrap cargo slots, durability/weight class, root collider bounds, child socket offsets |
| **3. Locomotion** | Movement style & terrain access | **Wheels** (fast flat/ramp), **Mechanical Legs / Spider-IK** (steep climbs & uneven rugs), **Wings / Gliders** (gap crossing & high scouts) | Top speed, slope/step clearance, procedural Layer-2 C# animation rig, noise/agility profile |
| **4. Utility** | Active cooperative tool | **Cargo Carrier** (bulk scrap transport), **Magnet** (pulls paperclips/metal latches), **Lamp/Light** (illuminates dark sofa canyons & warms cold zones), **Launcher** (pen-spring projectile/switch trigger), **Shield** (bottle-cap barrier) | Registers world-interaction capability flags (`ICapabilityTarget`) & tactical combat role |

#### Material Micro-Physics & Personalization
- **Tactile Material Interactions:** Fridge magnets physically attract nearby metal paperclips, nuts, and buttons; pen springs physically compress and launch higher hops; salvaged batteries genuinely power warm micro-LEDs in dark sofa crevices and Base string lamps.
- **Personal Ownership:** Every crafted toy can be personalized with colored thread wraps, patchwork fabric swatches, Syira's stickers, felt-marker doodles, and a **custom player-chosen name**—turning mechanical contraptions into cherished members of the household.

#### Strict Engineering Contract — `Single Root Controller + Socketed Modules`
- **NEVER** assemble crafted toys from multiple chained Unity `Rigidbody` + `ConfigurableJoint` hierarchies (which inevitably jitter, tunnel, or explode when players mix bizarre parts).
- Every crafted toy spawns as **one single authoritative root `GameObject`** owning:
  1. One `ModularToyController` (state machine, stats aggregator, `NavMeshAgent` / kinematic physics motor, capability bitmask).
  2. One root `Collider` (sized deterministically from the `Chassis` part bounds).
  3. Four **collider-free visual/procedural child modules** mounted to deterministic sockets (`Socket_Core`, `Socket_Locomotion`, `Socket_Utility`, plus Chassis cosmetics).
- Locomotion modules drive clean **Layer-2 procedural C# animations** (wheel spin + spring-damped suspension bob; analytical multi-leg Spider-IK step solver; velocity-banked paper glider wings) while registering capability flags into the root controller. Hundreds of creative combinations remain 100% physically stable at 60 FPS.

### 2.4 Pillar D — Living Base Building (Under-Bed Fortress & Room Outposts)
The cavernous space beneath Syira's bed begins as bare floorboards and stray dust bunnies—and grows through player creativity into a glowing, bustling miniature village, later echoed by forward supply outposts in the Hallway, Living Room, Balcony, and Attic.
- **Free-Form Cozy Construction:** Snap-assisted placement (using non-alloc footprint clearance checks) for corrugated cardboard flooring, the Sewing & Toy Workshop bench, sorted scrap-parts bins, sponge & quilt mini-beds, glowing button/fairy-string lamps, patchwork privacy curtains, miniature play corners, and outpost zipline anchors.
- **Emergent Toy Community:** Recruited partners and custom Workshop builds genuinely **live** inside the Base when not deployed in your active squad:
  - Sleeping curled on sponges when tired or when rain patters outside.
  - Chatting in expressive posture gestures, head tilts, and soft musical blips.
  - Playing mini-games together, sorting newly hauled scrap bins, and prepping tools while you explore.
  - Gathering around with curious animations and delighted chimes whenever you bring home a wild new Workshop creation.
- **Natural Anti-Speedrun Progression:** Raising Base warmth, shelter comfort, lighting, and workbench stations organically unlocks higher Workshop crafting tiers and stronger squad readiness needed for colder, deeper zones—meaningful cozy stewardship instead of arbitrary XP grind walls.

### 2.5 Pillar E — True Interdependence (*Hukum Saling Bergantung*)
SEAMKEEP deliberately rejects the "solo overpowered action hero" fantasy:
- **What the 14 cm Cloth Doll Excels At:** Nimble vertical parkour, tight crawlspaces, free Thread Swinging, Seam-Stitching repairs, Workshop assembly, and tactical vision.
- **What the Doll Cannot Do Alone:** You are lightweight cloth with a modest backpack; you cannot budge heavy hardcover barriers, haul heaps of scrap across rooms alone, pierce deep pitch-black sofa canyons, hold distant weighted switches simultaneously, or weather major encounters unaided.
- **Why Companions Matter Emotionally & Mechanically:** You genuinely rely on heavy-chassis lifters, cargo haulers, lantern-bearers, winged scouts, and shield-guardians—while they rely on your agility to lower thread bridges, stitch their damaged seams, and guide them home.

### 2.6 Pillar F — Slow-Paced Humanity & Living World Systems
- **Living House Ecology (4 Dynamic Moods):** Seamless transitions across **Morning** (crisp angled sunbeams, lively dust motes), **Evening** (amber golden-hour warmth, long shadows), **Night** (deep cozy indigo with glowing practical lamps & button lanterns), and **Rain** (soft window streaks, cool diffuse light, cozy rain-on-glass audio, outdoor puddles). Subtle day-to-day touches in Syira's room (a moved sketchbook, a freshly placed mug, rearranged pencils) quietly communicate that a real person lives and breathes in this home.
- **Quiet Moments (*Duduk & Menikmati Suasana*):** Handcrafted calm perches—the rainy bedroom window sill, the high bookstack overlook, the warm lamp corner under the bed, a terracotta pot rim on the balcony—where choosing to **Sit** softly eases the camera back, swells gentle acoustic/music-box notes, and invites nearby toy companions to sit beside you kicking their feet or swaying quietly. No timers, no pop-up checklists, just presence.
- **Persistent World Weaving:** Every fabric bridge you stitch, taut zip-thread you string, button lantern you hang, and room outpost you build remains permanently visible in the world—gradually transforming a disconnected, cooling house into a luminous stitched kingdom.
- **Tactile Environmental Storytelling:** Pencil doodles on desk edges, forgotten cinema tickets and family photos wedged deep between sofa cushions, corkboard sticky notes, and hand-labeled attic boxes tell Syira's story through physical discovery rather than text dumps.

### 2.7 Pillar G — Side-Play, Daily Help & Cross-System Synergy (Anti-Filler Law)
- **Non-Repetitive Daily Help for Syira:** Bespoke physical and chain-reaction puzzles that gently help Syira's real-world day—rigging a thread pulley + hauler squad to retrieve a dropped keepsake from behind the dresser, orchestrating Rube-Goldberg desk tidy setups, or calming flickering lights so his room stays peaceful at night.
- **Joyful Free-Play & Minigames:**
  - *Wheeled-Toy Race Tracks* routed through rooms using custom Workshop builds.
  - *Aerial Thread-Swing Time Trials* weaving through curtain rods and lamp arms.
  - *Full-House Hide-and-Seek* with mischievous awakened toys.
  - *Cozy Music Sessions* tapping rhythms on household instruments (teacups, ruler springs, music boxes, tin lids).
  - *Memory Sketchbook* scenic viewpoints & hand-drawn collectibles, plus a *Photo Diorama Mode*.
  - *Damaged-Toy Micro-Stories*—intimate, self-contained side arcs where finding a lost piece and mending a forgotten toy changes how it behaves in your Base forever.
- **Toy Partner Evolution:** Completing heartfelt bond quests visually and mechanically evolves key companions using tangible household items (a crimped bottle-cap shield, a coiled pen-spring launcher, a brass button lantern), unlocking both world traversal shortcuts and new tactical abilities.
- **THE ANTI-FILLER LAW (Cross-System Synergy Rule):** Every single side activity, minigame, or collectible **MUST meaningfully feed into at least 2 other core systems** (for example: winning a wheeled race unlocks a rare Workshop Locomotion blueprint *and* raises Base comfort with a trophy pennant; completing a music session unlocks a Sketchbook memory *and* advances a companion's bond evolution). **Zero disposable checklist filler is ever permitted.**

### 2.8 Pillar H — Commander's Thread View, Tactical Squad & In-Engine Cutscenes
- **Commander's Thread View:** At the press of a button, the camera smoothly glides upward into a **slow-motion diorama commander view** hovering over the room (`0.20×` tactical time scale with unscaled smooth camera control). Glowing golden thread arcs connect your back spool to your squad (recruited partners + custom Workshop creations), letting you assign clear **Attack / Hold / Flank / Guard / Use Utility** orders to individual toys or formations.
- **Seamless Swing-Back Into Action:** Release Commander's Thread View and immediately **swing straight back down into 14 cm cloth-doll POV**—fighting alongside your creations, dodging sweeping hazards, stitching fallen companions back onto their feet mid-battle, and springing stitched environmental traps.
- **Real-Time In-Engine Cutscenes:** All emotional milestones—toy awakenings, partner evolutions, Attic heirloom reinforcements, and the Act V climax—are authored using Unity `Timeline` (`1.8.13`) + `Cinemachine` (`3.1.8`) directly inside the live rendered scene. This keeps final disk size lean, guarantees visual unity (your customized toys and woven room threads appear inside the cutscenes!), and avoids bloated pre-rendered video files.

### 2.9 Canonical ERD Data Entities & Persistent World Systems (Phase 5+ Blueprint)
Every runtime progression, save-file, and ecology system introduced in Phase 5 through Phase 10 maps cleanly to these permanent-string-ID data entities (design spec locked here; C# implementation begins in Phase 5):

| Entity / System | Permanent Key Pattern | Data Scope & Gameplay Role |
|---|---|---|
| **`HouseZone`** | `zone.<slug>` (e.g., `zone.bedroom_syira`) | Streaming scene metadata, physical room bounds, mood/lighting override presets, NavMesh asset handle, and unlocked passage portal states across all 5 house zones. |
| **`ScrapCatalogItem`** | `scrap.<category>.<id>` | Kid-found household parts (pen springs, fridge magnets, bottle caps, wooden buttons, paperclips, cardboard, batteries, toy wheels, thread spools) storing Workshop slot compatibility, weight/backpack cost, and material micro-physics traits. |
| **`QuietMomentPerch`** | `perch.<zone>.<id>` | Handcrafted sit spots (rainy window sill, bookstack overlook, cozy under-bed corner, balcony terracotta rim) defining gentle camera pullback vectors, acoustic/music-box audio stems, and nearby partner sit-alongside reactions. |
| **`DailyHouseEvent`** | `event.daily.<id>` | Syira's living daily room shifts (moved comic/sketchbook, freshly kicked sneakers, new scrap drops, night-lamp toggles, and daily helper puzzle hooks) so the home feels genuinely inhabited by a 7–10yo boy. |
| **`AudioSurfaceProfile`** | `audio.surface.<kind>` | Tactile Foley profile mapping `SeamSurfaceTag` materials (`Wood`, `Rug`, `Cardboard`, `Cloth`, `Paper`, `Ceramic`, `Metal`) to footstep/land/scrape clip pools, pitch jitter, and speed-scaled attenuation curves. |
| **Persistent World Weaving** | `weave.<zone>.<id>` | Permanent player-stitched fabric bridges, taut zip-threads, hung button lanterns, and room supply outposts serialized via permanent string IDs so every stitched shortcut endures across sessions and cutscenes. |
| **Emergent Toy Community** | `resident.<toy_id>` | Time-sliced (`0.25–0.5s`, 0 GC) Under-Bed Base & Outpost AI schedule controller governing sleeping on sponges during rain/night, gesture-blip chatter, play-corner routines, scrap bin sorting, and delighted curiosity reactions to newly crafted Workshop toys. |
| **Workshop Cosmetic Customization** | `cosmetic.<toy_id>` | Per-toy visual ownership metadata persisting applied Syira stickers, colored thread wraps, patchwork fabric swatches, felt-marker doodles, and player-chosen custom toy names across Base, Squad, and Timeline cutscenes. |

---

## 3. Visual Craft, Design References, Audio Direction & RTX 2050 Budgets

### 3.1 Visual Bar — "Cozy Tactile Semi-Realism" & Handcrafted Diorama (0% AI Slop)
> **Mandatory Technical Spec:** Every room, prop, Workshop part, character, UI element, and cutscene MUST strictly follow **[SEAMKEEP_VISUAL_STYLE_GUIDE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md)** (Canonical PBR Calibration Table, Eye-Comfort Soft-Shadow & Post-FX ranges, Cohesive Color Grammar, and Hero-to-World Style Cohesion).
- **Design Reference Anchors (Emulated in SEAMKEEP's Own Voice):**
  - ***Toy Story* (Andy's Room):** Mature warm primary palette—faded brick red, denim blue, mustard, sage, warm cream, and walnut—with zero neon eye-burn.
  - ***Unpacking*:** "Just-used human imperfection"—one sneaker kicked sideways, a hoodie slung over a chair, an open comic face-down on the rug, and posters taped slightly crooked.
  - ***It Takes Two*:** Organic parkour emerging naturally from human room logic—a cracked-open drawer, a trailing star-cloud quilt, a leaning wooden ruler—never artificial floating stairs.
  - ***Studio Ghibli*:** Living outside-window vista—warm neighboring rooftops, layered sky gradients, swaying tree branch silhouettes, and gentle rain streaks on glass.
  - ***Chibi-Robo! / Pikmin 4*:** Tactile physical mass, soft bevels everywhere, crisp roughness contrast across wood/cloth/ceramic/cardboard, and grounded contact AO anchoring objects heavily to surfaces.
- **Tactile Material Truth & Lighting Depth:** Celebrate real-world micro-materials at 10× scale using genuine handcrafted CC0 PBR models and custom kid-room graphics (zero script-blob cubes/spheres for organic props). Depth and weight come primarily from **SSAO + Baked Mixed GI + Light Probes + Reflection Probe + gentle rim lighting**, paired with an optional ultra-subtle toggleable camera motion blur (`enableSubtleMotionBlur`, intensity `0.06–0.12`, Low/Medium).
- **Lived-In Asymmetric Composition:** Rooms must never look like sterile rectangular boxes or grid-aligned furniture stores. Tilt stacks of books naturally, angle rugs slightly, cluster cozy clutter with clear sightlines, and build multi-layered verticality (floor → under-bed → chair/desk → high shelf/curtain skyway).
- **Cross-Room Cohesion:** All 5 zones share one curated master color grammar, lighting exposure curve, and CC0 PBR shader baseline so moving from Bedroom to Hallway to Balcony to Attic feels like one continuous, handcrafted home.
- **Hero Character Expressiveness:** `SK_SeamDoll` and key awakened companions carry unmistakable craft silhouettes enhanced by procedural life (`SeamDollSoulFX` squash-blink, damped spring scarf & pom-pom lag, Foot-Plant IK, Push Hand Surface IK, subtle head look-at, and gesture blips).

### 3.2 Audio Identity (Warm, Tactile, Non-Horror)
- **Material-Aware Foley:** Every footstep, landing, push scrape, and toy movement triggers surface-matched tactile Foley—soft oak clacks, muffled rug thuds, hollow cardboard taps, crisp metallic button snaps, taut thread zips, wooden spool clicks, and gentle cloth rustles.
- **Environmental Soundscapes:** Soft room tone evolving with the 4 lighting moods—morning birdsong outside glass, golden-hour breeze, quiet clock ticking at night, gentle rain pattering on windowpanes and balcony leaves.
- **Musical Soul:** Tender acoustic guitar, felt piano, wooden marimba, and celesta/music-box leitmotifs that swell gently during Quiet Moments, awakenings, and Attic discoveries. **Never** use harsh horror stingers or jarring industrial drones.

### 3.3 Hard Performance & Resource Budgets (RTX 2050 4 GB Floor — 60 FPS Min, Dynamic 144 Hz+ Display Sync)

| Budget Domain | Hard Target / Cap | Enforcement & Engineering Practice |
|---|---|---|
| **Frame Rate & Display Sync** | **Minimum 60 FPS floor** on RTX 2050 4 GB (`<= 16.6 ms` worst-case); **dynamic monitor-matched target up to 144 Hz+** (e.g., 144 Hz panel → 144 FPS) | `SeamkeepFrameRateConfig` (`MatchMonitor` default: `vSyncCount = 1`, `targetFrameRate = -1`) + frame-rate-independent `dt` math + `RigidbodyInterpolation.Interpolate` on physics props; verified via `seamkeep_scene_readiness_audit` (`>= 60 FPS` post-warmup) |
| **Scene Geometry** | **`150k–350k` triangles** per active room zone | Clean Blender bevels, LODs on hero clutter, convex collision hulls `< 255` tris |
| **Shadow-Casting Lights** | **Max `1` Directional + `2–3` Local shadow-casting lights** per active zone | Use baked/non-shadow warm bounce fill lights liberally for cozy glow without shadow-atlas thrash |
| **Texture Resolution** | **`1024px` max** for standard world PBR textures (Albedo/Normal/Mask) | Selective hero exceptions allowed *only* if Profiler confirms VRAM headroom on 4 GB GPU |
| **VRAM Ceiling** | **`<= 2.2 GB` active VRAM** (BC7/DXT + mipmaps, max 2 rooms resident) | Additive room streaming + async unload of non-adjacent zones |
| **Runtime GC Allocation** | **`0 B/frame` GC** in `Update`, `FixedUpdate`, and `LateUpdate` | Non-alloc physics queries (`RaycastNonAlloc`, `OverlapBoxNonAlloc`), cached delegates, `MaterialPropertyBlock`, object pooling |
| **Rendering Pipeline** | URP `17.0.4` Forward+, SRP Batcher ON, HDR + ACES Tonemapping, SMAA, Downsampled SSAO | Single shared Global Post-Process profile per room/mood |
| **Build Size Target** | **Lean `~1.5–3.5 GB` Dossier baseline** (scales cleanly with handmade content while obeying VRAM & 60 FPS budgets via streaming) | Real-time in-engine cutscenes (no giant MP4 movies), shared CC0 PBR library, modular kitbashing |

---

## 4. The 7 Anticipated Mega-Project Risks & Mandatory Mitigations

Because SEAMKEEP spans Phase 4 through Phase 10 across dozens of interconnected systems, these seven architectural safeguards are **non-negotiable**:

| # | Mega-Project Risk | Mandatory SEAMKEEP Mitigation |
|---|---|---|
| **1** | **Exploding Crafted-Toy Physics** | Strict **`Single Root Controller + Socketed Modules`** architecture. Never chain multiple live `Rigidbody` joints for modular Workshop toys; child modules are collider-free visual/procedural Layer-2 rigs. |
| **2** | **Cascading Regressions as Codebase Grows** | Modular **Assembly Definitions (`asmdef`)** starting Phase 5A, decoupled ScriptableObject/C# event buses, plus mandatory `SeamkeepMCPDiagnostics` & automated QA probes at every single sub-phase. |
| **3** | **Corrupted Save Files Across Updates** | **Versioned JSON Save/Load** starting Phase 5B using **permanent human-readable string IDs** (never Unity instance IDs or scene indices), atomic `.tmp` → `.bak` rotation, and forward `ISaveMigrator` steps. |
| **4** | **FPS Drops in Squad Battles & Busy Bases** | **Object Pooling** for projectiles/VFX/threads, **time-sliced AI scheduling** (`0.25–0.5s` resident ticks, 0 GC), and **dynamic additive room streaming** (max 2 rooms resident). |
| **5** | **Visual Mismatch Across 5 Rooms** | Shared color palette, lighting exposure grammar, and master CC0 PBR shader library across all zones; reserve bespoke geometry/shader polish for hero doll, key toys, and story landmarks. |
| **6** | **Feature Bloat That Feels Shallow** | Enforce the **Cross-System Synergy Law** (`>= 2` linked core systems per side feature) and the **Human Soul Check** before approving any new mechanic. |
| **7** | **Solo / Multi-Session Burnout Over Long Roadmap** | Break every Phase into **playable, gratifying sub-phases** locked as clean, verified Git checkpoints on `main` every 1–2 sub-phases so the build is always alive and fun to walk around in. |

---

## 5. Current Verified Technical Foundation Snapshot

All active SEAMKEEP production work lives exclusively under **`Assets/_Project/Seamkeep/`**, **`Tools/Blender/Seamkeep/`**, and **`Tools/Python/`**.

- **Workspace & Toolchain:**
  - Project Root: `D:\FIRST 3D GAME`
  - Unity Version: `6000.0.84f1` (URP `17.0.4`, Input System `1.20.0`, AI Navigation `2.0.14`, Cinemachine `3.1.8`, Timeline `1.8.13`, Test Framework `1.6.0`)
  - Blender: `5.3.1` (`D:\SteamLibrary\steamapps\common\Blender\blender.exe`)
  - Live Unity Bridge: `unityMCP` `v10.3.0` (`com.coplaydev.unity-mcp`, `Stdio` port `6400`), with documented CLI fallback `Tools/Python/unity_cmd.py`.
- **Hero Character Foundation (`SK_SeamDoll`):**
  - `1.40 UU` tall handmade cloth doll, Humanoid T-Pose rig + `CC0_SourceAvatar`, 13 verified CC0 Mesh2Motion clips (`Idle`, `Walk`, `Run`, `Jump`, `Crouch`, `LedgeClimb`, `Push`, etc.), `SpoolSocket` back bone ready for the Phase 4B-3 Spool Thread system.
  - Runtime Controllers (`Assets/_Project/Seamkeep/Scripts/`): `SeamDollController`, `SeamCameraRigController` (zero-drift centered orbit), `SeamDollAnimatorBridge`, `SeamDollAnimatorIKRelay` (Foot-Plant IK + Push Hand Surface IK), `SeamDollSoulFX` (expressive blinks + scarf/pom-pom damped springs), `SeamInputReader`, `PushableProp`, `SeamMovementConfig`.
- **Automated Verification Stack (`Assets/_Project/Seamkeep/Scripts/Editor/`):**
  - `SeamkeepAutoPlaytester` (**7/7 PASS** live locomotion & state verification)
  - `SeamkeepSprint1QA` (**18/18 PASS** structural, animation, & rig audit)
  - `SeamkeepMCPDiagnostics` (**8 live MCP probes**: `seamkeep_foot_slide_audit`, `seamkeep_contact_clipping_audit`, `seamkeep_camera_occlusion_audit`, `seamkeep_capture_contact_closeups`, `seamkeep_scene_readiness_audit`, `seamkeep_entity_integrity_audit`, `seamkeep_prop_solidity_audit`, `seamkeep_layout_sanity_audit`)
- **Locked Permanent Git Checkpoints:**
  - `2cb2685` — **Phase 4A:** Clean-slate `SK_SeamDoll` Humanoid T-Pose + `CC0_SourceAvatar` + 13 CC0 clips + Foot IK + zero-drift centered camera + `unityMCP` bridge (7/7 Playtest PASS).
  - `1ea7889` — **Phase 4B-1:** `SeamkeepMCPDiagnostics` autonomous QA probes + Auto-Bug-Hunt Gate + Push Hand Surface IK & Foot-Plant IK (`0.0000 UU` slip/clipping, 215 FPS, 18/18 QA & 7/7 Playtest PASS).
  - `281091c` — **Governance:** Canonical SEAMKEEP constitution (`AGENTS.md`, `SEAMKEEP_MASTER_BIBLE.md`, `SEAMKEEP_ROADMAP_TRACKER.md`).
  - `f4d8c1c` — **Phase 4B-1.5:** Duplicate T-Pose doll fix, 4-limb LedgeClimb Contact IK, and Entity Integrity Probe #6.
