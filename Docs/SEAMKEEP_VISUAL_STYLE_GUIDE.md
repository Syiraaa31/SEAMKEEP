# SEAMKEEP — Global Visual Style Guide ("Soft Semi-Realism")

> **Canonical Art Direction Law (Phase 4R-1 → Phase 10)**
> Linked with [AGENTS.md](file:///d:/FIRST%203D%20GAME/AGENTS.md), [SEAMKEEP_MASTER_BIBLE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_MASTER_BIBLE.md), and [SEAMKEEP_ROADMAP_TRACKER.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_ROADMAP_TRACKER.md).
> Every room, prop, household scrap, Workshop toy part, hero/companion character, UI widget, VFX emitter, and in-engine Timeline cutscene MUST obey this guide so Syira's entire home shares **one unified, handcrafted animated-film visual language** designed for **100+ hours of zero-fatigue play**.

---

## 1. Core Visual Identity — "Soft Semi-Realism" (Pixar *Toy Story 4* / *Pikmin 4* / *It Takes Two*)

**SEAMKEEP** blends **authentic physical PBR material response** with **soft, charming miniature craft silhouettes** inside the lived-in home of **Syira (~7–10-year-old boy)**:

- **Real Physical Material Response:** Wood catches warm glancing sunlight along real pores and beveled edges; woven cloth stays richly matte with fine linen/yarn micro-weave; matte plaster breathes with subtle lime tooth; satin painted toy wood and glazed ceramic/button accents provide unmistakable roughness separation.
- **14 cm Doll-Scale Micro-Detail (`URP Detail Normal Maps`):** Because `1 UU = 10 cm` and `SK_SeamDoll` stands `1.40 UU` tall, standard macro textures go blurry right next to the camera. Every close-up fabric, wood, and plaster material MUST layer crisp, tileable `512×512` **URP Detail Normal maps** (`Assets/_Project/Seamkeep/Art/Textures/DetailMaps/`) so surfaces remain tactile and rich right beside the doll's boots and hands.
- **Warm Sunlit Key vs Cool Sky Shadow Contrast (NO Flat Ambient Soup!):** Light sculpts form! Golden afternoon sunbeams slice crisply across wood grain and fabric while shaded pockets carry cool, luminous sky-blue fill and baked GI bounce—creating immediate film depth without horror-black crush or washed-out flat grey.
- **Subtle Miniature Depth of Field:** Gentle far-field Gaussian/Bokeh softening starting past `~20–45 UU` keeps the 14 cm cloth doll razor-sharp while cushioning background depth like *Pikmin 4* and *It Takes Two*.
- **Unified Human-Authored Environment Packs:** Rooms are composed in Unity Scene View using cohesive, unified artist-authored asset packs coupled with our **Art-Agnostic Prefab + Semantic Socket** architecture (`Assets/_Project/Seamkeep/Prefabs/Sockets/`).

### Explicit Visual & Pipeline Prohibitions (Zero Tolerance)
- **BANNED — Python Procedural 3D Props:** Never generate furniture, clothes, shoes, or room props via Python Blender scripts.
- **BANNED — Hardcoded C# Room Builders:** Never hardcode room layouts in C# `Builder.cs` scripts that wipe/re-place furniture via `Vector3` coordinates.
- **BANNED — Disconnected Asset Soup:** Never mix disconnected photoreal scans (e.g., antique Poly Haven scans) with stylized low-poly meshes and flat 2D procedural rugs.
- **BANNED — Flat Ambient Soup or Horror Crush:** Never wash out shadows with over-bright uniform ambient, and never crush shadows to pitch black.
- **BANNED — Premature Multi-Mood Sprawl:** Always prove and lock **1 Master Lighting setup (Golden-Bright Afternoon)** first before authoring secondary moods.
- **BANNED — Eye-Strain Post-FX:** Chromatic Aberration = **OFF**, Film Grain = **OFF**, Lens Flare = **OFF**.

---

## 2. Micro-Detail Maps & Reusable Master Materials (`Soft Semi-Realism LookDev Kit`)

### 2.1 High-Frequency Micro-Detail Maps (`Assets/_Project/Seamkeep/Art/Textures/DetailMaps/`)
All three maps are seamless, tileable `512×512` normal maps imported cleanly as `NormalMap` (`<= 512px` cap):
- **`T_Detail_WovenFabric_N.png`** — Fine linen/burlap cross-weave normal for `SK_SeamDoll`, quilts, curtains, cushions, and rugs at 14 cm scale.
- **`T_Detail_WoodGrain_N.png`** — Fine oak/walnut wood pore & fiber normal so floors and furniture stay tactile up close.
- **`T_Detail_PlasterMatte_N.png`** — Subtle organic plaster micro-bump so walls catch grazing sun without ever reading as flat solid plastic.

### 2.2 Master Calibration Materials (`Assets/_Project/Seamkeep/Art/Materials/Master/`)
Reusable URP `Universal Render Pipeline/Lit` reference materials proving our Soft Semi-Realism material separation:

| Master Material | Base Albedo / Map | Detail Normal (`_DetailNormalMap`) | `_Metallic` | `_Smoothness` | Visual Role |
| :--- | :--- | :--- | :---: | :---: | :--- |
| **`MAT_Master_WarmOak`** | CC0 Warm Oak + warm honey tint | `T_Detail_WoodGrain_N` (tiled finely) | `0.00` | **`0.48–0.58`** | Glancing sunlit specular sheen across floors & oak planks—never matte chalk, never wet mirror. |
| **`MAT_Master_MattePlaster`** | Soft warm off-white `#EFE8DC` | `T_Detail_PlasterMatte_N` | `0.00` | **`0.10`** | Breathable matte architectural plaster with subtle organic tooth. |
| **`MAT_Master_SoftFabric`** | Muted warm denim/cream + linen | `T_Detail_WovenFabric_N` | `0.00` | **`0.09`** | Soft fibrous woven cloth with crisp micro-weave and zero plastic shine. |
| **`MAT_Master_SatinToyWood`** | Warm painted toy wood | `T_Detail_WoodGrain_N` | `0.00` | **`0.38`** | Tactile hand-painted satin craft wood catching gentle highlight rims. |

---

## 3. Master Lighting Benchmark (Golden-Bright Afternoon) & URP Post-Processing

Every new room starts by matching our **1 Master Lighting Benchmark** proven in `Assets/_Project/Seamkeep/Scenes/LookDev_SoftSemiRealism.unity`:

### 3.1 Film-Grade Lighting Hierarchy (Warm Key vs Cool Shadow)
- **Key Light (Sun — Directional, `1` shadow caster):**
  - Warm angled afternoon sunlight (`#FFE4BC`), Intensity **`~2.8`**, URP Soft Shadows (PCF High), `shadowStrength = 0.62`, clean bias (`0.035` / normalBias `0.24`), casting clear sunlit patches and window-mullion contrast across oak floors and onto `SK_SeamDoll`.
- **Ambient / Fill (Cool-Soft Sky Gradient):**
  - `RenderSettings.ambientMode = AmbientMode.Trilight`, `ambientIntensity = 0.78`
  - Sky: **`#9BB8D8`** (cool crisp afternoon sky) · Equator: **`#DFD4C4`** (warm soft bounce) · Ground: **`#7E6A58`** (grounded warm timber shadow).
- **Baked GI + Light Probes + Reflection Probe:**
  - Mixed GI lightmaps (`<= 1024px`) + `LightProbeGroup` + box-projected `ReflectionProbe` so shadowed sides stay softly luminous and oak/ceramic surfaces reflect real room warmth.
- **Shadow-Caster Budget:** Strictly **`<= 1` directional + `<= 2` local** shadow-casting lights per active zone.

### 3.2 URP Renderer SSAO & Post-Processing (`LookDev_SoftSemiRealism_Profile.asset`)
- **URP SSAO (`Assets/Settings/PC_Renderer.asset`):**
  - Enabled, **`AfterOpaque = true`**, `Source = DepthNormals`, `Downsample = true`, tight 14 cm doll-scale **`Radius = 0.35`**, **`Intensity = 0.48`**, `DirectLightingStrength = 0.10` — anchors doll boots, spheres, and props crisply to oak planks without muddy halos.
- **Post-Processing Volume (`LookDev_SoftSemiRealism_Profile.asset`):**
  - **Tonemapping:** `ACES`
  - **Bloom:** `threshold = 1.20`, `intensity = 0.18`, `scatter = 0.62`
  - **Color Adjustments:** `postExposure = 0.10`, `contrast = +8`, `saturation = +6`
  - **Vignette:** `intensity = 0.12`, `smoothness = 0.48`
  - **Depth of Field (Subtle Miniature Scale):** `Gaussian` mode, `gaussianStart = 20f`, `gaussianEnd = 45f`, `gaussianMaxRadius = 0.65f` — keeps the 14 cm doll razor-sharp while gently softening distant depth.
  - **Chromatic Aberration / Film Grain:** **OFF**.

---

## 4. Hero-to-World Style Cohesion (`SK_SeamDoll` Tactile Upgrade)

`SK_SeamDoll` (`1.40 UU` handmade cloth doll) keeps its **100% locked rig, bones, `CC0_SourceAvatar`, and `4B-1.5` animations/IK** while upgrading its 9 URP Lit materials (`Assets/_Project/Seamkeep/Art/Materials/SeamDoll/`) with high-frequency micro-detail and crisp material contrast:

| `SK_SeamDoll` Material | Surface Identity | Detail Normal Map | `_Smoothness` | `_Metallic` | Tactile Finish Note |
| :--- | :--- | :--- | :---: | :---: | :--- |
| `Mat_SeamDoll_Linen` | Hand-stitched cotton/linen body | `T_Detail_WovenFabric_N` | **`0.10`** | `0.00` | Matte cross-woven linen cloth with crisp thread relief |
| `Mat_SeamDoll_Denim` | Indigo stitched overalls | `T_Detail_WovenFabric_N` | **`0.12`** | `0.00` | Tighter woven denim twill with zero plastic shine |
| `Mat_SeamDoll_Terracotta` | Knit wool beanie & scarf | `T_Detail_WovenFabric_N` | **`0.09`** | `0.00` | Soft knit yarn micro-texture |
| `Mat_SeamDoll_Cream` | Knit pom-pom & trim | `T_Detail_WovenFabric_N` | **`0.11`** | `0.00` | Warm ivory yarn micro-weave |
| `Mat_SeamDoll_Blush` | Soft felt cheek blush | `T_Detail_WovenFabric_N` | **`0.08`** | `0.00` | Ultra-matte stitched felt |
| `Mat_SeamDoll_Booties` | Soft brown suede booties | `T_Detail_WovenFabric_N` | **`0.14`** | `0.00` | Matte brushed suede |
| `Mat_SeamDoll_Thread` | Spun golden embroidery thread | `T_Detail_WovenFabric_N` | **`0.14`** | `0.00` | Soft spun embroidery sheen |
| `Mat_SeamDoll_Wood` | Turned wooden back spool | `T_Detail_WoodGrain_N` | **`0.42`** | `0.00` | Satin painted/turned wood contrasting clearly against matte cloth |
| `Mat_SeamDoll_ButtonEye` | Polished glossy button eyes | *(smooth glaze)* | **`0.78`** | `0.00` | Crisp lively glossy catchlights |

---

## 5. Hard RTX 2050 (4 GB VRAM, 60 FPS Floor / Dynamic 144 Hz+ Sync) Technical Budgets

Enforced automatically by **`seamkeep_perf_budget_audit`**:

| Domain | Hard Cap | Automated Enforcement |
| :--- | :--- | :--- |
| **Active Scene Geometry** | **`<= 350k` triangles** per active room zone (`150k–350k` full room target) | `seamkeep_perf_budget_audit` |
| **Shadow-Casting Lights** | **Max `1` Directional + `<= 2` Local** shadow-casting lights per active zone | `seamkeep_perf_budget_audit` |
| **World & Detail Textures** | **All `<= 1024px`** (Detail Normal maps `512×512`) | `seamkeep_perf_budget_audit` |
| **Runtime Memory / GC** | **`0 B/frame` GC** in `Update`, `FixedUpdate`, `LateUpdate` on core runtime scripts | `seamkeep_perf_budget_audit` |
| **VRAM & Frame Rate** | **`<= 2.2 GB` active VRAM**; **`>= 60 FPS` worst-case floor** with `MatchMonitor` 144 Hz+ Hz-sync & `RigidbodyInterpolation.Interpolate` | `seamkeep_perf_budget_audit` |
