# SEAMKEEP — CC0 HDRI Lighting Provenance (`Docs/SOURCES_HDRI_CC0.md`)

Fetched: **2026-12-25 01:03 UTC** via official Poly Haven API (`https://api.polyhaven.com/assets?t=hdris`, `https://api.polyhaven.com/files/kloofendal_48d_partly_cloudy_puresky`).
User-Agent: `SEAMKEEP/0.4 (Unity 6 IBL LookDev)`

## License

Released under **CC0 1.0 Universal (Public Domain Dedication)** via [Poly Haven](https://polyhaven.com/).

## Active LookDev Sunlit Afternoon HDRI

| Field | Value |
| :--- | :--- |
| **Poly Haven Asset ID** | [`kloofendal_48d_partly_cloudy_puresky`](https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky) |
| **Display Name** | Kloofendal 48d Partly Cloudy (Pure Sky) |
| **Author(s)** | Greg Zaal, Jarod Guest |
| **Categories** | outdoor, skies, nature, midday, partly cloudy, high contrast, natural light, pure skies |
| **Tags** | pure skies |
| **Resolution / Format** | `2k` Radiance `.hdr` (`2048×1024`, `5,451,493` bytes) |
| **Unity Asset Path** | `Assets/_Project/Seamkeep/Art/Lighting/HDRI/HDRI_SunlitAfternoon_2k.hdr` |
| **Source URL** | https://dl.polyhaven.org/file/ph-assets/HDRIs/hdr/2k/kloofendal_48d_partly_cloudy_puresky_2k.hdr |
| **Measured Sun Peak** | `u = 0.59497` (`214.19°`), Elevation = `47.9°`, Peak Lum = `72558.8` |
| **Upper Sky Avg Linear RGB** | `[1.0835, 1.1491, 1.2854]` |
| **Lower Bounce Avg Linear RGB** | `[0.1751, 0.2023, 0.2869]` |
| **License** | CC0 1.0 Universal |

## Unity Import & Skybox Alignment

- Imported as `TextureShape = 2D`, `sRGB = false`, `maxTextureSize = 2048`, uncompressed/float HDR (`RGBAHalf` / `BC6H`), `wrapModeU = Repeat`, `wrapModeV = Clamp`.
- Bound to `Assets/_Project/Seamkeep/Art/Lighting/HDRI/MAT_Skybox_SunlitSoft.mat` (`Skybox/Panoramic`) with `_Rotation` aligned so the real HDRI sun coincides with `Sun_GoldenAfternoon_Key`.
- `RenderSettings.ambientMode = AmbientMode.Skybox` & `RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox` for authentic warm sunlit key + cool sky dome IBL across button eyes, wood grain, ceramic, brass, and plush cloth.
