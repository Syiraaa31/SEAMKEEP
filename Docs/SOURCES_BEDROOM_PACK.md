# SEAMKEEP — Unified Artist Bedroom Pack Provenance & License Attribution

> **Phase 4R-2 Canonical Source Record** — Unified human-authored 3D bedroom interior integrated into `Assets/_Project/Seamkeep/Scenes/Seamkeep_Bedroom.unity` at `10×` toy scale (`1 UU = 10 cm`, `SK_SeamDoll = 1.40 UU`).

---

## Primary Unified Environment Scene

| Field | Verified Metadata |
| :--- | :--- |
| **Scene Title** | **Cosmic Kids Bedroom** |
| **Creator / Artist** | **nova 3d blender** (BlenderKit Author ID `303925`) |
| **Source Platform** | **BlenderKit** (Official Free Asset Library) |
| **Asset Base ID** | `82749d70-8cdd-4be0-b79f-6d999a1ec6bf` |
| **Asset UUID** | `f546dfe3-abd6-4d02-9543-4f76d14bf156` |
| **Canonical URL** | https://www.blenderkit.com/get-blenderkit/82749d70-8cdd-4be0-b79f-6d999a1ec6bf/ |
| **License** | **BlenderKit Royalty Free License (Free Asset)** — https://www.blenderkit.com/docs/licenses/ |
| **Commercial / Game Use** | Permitted for commercial and non-commercial games, interactive applications, and renders (raw standalone asset redistribution as an asset pack prohibited). |
| **Discovery Tool** | `Tools/Python/fetch_bedroom_scene_auto.py` (raw `.blend` cached in gitignored `Tools/RawDownloads/BedroomPack/`) |
| **Blender Normalization** | `Tools/Blender/Seamkeep/prepare_bedroom_pack.py` (Blender `5.3.1` — strictly non-destructive cleanup, floor grounding `Z = 0.000`, archviz chute/backdrop removal, UV-preserving polycount optimization, texture downscaling `<= 1024px`, zero procedural furniture modeling). |

---

## Unity Exported Assets Summary

- **Unified FBX:** `Assets/_Project/Seamkeep/Art/Environment/BedroomPack/ENV_BedroomPack_Unified.fbx`
  - **Objects:** `81` separate selectable meshes (preserving artist room composition, proportions, and surface separation)
  - **Triangle Count:** `166,268` triangles (well under `350,000` RTX 2050 budget cap)
- **Extracted & Downscaled Artist Textures (`<= 1024px`):** `Assets/_Project/Seamkeep/Art/Environment/BedroomPack/Textures/`
  - `T_Wood_Beech_D.png` (`1024×1024`) & derived tangent-space `T_Wood_Beech_N.png` (`1024×1024`)
  - `T_Rug_BlueStripes_D.png` (`1024×1024`)
  - `T_Fabric_SpaceBlue_D.png`, `T_Fabric_SpaceCream_D.png`, `T_Fabric_SpaceDots_D.png` (`1024×1024`)
  - `T_Fabric_Wrinkle_N.png`, `T_Fabric_MicroWeave_N.png` (`1024×1024`)
  - `T_Curtain_BlueOmbre_D.png` (`256×256` artist vertical ombre ColorRamp reproduction)
  - `T_Wardrobe_RocketDoodle_D.png` (`683×1024`)
  - `T_Wall_AstronautArt_D.png`, `T_Wall_SpaceIconsArt_D.png` (`1024×1024`)
  - `T_Markers_Base_D.png` (`1024×1024`)
- **Material Manifest:** `Assets/_Project/Seamkeep/Art/Environment/BedroomPack/bedroom_material_manifest.json`
- **Adapted Non-Destructive URP Materials:** `Assets/_Project/Seamkeep/Art/Materials/AdaptedPacks/BedroomPack/` (`Seamkeep/TactileEnvironment`, `Seamkeep/PlushCloth`, and `Universal Render Pipeline/Lit` Transparent for `Window_Glass`).

---

## Companion Skybox HDRI (Existing Phase 4R-1.5A CC0 Asset)

- **HDRI:** `kloofendal_48d_partly_cloudy_puresky` (`2k` CC0 via Poly Haven, documented in [SOURCES_HDRI_CC0.md](file:///d:/FIRST%203D%20GAME/Docs/SOURCES_HDRI_CC0.md)) bound via `MAT_Skybox_SunlitSoft.mat`.
