# SEAMKEEP Texture Provenance & Calibration Log

Updated: 2026-12-24 10:15 UTC
Style Guide: [SEAMKEEP_VISUAL_STYLE_GUIDE.md](file:///d:/FIRST%203D%20GAME/Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md)

All active world & graphic textures are clamped to **`<= 1024px`** import max size in Unity (`TextureImporter.maxTextureSize = 1024`) to guarantee RTX 2050 4 GB VRAM safety (`<= 2.2 GB` active VRAM, `>= 60 FPS`).

## 1. Curated CC0 Poly Haven PBR Sets (`Assets/_Project/Seamkeep/Art/Textures/CC0/`)

| Slot | Poly Haven ID | License | Unity Max Import Size | Notes |
| :--- | :--- | :--- | :---: | :--- |
| `Floor_WarmOak` | `laminate_floor_02` | CC0 1.0 | `1024px` | Satin honey-oak planks (`_Smoothness ~0.28`) |
| `Wood_Furniture` | `walnut_veneer` | CC0 1.0 | `1024px` | Warm walnut / furniture wood (`_Smoothness ~0.32`) |
| `Fabric_Linen` | `cotton_jersey` | CC0 1.0 | `1024px` | Ultra-matte woven cloth/bedding/curtains (`_Smoothness ~0.10`) |
| `Wall_Plaster` | `beige_wall_001` | CC0 1.0 | `1024px` | Calm lime-plaster walls & ceiling (`_Smoothness ~0.12`) |

Full Poly Haven metadata & author attributions remain preserved in `Assets/_Project/Seamkeep/Art/Textures/CC0/SOURCES_CC0.md`.

## 2. Procedural PBR & Handcrafted Graphic Textures (`Assets/_Project/Seamkeep/Art/Textures/BedroomV3/`)

Generated deterministically via `Tools/Python/generate_bedroom_v3_textures.py` (original project-authored CC0/MIT-safe procedural assets, `1024x1024` POT):

- `TEX_Cardboard_Kraft_{Diffuse,Normal,MaskURP}.png` — Kraft corrugated cardboard fiber PBR (`_Smoothness ~0.11`)
- `TEX_Brass_Brushed_{Diffuse,Normal,MaskURP}.png` — Anisotropic brushed satin brass PBR (`_Metallic ~0.90`, `_Smoothness ~0.54`)
- `TEX_Rug_Woven_{Diffuse,Normal,MaskURP}.png` — Hand-loomed wool rug with terracotta field, cream & slate trim motif (`_Smoothness ~0.10`)
- `TEX_CuttingMat_{Diffuse,Normal,MaskURP}.png` — Self-healing green cutting mat with metric grid & subtle slice patina (`_Smoothness ~0.18`)
- `TEX_Corkboard_Collage_{Diffuse,Normal}.png` — Natural granular corkboard pinned with doll sketch, polaroid, ticket stub, tape & pushpins
- `TEX_Artwork_Botanical.png`, `TEX_Artwork_DuskHills.png`, `TEX_Artwork_CraftMotif.png` + `TEX_Canvas_Normal.png` — 3 painterly wall canvases
- `TEX_Sketchbook_Open.png` — Open cotton-paper sketchbook with spool & cloth-doll pencil doodles
- `TEX_ToyBlock_Alphabet_{Diffuse,Normal}.png` — 2x2 painted craft-wood block atlas (`S`, `E`, `A`, `M`) with wood-grain bleed
- `TEX_Laptop_Screen.png` — Muted, eye-comfort warm creator studio workspace screen
- `TEX_Leaf_Houseplant_{Diffuse,Normal}.png` — Natural matte sage botanical foliage
- `TEX_UnderBed_Sign.png` — Hand-painted walnut-grain `"SEAMKEEP ~ LIVING BASE ~"` wooden sign plank
