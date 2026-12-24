# CC0 Texture Sources — Seamkeep

Fetched: 2026-12-23 23:52 UTC via official Poly Haven API (`https://api.polyhaven.com/assets?t=textures`, `https://api.polyhaven.com/files/<id>`).

## License

All assets below are hosted on [Poly Haven](https://polyhaven.com/) and released under **CC0 1.0 Universal (Public Domain Dedication)**.
No attribution is legally required, though this log records exact asset IDs, authors, and map conversions for traceability.

## Unity URP Lit Packing Note

Each slot includes `mask_urp.png` generated from the downloaded 2K `Rough` map:
- `R = 0`, `G = 0`, `B = 0` (non-metallic dielectric)
- `A = 255 - Roughness` (Unity URP Lit Smoothness channel in `_MetallicGlossMap`)
- Normal maps use **`nor_gl`** (OpenGL convention, matching Unity's Y+ green channel).
- All active textures are enforced to exact square Power-of-Two dimensions (`2048x2048`) for clean BC7/DXT5 GPU block compression.
- Raw `rough_2k.png` files are processed in a temporary folder outside `Assets/` and not retained inside the Unity project.

### Sprint 2 Material Setup Reminder

- Dial down the URP Lit `_Smoothness` multiplier on:
  - `Floor_WarmOak`: **`~0.55`** (satin oak floor, avoids plastic glare)
  - `Wall_Plaster`: **`~0.45`** (calm matte plaster, avoids glossy sheen)

## Slot Summary

| Slot | Poly Haven ID | Display Name | Authors | Resolution | Avg Rough | Avg Smooth | License |
| :--- | :--- | :--- | :--- | :--- | :---: | :---: | :--- |
| `Floor_WarmOak` | [`laminate_floor_02`](https://polyhaven.com/a/laminate_floor_02) | Laminate Floor 02 | Dario Barresi, Charlotte Baglioni | 2k | 0.38 | 0.62 | CC0 1.0 |
| `Wood_Furniture` | [`walnut_veneer`](https://polyhaven.com/a/walnut_veneer) | Walnut Veneer | Jenelle van Heerden | 2k | 0.57 | 0.43 | CC0 1.0 |
| `Fabric_Linen` | [`cotton_jersey`](https://polyhaven.com/a/cotton_jersey) | Cotton Jersey | colormass, Rico Cilliers | 2k | 0.80 | 0.20 | CC0 1.0 |
| `Wall_Plaster` | [`beige_wall_001`](https://polyhaven.com/a/beige_wall_001) | Beige Wall 001 | Dimitrios Savva, Rico Cilliers | 2k | 0.62 | 0.38 | CC0 1.0 |

## Detailed Files

### `Floor_WarmOak` — `laminate_floor_02`
- **Description:** Calm, warm light/medium oak wood planks with low visual noise and natural grain.
- **Poly Haven Page:** https://polyhaven.com/a/laminate_floor_02
- **API Metadata:** https://api.polyhaven.com/files/laminate_floor_02
- **Categories:** floor, man made, indoor, clean, wood
- **Files (active Unity maps only):**
  - `diffuse_2k.png` (Diffuse, API key: `Diffuse`, `2048x2048`)
  - `nor_gl_2k.png` (nor_gl, API key: `nor_gl`, `2048x2048`)
  - `mask_urp.png` (generated URP `_MetallicGlossMap`: RGB=0, A=255-Rough, `2048x2048`)

### `Wood_Furniture` — `walnut_veneer`
- **Description:** Warm walnut / smooth natural furniture wood with subtle straight grain.
- **Poly Haven Page:** https://polyhaven.com/a/walnut_veneer
- **API Metadata:** https://api.polyhaven.com/files/walnut_veneer
- **Categories:** wood, raw wood
- **Files (active Unity maps only):**
  - `diffuse_2k.png` (Diffuse, API key: `Diffuse`, `2048x2048`)
  - `nor_gl_2k.png` (nor_gl, API key: `nor_gl`, `2048x2048`)
  - `mask_urp.png` (generated URP `_MetallicGlossMap`: RGB=0, A=255-Rough, `2048x2048`)

### `Fabric_Linen` — `cotton_jersey`
- **Description:** Soft neutral/warm woven cotton/linen fabric for bedding, rug, and cloth props.
- **Poly Haven Page:** https://polyhaven.com/a/cotton_jersey
- **API Metadata:** https://api.polyhaven.com/files/cotton_jersey
- **Categories:** fabric, cotton, stretchy
- **Files (active Unity maps only):**
  - `diffuse_2k.png` (Diffuse, API key: `Diffuse`, `2048x2048`)
  - `nor_gl_2k.png` (nor_gl, API key: `nor_gl`, `2048x2048`)
  - `mask_urp.png` (generated URP `_MetallicGlossMap`: RGB=0, A=255-Rough, `2048x2048`)

### `Wall_Plaster` — `beige_wall_001`
- **Description:** Soft, calm warm matte plaster with subtle surface tooth.
- **Poly Haven Page:** https://polyhaven.com/a/beige_wall_001
- **API Metadata:** https://api.polyhaven.com/files/beige_wall_001
- **Categories:** man made, wall, plaster, outdoor, indoor, plaster-concrete
- **Files (active Unity maps only):**
  - `diffuse_2k.png` (Diffuse, API key: `Diffuse`, `2048x2048`)
  - `nor_gl_2k.png` (nor_gl, API key: `nor_gl`, `2048x2048`)
  - `mask_urp.png` (generated URP `_MetallicGlossMap`: RGB=0, A=255-Rough, `2048x2048`)
