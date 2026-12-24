# SEAMKEEP — Global Visual Style Guide ("Cozy Tactile Semi-Realism")

> **Canonical Art Direction Law (Phase 4 → Phase 10)**
> Linked with [AGENTS.md](file:///d:/FIRST%203D%20GAME/AGENTS.md), [SEAMKEEP_MASTER_BIBLE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_MASTER_BIBLE.md), and [SEAMKEEP_ROADMAP_TRACKER.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_ROADMAP_TRACKER.md).
> Every room, prop, household scrap, Workshop toy part, hero/companion character, UI widget, VFX emitter, and in-engine Timeline cutscene MUST obey this guide so Syira's entire home shares **one unified, deeply comfortable visual language** designed for **100+ hours of zero-fatigue play**.

---

## 1. Core Visual Identity — "Cozy Tactile Semi-Realism" & Owner Canon

**SEAMKEEP** occupies the warm sweet spot between grounded physical craft and storybook welcome inside the home of **Syira—a young boy (~7–10 years old)** who tries hard to act *cool*, yet remains undeniably sweet and kid-like:

- **Owner Personality in Props & Decor:**
  - *Cool side:* retro space/mecha/dino posters taped slightly crooked, cap & kicked-off sneakers, hand-lettered corrugated cardboard *"MARKAS RAHASIA"* fort sign, and a *"BARANG KEREN"* scrap tray for building robots.
  - *Cute side:* faded star/cloud patchwork blanket, battered bolster pillow, crooked glow-in-the-dark stickers, crayon height marks on the doorframe (`6 thn`, `7 thn`, `8 thn`), and an innocent pencil doodle sketchbook.
- **Design Reference Anchors (Emulated in SEAMKEEP's Own Voice):**
  - ***Toy Story* (Andy's Room):** Mature warm primary palette—faded brick red, denim blue, mustard, sage, cream, walnut—with **zero neon eye-burn**.
  - ***Unpacking*:** "Just-used human imperfection"—one sneaker kicked sideways, hoodie slung over chair, open comic face-down, slightly crooked wall posters.
  - ***It Takes Two*:** Organic parkour emerging naturally from human room logic—cracked-open drawer, trailing star-cloud quilt, leaning wooden ruler—never artificial floating stairs.
  - ***Studio Ghibli*:** Living outside-window vista—warm rooftops, layered sky gradient, swaying tree branch silhouettes, and rain streaks on glass.
  - ***Chibi-Robo! / Pikmin 4*:** Tactile physical mass, soft bevels everywhere, crisp roughness contrast, and contact AO anchoring objects heavily.
- **Real-World Material Honesty (Hybrid CC0 + Custom Craft):** Surfaces read unmistakably as tangible craft materials at **10× miniature scale (`1 UU = 10 cm`)**—using real human-authored CC0 3D models for organic furniture/clutter (chairs, lamps, houseplants, mugs, books, boxes) paired with custom beveled architecture and handcrafted kid-room graphic textures. Never sculpt organic furniture/clutter out of crude script-blob cubes or spheres.
- **Inviting, Simplified Silhouettes:** Geometry favors clean chamfered bevels, gentle rounded cushions, and readable macro/meso shapes rather than hyper-dense micro-clutter. Every silhouette reads effortlessly from both 14 cm cloth-doll POV and elevated Commander's Thread View.
- **Long-Session Eye Comfort (100+ Hour Rule):** Value contrast, hue harmony, shadow softness, and specular roll-off are calibrated so players can relax, tinker in the Workshop, and explore for hours on end with **zero visual fatigue, glare, or dark-screen squinting**.

### Explicit Visual Prohibitions (Zero Tolerance)
- **NO Hyper-Realism Grime / High-Frequency Noise:** Forbid harsh micro-pore skin/concrete grit, noisy normal aliasing, heavy dirt splatters, or intense film grain.
- **NO Flat Untextured Plastic / AI-Slop Sheen:** Forbid uniform smooth plastic shaders (`_Smoothness > 0.45` on wood/fabric/plaster), untextured flat-colored room primitives, or neon plastic foliage cones.
- **NO Horror / Grimdark Lighting:** Forbid crushing pitch-black shadow corners (`shadowStrength >= 0.85` with black ambient), blinding specular hotspots, harsh chromatic aberration, or heavy tunnel-vision vignettes.
- **NO Neon Over-Saturation:** Every hue is gently muted and warmed by natural timber/ivory harmony so vibrant story accents (golden spool thread, warm lamp pools, painted toys) feel precious rather than harsh.

---

## 2. Canonical PBR Calibration Table (Master Shared Palette)

All reusable world PBR materials live under **`Assets/_Project/Seamkeep/Art/Materials/Shared/`** (URP `Universal Render Pipeline/Lit`, Metallic workflow, `_SmoothnessTextureChannel = Metallic Alpha` with `_MetallicGlossMap` RGB=0/metallic, A=`1 - Roughness`).

| Material Family | Shader & Maps | `_Metallic` | `_Smoothness` Range | Normal (`_BumpScale`) | Craft & Silhouette Guidance |
| :--- | :--- | :---: | :---: | :---: | :--- |
| **Warm Oak / Structural Wood** (Floors, Beams, Stairs) | URP Lit + CC0 `Floor_WarmOak` | `0.00` | **`0.22–0.34`** | `0.60–0.78` | Matte-satin hand-rubbed plank sheen; broad grain aligned cleanly with plank length; zero mirror-floor glare. |
| **Walnut / Furniture Wood** (Bed, Desk, Wardrobe, Bookshelf, Nightstand) | URP Lit + CC0 `Wood_Furniture` | `0.00` | **`0.26–0.38`** | `0.60–0.80` | Warm satin furniture finish with chamfered `0.03–0.07 UU` edge bevels catching gentle highlight rims. |
| **Painted Craft / Toy Wood** (Blocks, Pegboard Tools, Trim, Sign Planks) | URP Lit + `Wood_Furniture` / Graphic Albedo | `0.00` | **`0.25–0.40`** | `0.55–0.72` | Muted sage, terracotta, mustard, warm cream; subtle underlying wood-grain bleed & softly worn corners. |
| **Woven Fabrics, Quilts, Curtains & Rugs** | URP Lit + CC0 `Fabric_Linen` / Woven Wool | `0.00` | **`0.06–0.16`** | `0.65–0.85` | Strictly matte fibrous weave; **zero plastic sheen**; sculpted folds, pillow plumpness, and beveled rug edges. |
| **Matte Plaster Walls & Ceiling** | URP Lit + CC0 `Wall_Plaster` | `0.00` | **`0.08–0.18`** *(Trim: `0.22–0.30`)* | `0.45–0.65` | Warm lime-cream / oatmeal plaster tooth; architectural trim (baseboard, chair rail, crown) slightly brighter satin. |
| **Cardboard, Paper & Sketchbooks** | URP Lit + Kraft / Paper Maps | `0.00` | **`0.06–0.15`** | `0.50–0.70` | Crisp folded box flaps, subtle fiber flecks, warm cotton paper tone (`#EDE5D5`, never harsh `#FFFFFF`). |
| **Brushed Brass, Hardware & Lamp Arms** | URP Lit + Brushed Brass Maps | **`0.85–0.94`** | **`0.45–0.62`** | `0.30–0.45` | Warm honey-gold satin metal; directional micro-brush softens highlights—**never** blinding mirror chrome. |
| **Dark Forged Iron / Hardware Brackets** | URP Lit | `0.70–0.82` | `0.32–0.44` | `0.25–0.40` | Soft charcoal-iron (`#2C2C30`), never pure `#000000` black. |
| **Ceramic Mugs, Porcelain & Glazed Glass** | URP Lit | `0.00` | **`0.68–0.82`** | `0.15–0.30` | Restrained, crisp cozy catchlights on small focal accents (mugs, button eyes, glass jars). |
| **Houseplant Foliage & Organic Accents** | URP Lit + Leaf Vein Maps | `0.00` | `0.18–0.28` | `0.45–0.65` | Soft natural sage/olive tones with layered organic curved leaves—zero plastic spikes or neon greens. |
| **Soft Emissive Accents** (Lamp Bulbs, Shades, Fairy Lights, Glow Stickers) | URP Lit (`_EMISSION`) | `0.00` | `0.10–0.25` | `0.00–0.45` | Warm amber bulbs (`HDR ~2.4–3.6`), soft linen shades (`HDR ~0.85–1.35`), pale mint-cream glow-in-the-dark star/planet stickers (`HDR ~0.40–0.75` at night). |

> **Texel Density Rule:** Maintain uniform world-space UV density (`1 UV tile ≈ 4.0–6.0 UU` for furniture/architecture, `2.5–3.5 UU` for close-up toys/rugs) so wood grain and fabric weave stay consistent across adjacent meshes with **zero stretched faces**.

---

## 3. Eye-Comfort Lighting, Shadow & Post-Processing Rules

### 3.1 Soft, Balanced Shadows (Never Harsh!)
- **Filtering:** URP Soft Shadows (PCF High Quality, 2048px main cascade atlas, 4 cascades up to `70 UU`).
- **Shadow Strength:** Calibrated strictly to **`0.55–0.72`** (never `0.85–1.0` black crush).
- **Bias Hygiene:** `shadowBias = 0.03–0.05`, `shadowNormalBias = 0.22–0.32` to eliminate shadow acne and peter-panning cleanly on beveled props and 14 cm doll feet.
- **Generous Hemisphere / Trilight Bounce Fill:** Always pair directional window light and practical lamp pools with warm trilight ambient (`Sky / Equator / Ground`) and soft non-shadow bounce fills so shadowed pockets—including **Night** and the **Under-Bed Living Base**—remain **warm, softly sculpted, and effortlessly readable**.

### 3.2 Gentle Dynamic Range & Post-Processing (URP Volume)
| Effect | Approved Eye-Comfort Range | Notes |
| :--- | :--- | :--- |
| **Tonemapping** | `ACES` Filmic | Gentle roll-off prevents blown-out white glare on sunlit linen or brass. |
| **Bloom** | Threshold **`1.12–1.25`**, Intensity **`0.22–0.32`**, Scatter **`0.60–0.66`** | Soft candle/lamp halo only; never smears mid-tones or text. |
| **Color Adjustments** | Contrast **`+4` to `+8`**, Saturation **`+4` to `+8`**, Post-Exposure tuned per mood (`+0.05` to `+0.30`) | Natural, inviting richness with zero oversaturated eye burn. |
| **Vignette** | Intensity **`0.12–0.18`**, Smoothness **`0.48–0.58`** | Subtle cozy framing; never darkens corners. |
| **Chromatic Aberration** | **OFF (`0.0`)** | Explicitly banned (causes eye strain over multi-hour sessions). |
| **Film Grain / Lens Flare** | **OFF (`0.0`)** | Explicitly banned (preserves clean tactile craft textures). |
| **Anti-Aliasing, AO & Depth** | SMAA High + Downsampled SSAO (`Intensity ~0.40–0.46`, `Radius ~0.75`) + Baked Mixed GI + Light Probes + Reflection Probe + gentle rim lighting | Primary source of grounded tactile depth, contact shadow anchoring, and visual weight across the diorama. |
| **Motion Blur (Optional)** | Toggleable **`enableSubtleMotionBlur`**, Intensity **`0.06–0.12`**, Quality `Low`–`Medium` | Ultra-subtle camera motion polish only (never smears silhouette clarity); player-toggleable in Options. |

### 3.3 Cohesive Color Grammar (All 5 House Zones)
- **Warm Interior Anchors (70%):** Warm honey oak (`#B99168`), satin walnut (`#6C4A33`), warm ivory/lime plaster (`#E8DFCE`), linen cream (`#EFE7D7`), natural kraft (`#B89268`), honey brass (`#C9A35B`).
- **Tactile Accent Notes (20%):** Soft terracotta (`#B85A43`), muted sage green (`#668068`), warm mustard ochre (`#C79948`), dusty rose/blush (`#C87E72`).
- **Calm Cool Counter-Tones (10%):** Slate blue (`#4D647D`), soft denim indigo (`#334E76`), twilight lavender-indigo sky, and overcast rain slate-teal—always harmonizing with warm interiors rather than clashing.

### 3.4 Four Eye-Comfort House Moods (Reference Targets)
1. **Morning (`Pagi`, `F5`):** Crisp warm-ivory sunlight angled through the window, airy sky-blue ambient bounce, drifting golden-white dust motes, practical lamps gently off or dim.
2. **Evening (`Sore`, `F6` — Default):** Soft golden-amber low sunbeams casting smooth elongated mullion shadows across oak planks, calm warm-vs-slate balance, brass lamps softly glowing.
3. **Night (`Malam`, `F7`):** Calm slate-indigo moonlight through the window paired with warm inviting golden pools (desk lamp, nightstand lamp, dim ceiling pendant, under-bed fairy glow) and elevated soft ambient fill—deeply cozy, **never eye-straining black**.
4. **Rain (`Hujan`, `F8`):** Soft overcast cool slate-teal window light, gentle diagonal rain streaks outside the glass + subtle condensation sheen, cozy indoor amber lamps glowing warmly against cool rain, soft rain murmur audio bed.

---

## 4. Hero-to-World Style Cohesion (`SK_SeamDoll`)

`SK_SeamDoll` (`1.40 UU` handmade cloth doll) is the visual anchor of every shot. Her 9 materials under `Assets/_Project/Seamkeep/Art/Materials/SeamDoll/` MUST stay harmonized with the Canonical PBR Table (strictly **without** modifying rig bones, `CC0_SourceAvatar`, or `4B-1.5` animations/IK):

| `SK_SeamDoll` Material | Surface Identity | Calibrated `_Smoothness` | `_Metallic` | Specular / Finish Note |
| :--- | :--- | :---: | :---: | :--- |
| `Mat_SeamDoll_Linen` | Hand-stitched cotton/linen body | **`0.10`** | `0.00` | Soft matte woven cloth (zero plastic specular) |
| `Mat_SeamDoll_Denim` | Indigo stitched overalls | **`0.12`** | `0.00` | Cozy woven denim, muted warm indigo |
| `Mat_SeamDoll_Terracotta` | Knit wool beanie & scarf | **`0.10`** | `0.00` | Soft matte yarn warmth |
| `Mat_SeamDoll_Cream` | Knit pom-pom & trim | **`0.11`** | `0.00` | Warm ivory yarn (never harsh pure white) |
| `Mat_SeamDoll_Blush` | Soft felt cheek blush | **`0.08`** | `0.00` | Ultra-matte felt |
| `Mat_SeamDoll_ButtonEye` | Polished dark horn/ceramic button | **`0.72`** | `0.00` | Warm lively catchlight without blinding chrome glare |
| `Mat_SeamDoll_Booties` | Soft brown suede/leather booties | **`0.16`** | `0.00` | Warm matte suede matching floor scale |
| `Mat_SeamDoll_Wood` | Turned wooden back spool | **`0.30`** | `0.00` | Satin turned wood matching Bedroom furniture calibration |
| `Mat_SeamDoll_Thread` | Spun golden embroidery thread | **`0.16`** | `0.00` | Soft satin-matte spun thread |

---

## 5. Hard RTX 2050 (4 GB VRAM, 60 FPS Floor / Dynamic 144 Hz+ Sync) Technical Budgets

Every scene from Phase 4B-2.5 through Phase 10 MUST pass automated verification against these ceilings:

| Domain | Hard Cap | Automated Enforcement |
| :--- | :--- | :--- |
| **Active Scene Geometry** | **`150k–350k` triangles** per room zone | `seamkeep_scene_readiness_audit` & `seamkeep_layout_sanity_audit` triangle count check |
| **Shadow-Casting Lights** | **Max `1` Directional + `2–3` Local** shadow-casting lights per active zone | `seamkeep_scene_readiness_audit` & `seamkeep_layout_sanity_audit` shadow-light check (use non-shadow warm bounce fills freely) |
| **World & Graphic Textures** | **All clamped `<= 1024px`** import max size (`TextureImporter.maxTextureSize <= 1024`) | `seamkeep_scene_readiness_audit` & `seamkeep_layout_sanity_audit` texture-cap audit |
| **Runtime Memory / GC** | **`0 B/frame` GC** in `Update`, `FixedUpdate`, `LateUpdate` | `*NonAlloc` physics, cached Volume/GUI/MaterialPropertyBlock, pooled particles/audio |
| **VRAM & Frame Rate** | **`<= 2.2 GB` active VRAM**; **`>= 60 FPS` worst-case floor** on RTX 2050 4 GB while dynamically syncing to monitor refresh rate (up to **144 Hz+**) | `SeamkeepFrameRateConfig` (`MatchMonitor` VSync/Hz-sync + `RigidbodyInterpolation.Interpolate`) + `seamkeep_scene_readiness_audit` live PlayMode FPS check |
