# SEAMKEEP — Global Visual Style Guide ("Soft Semi-Realism")

> **Canonical Art Direction Law (Phase 4R-2.5 → Phase 10)**
> Linked with [AGENTS.md](file:///d:/FIRST%203D%20GAME/AGENTS.md), [SEAMKEEP_MASTER_BIBLE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_MASTER_BIBLE.md), and [SEAMKEEP_ROADMAP_TRACKER.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_ROADMAP_TRACKER.md).
> Every room, custom story prop, household scrap, 4-slot Workshop module, Freeform Base item, hero/companion character (**`SK_SeamDoll`** & **Bulu**), UI badge, and in-engine Timeline cutscene MUST obey this guide so Syira's home reads as **one unified, sunlit animated feature film** (*Toy Story 4* / *Pikmin 4* / *It Takes Two*).

---

## 1. Core Visual Identity — Warm Honey-Gold "Soft Semi-Realism"

**SEAMKEEP** pairs **tactile physical PBR material truth** with **huggable handcrafted miniature silhouettes** inside the space-and-honey-oak bedroom of **Syira (~7–10-year-old boy)**:

- **Genuine Warm Honey-Gold Key vs Cool Indigo Shadow Contrast (ZERO Washed-Out Haze!):**
  Sunlight is directional, rich, and sculpting — **never** drowned out by overpowered omnidirectional fill lights! Low-raking **warm honey-gold late afternoon sun (`#FFCA7A`)** pours directly through the bedroom window across honey-oak grain, space-blue duvet folds, and **Bulu**'s plush fur, while shaded alcoves rest in **cool sky-indigo GI bounce (`#7889A6`)** and the ajar bed drawer beckons with a **warm amber hideout glow (`#FFB454`)**.
- **Razor-Sharp Toy & Midground Clarity (Far-Only Miniature DoF):**
  Players spend 50–100+ hours admiring 14 cm stitches, wood grain, base furniture, and companion expressions. Depth of Field MUST NEVER blur furniture right behind `SK_SeamDoll`! Near and midground (`0 → ~42+ UU`) stay **100% razor-sharp**, while only the farthest corners soften delicately (`gSharp >= 38f`, `gSpan >= 75f`, `gMaxRad <= 0.30f`, `HighQualitySampling = true`).
- **Tactile Roughness & Micro-Normal Separation:**
  Honey-oak floors and beech furniture carry crisp normal relief (`_BumpScale ~1.15–1.28`) and satin glancing sheen (`_Smoothness ~0.52–0.62`); woven rugs, duvets, pillows, and plush stay soft velvety matte (`_Smoothness ~0.08–0.14`); painted cabinets gleam cleanly; window linen breathes with warm backlit translucency and gentle breeze sway.
- **100% Grounded Physical Weight (`0.000 UU` Air Gap):**
  Every pillow (`Pillow_FloorStar`, `Pillow_Floor_01`, `Pillow_Floor_02`), plush (**Bulu**), stool, drawer track, and desk item sits flush on its supporting surface anchored by tight URP Depth SSAO (`Radius = 0.22`, `Intensity = 0.38`).

### Explicit Visual & Asset Pipeline Bans (Zero Tolerance)
- **BANNED — Overpowered Non-Shadow Fill Lights:** Never place giant high-intensity point/area fill lights in the middle of rooms that wash out shadow relief into pale chalky haze. Rely on Baked Mixed GI + HDRI Skybox (`ambientIntensity 0.46–0.54`) + targeted low-radius practical accents (e.g. inside the `"MARKAS RAHASIA"` drawer hideout).
- **BANNED — Heavy Near-Field Blur:** Never set Gaussian DoF start `< 35 UU` or `gaussianMaxRadius > 0.35` during normal gameplay.
- **BANNED — Raw Untextured Blender Primitives & Procedural Furniture Blobs:** Never ship raw untextured cubes/spheres/cylinders or Python-generated furniture rooms.
- **BANNED — Eye-Strain Post-FX:** Chromatic Aberration = **OFF**, Film Grain = **OFF**, Lens Flare = **OFF**.

---

## 2. High-Craft Custom Blender Asset Law (Blender `5.3.1` Production Standard)

While room architecture uses unified human-authored packs (*Cosmic Kids Bedroom*), any future bespoke 3D asset (broken-toy parts, household scraps, 4-slot Workshop modules, Freeform Base props, or story keepsakes) MUST match *Cosmic Kids Bedroom*'s visual craft using full Blender `5.3.1` production technique:
1. **Silhouette & Bevel Discipline:** Use Subdivision Surface and/or weighted 2-to-3-segment bevels (`Weighted Normal`) so edges catch warm honey-gold rim highlights cleanly at 14 cm scale — zero razor-sharp 90° CG edges.
2. **Organic Fabric & Cushion Volume:** Use Blender Cloth pressure/pinning or subtle multi-octave Displace creases for textile seams, pillows, and patches.
3. **Baked Multi-Layer PBR Maps (`<= 1024px`):** Author multi-layer procedural shader node networks in Blender (wood fiber, painted edge wear, woven cloth tooth, subtle cavity darkening) and bake clean, non-overlapping UV islands into **`<= 1024px` Albedo, Tangent-Space Normal, Roughness/Mask, and AO maps** assigned to `Seamkeep/TactileEnvironment` or `Seamkeep/PlushCloth`.

---

## 3. Custom URP `17.0.4` HLSL Shader Suite (`Assets/_Project/Seamkeep/Art/Shaders/`)

All custom SEAMKEEP shaders compile with `0` errors/warnings across all 5 mandatory URP 17 passes (`UniversalForward` + Forward+, `ShadowCaster`, `DepthOnly`, clean `DepthNormals`, and `Meta`):

| Shader | Target Surfaces | Key Visual & Technical Features |
| :--- | :--- | :--- |
| **`Seamkeep/PlushCloth`** | `SK_SeamDoll` fabrics, button eyes (`ClearCoat`), plush accents | Anti-aliased object-space triplanar micro-weave (cotton/felt, knit wool, denim twill — zero UV stretch), velvet peach-fuzz Fresnel sheen, warm subsurface wrap diffuse, ClearCoat catchlights. |
| **`Seamkeep/TactileEnvironment`** | Honey-oak planks, beech furniture, space duvet/pillows, striped rug, walls, props | Full URP 17 Lit PBR + crisp normal relief (`_BumpScale 1.15–1.28` on wood/woven maps), analytic world-space macro/micro roughness breakup, warm sunlit specular boost, cool-sky shadow cavity tint. |
| **`Seamkeep/SoftCurtainWind`** | `Curtain_Window` & hanging window textiles | Layered sinusoidal breeze vertex sway **strictly pinned `0.0` at `Curtain_Rod`** (top height/pin gradient) + warm honey-gold backlit linen translucency + full shadow/depth pass sync. |

---

## 4. Master Lighting Benchmark — Warm Honey-Gold Late Afternoon (`Seamkeep_Bedroom.unity`)

### 4.1 Lighting Hierarchy (`1 Dir + 0 Local` Shadow Casters)
- **Key Sun (`Sun_GoldenAfternoon_Key` — Directional, Mixed GI, `1` Soft Shadow Caster):**
  - Color: **Warm Honey-Gold `#FFCA7A`** (`RGB 1.000, 0.792, 0.478`)
  - Intensity: **`3.35`** (`3.2–3.6` calibrated range)
  - Pitch: **Low raking late-afternoon angle (`~23°–24°` elevation)** aligned directly through `Window_Frame` so warm golden shafts reach deep across the striped rug, `SK_SeamDoll`, **Bulu**, and the ajar drawer!
  - Soft Shadows: `shadowStrength = 0.74` (deep, readable soft shadows without black crush), `shadowBias = 0.022`, `shadowNormalBias = 0.20`.
- **Environment Skybox & Baked Mixed GI (`No Washed-Out Fill Lights!`):**
  - `MAT_Skybox_SunlitSoft.mat` (`HDRI_SunlitAfternoon_2k.hdr`, Poly Haven CC0), `RenderSettings.ambientMode = AmbientMode.Skybox`, **`RenderSettings.ambientIntensity = 0.50`** (`0.46–0.54` range — restores rich 3D shadow depth!).
  - Progressive GPU Mixed GI (`IndirectOnly`, `4` bounces, `<= 1024px` lightmaps) + dense 3D `LightProbeGroup` (including dedicated interior probes inside the hollowed Ajar-Drawer `"MARKAS RAHASIA"` hideout!) + interior box-projected `ReflectionProbe`.
- **Practical Sanctuary Accent (`Light_Hideout_WarmAmber_NoShadow` — Point, `LightShadows.None`):**
  - Tucked **inside** the hollowed Ajar-Drawer `"MARKAS RAHASIA"` cavity: warm cozy amber **`#FFB454`**, gentle local range (`~5.5 UU`), `intensity ~1.85`, `shadows = None` — casting an inviting golden sanctuary glow out through the ajar drawer gap while keeping shadow casters strictly `1 dir + 0 local`!

### 4.2 Filmic URP Post-Processing (`LookDev_SoftSemiRealism_Profile.asset`) & Sharp Dynamic DoF
- **Tonemapping:** `ACES`
- **Color Adjustments:** `PostExposure = +0.00` (`-0.04..+0.04`), `Contrast = +13`, `Saturation = +8`, warm `ColorFilter = #FFF7EA`
- **Split Toning:** Highlights **`#FFE0A8`** (warm honey-gold) · Shadows **`#7889A6`** (cool slate-indigo) · `Balance = +12`
- **Bloom:** `Threshold = 1.15`, `Intensity = 0.24`, `Scatter = 0.72`
- **Vignette:** `Intensity = 0.13`, `Smoothness = 0.48`
- **Razor-Sharp Far-Only Depth of Field (`SeamDynamicDofFocus.cs` + Profile):**
  - `SoftGaussian` default: `gaussianSharpMargin = 40.0f` (`>= 38f`), `gaussianFarBlurSpan = 80.0f` (`>= 75f`), `gaussianMaxRadius = 0.26f` (`<= 0.30f`), `highQualitySampling = true`.
  - Result: `SK_SeamDoll`, **Bulu**, the ajar drawer hideout, space bed, striped rug, and desk stay **100% razor-sharp** at every gameplay camera angle.

---

## 5. Living Character & Companion Tactility (`SK_SeamDoll` & Bulu)

- **`SK_SeamDoll` (`1.40 UU`):** Preserves its 9 calibrated `Seamkeep/PlushCloth` & `Seamkeep/TactileEnvironment` materials, `28` core Humanoid/Soul bones + `CC0_SourceAvatar`, enhanced by smooth forward-pole knee IK (`AvatarIKHint.LeftKnee`/`RightKnee`), camera-aimed `SeamDollHeadLook` (`yaw ±55°`, `pitch ±25°`), and `0-GC` spring-driven `ScarfTail_L`, `ScarfTail_R`, and `Beanie_Pom` secondary motion (`SeamDollSecondaryMotion`).
- **Bulu (`Plush_BlueBunny`):** Grouped cleanly under a living parent root running `SeamLivingPlushNpc` (`0 B/frame GC`) — subtle `~0.26 Hz` chest breathing, `4–7s` intermittent soft eye blinks on `EyeL`/`EyeR`, and a warm curious lean toward `SK_SeamDoll` within `8 UU`.
