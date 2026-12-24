# SEAMKEEP — Curated CC0 3D Model Provenance & Normalization Log

> **Updated:** 2026-12-24 13:41 UTC · **Pipeline:** Live Poly Haven API (`fetch_bedroom_v4_cc0_models.py`) → Blender 5.3.1 (`normalize_cc0_models.py`)
> **Attribution Credit:** **3D assets powered by Poly Haven (https://polyhaven.com), CC0.**
> **Scale Law:** SEAMKEEP 10× Toy Scale (`1 real m = 10 UU`; `SK_SeamDoll = 1.40 UU`; Kid Desk `Y = 4.65 UU`; Chair Seat `Y ≈ 3.15–3.30 UU`; Bed Top `Y = 4.35 UU`; Under-Bed Clearance `~2.05 UU`).
> **Texture Cap:** Every extracted PBR map (`BaseColor`, `Normal`, `MaskURP`) is strictly clamped `<= 1024px`.

## 1. Curated Bedroom Hub v4 CC0 Models

| # | Unity FBX Slot | Poly Haven ID | Author(s) | License | Raw Tris | Exported Tris | Final 10× Dims (W×D×H UU) | Intended Bedroom Zone | Source Link |
| :-: | :--- | :--- | :--- | :-: | --: | --: | :--- | :--- | :--- |
| 1 | `CC0_Chair_Study` | `painted_wooden_chair_01` | Kuutti Siitonen | CC0 | 724 | **724** | `2.93 × 3.67 × 6.50` | Zone 3 — Study & Robot Desk | [painted_wooden_chair_01](https://polyhaven.com/a/painted_wooden_chair_01) |
| 2 | `CC0_Stool_Wooden` | `wooden_stool_02` | Kuutti Siitonen | CC0 | 11,146 | **4,500** | `3.21 × 2.22 × 2.20` | Zone 1 / Zone 3 — Parkour Bridge | [wooden_stool_02](https://polyhaven.com/a/wooden_stool_02) |
| 3 | `CC0_Nightstand_Painted` | `painted_wooden_nightstand` | Kirill Sannikov | CC0 | 470 | **470** | `2.34 × 2.36 × 2.85` | Zone 2 — Bed & Nightstand | [painted_wooden_nightstand](https://polyhaven.com/a/painted_wooden_nightstand) |
| 4 | `CC0_Plant_Terracotta` | `potted_plant_01` | Rico Cilliers | CC0 | 176,226 | **11,999** | `2.51 × 2.71 × 5.80` | Zone 5 — Window Corner | [potted_plant_01](https://polyhaven.com/a/potted_plant_01) |
| 5 | `CC0_Plant_Succulent` | `potted_plant_04` | James Ray Cock | CC0 | 8,929 | **5,500** | `1.32 × 1.45 × 2.10` | Zone 3 / Zone 5 — Desk / Sill | [potted_plant_04](https://polyhaven.com/a/potted_plant_04) |
| 6 | `CC0_Lamp_DeskArm` | `desk_lamp_arm_01` | Yann Kervran, Kuutti Siitonen | CC0 | 24,102 | **7,500** | `0.95 × 2.89 × 4.20` | Zone 3 — Study & Robot Desk | [desk_lamp_arm_01](https://polyhaven.com/a/desk_lamp_arm_01) |
| 7 | `CC0_Lamp_CeilingPendant` | `modern_ceiling_lamp_01` | James Ray Cock | CC0 | 5,602 | **4,499** | `1.81 × 1.81 × 4.00` | Room Shell — Ceiling Center | [modern_ceiling_lamp_01](https://polyhaven.com/a/modern_ceiling_lamp_01) |
| 8 | `CC0_Books_Encyclopedia` | `book_encyclopedia_set_01` | John Malcolm | CC0 | 67,306 | **4,500** | `5.12 × 1.52 × 2.20` | Zone 4 / Zone 5 — Bookshelf & Steps | [book_encyclopedia_set_01](https://polyhaven.com/a/book_encyclopedia_set_01) |
| 9 | `CC0_Toy_Gamepad` | `gamepad` | Josh Dean | CC0 | 9,546 | **4,500** | `4.04 × 4.35 × 0.19` | Zone 1 / Zone 3 — Play Rug & Desk | [gamepad](https://polyhaven.com/a/gamepad) |
| 10 | `CC0_Desk_Stationery` | `stationery_supplies` | Mateusz Sadek | CC0 | 4,412 | **3,999** | `3.40 × 0.94 × 1.85` | Zone 3 — Study & Robot Desk | [stationery_supplies](https://polyhaven.com/a/stationery_supplies) |
| 11 | `CC0_Box_Cardboard` | `cardboard_box_01` | Rahul Chaudhary | CC0 | 16,952 | **3,499** | `2.94 × 3.92 × 2.60` | Zone 2 / Zone 4 — Under-Bed & Steps | [cardboard_box_01](https://polyhaven.com/a/cardboard_box_01) |
| 12 | `CC0_Crate_Wooden` | `wooden_crate_02` | James Ray Cock, Jurita Burger | CC0 | 5,176 | **5,176** | `2.97 × 6.54 × 2.60` | Zone 1 / Zone 4 — Toy Arena & Steps | [wooden_crate_02](https://polyhaven.com/a/wooden_crate_02) |
| 13 | `CC0_Basket_Wicker` | `wicker_basket_02` | Kuutti Siitonen | CC0 | 17,850 | **7,999** | `4.85 × 3.55 × 2.80` | Zone 4 — Wardrobe Corner | [wicker_basket_02](https://polyhaven.com/a/wicker_basket_02) |
| 14 | `CC0_Clock_Alarm` | `alarm_clock_01` | Yann Kervran, James Ray Cock | CC0 | 8,985 | **4,499** | `1.10 × 0.56 × 1.45` | Zone 2 — Nightstand | [alarm_clock_01](https://polyhaven.com/a/alarm_clock_01) |
| 15 | `CC0_Frame_Standing` | `standing_picture_frame_02` | James Ray Cock | CC0 | 2,986 | **2,986** | `0.81 × 1.71 × 2.10` | Zone 2 / Zone 3 — Nightstand & Shelf | [standing_picture_frame_02](https://polyhaven.com/a/standing_picture_frame_02) |
| 16 | `CC0_Pillow_Throw` | `throw_pillows_01` | Serhii Khromov | CC0 | 6,362 | **5,999** | `4.60 × 2.21 × 2.20` | Zone 2 — Bed & Under-Bed Base | [throw_pillows_01](https://polyhaven.com/a/throw_pillows_01) |
| 17 | `CC0_Toy_RubberDuck` | `rubber_duck_toy` | Plat251 | CC0 | 4,288 | **3,000** | `0.86 × 1.21 × 1.15` | Zone 1 / Zone 4 — Shelf & Toy Arena | [rubber_duck_toy](https://polyhaven.com/a/rubber_duck_toy) |
| 18 | `CC0_Toy_Football` | `football` | Amal Kumar | CC0 | 1,920 | **1,920** | `2.13 × 2.14 × 2.15` | Zone 1 — Toy Arena Floor | [football](https://polyhaven.com/a/football) |

**Total Curated CC0 Footprint (18 models):** `372,982` raw tris → **`83,269` exported tris** (cleanly leaves generous room inside the `150,000–350,000` tris RTX 2050 Bedroom budget for Room Shell, custom boy-bed, desk, wardrobe, and kid-specific beveled props).

## 2. Kid-Specific Bedroom Props NOT Found on Poly Haven (Queued for Custom Beveled Crafting in Phase 4B-2.5b)

After querying all 522 live models on Poly Haven, the following authentic 7–10yo boy-bedroom story props were not present in the CC0 catalog and are queued for clean custom beveled Blender crafting + handcrafted 1024px graphic mapping in **Phase 4B-2.5b**:

- **Boy's Bed Frame + Faded Star/Cloud Patchwork Quilt + Battered Bolster** (`tex_quilt_starcloud_v4.png`, `2.05 UU` clear Under-Bed *Living Base* cavern)
- **Under-Bed Corrugated Cardboard Fort Flaps & Crooked *"MARKAS RAHASIA"* Sign** (`tex_sign_secretbase_v4.png`)
- **City Road-Map Play Rug** with smooth beveled ramp lip (`tex_rug_cityroad_v4.png` — doubles as Phase 8 Race Track & Phase 9 Tactical Map)
- **Syira's Study & Robot-Tinkering Desk + *"BARANG KEREN"* Scrap Tray + Self-Healing Cutting Mat** (`tex_sign_cooljunk_v4.png`, `tex_cuttingmat_v4.png`)
- **Kid Ceramic Pencil Mug / Cup** (Poly Haven only had ornate antique tea sets / earthenware pots)
- **Boy's Kicked-Off Sneakers, Baseball Cap & Hoodie Slung Over Chair** (Poly Haven only had rubber wellington boots / fisherman's hat)
- **Crooked Wall Posters (Rocket, Dino, Mecha), Crayon Family Drawing, Glow-in-the-Dark Star/Planet Stickers & Doorframe Crayon Height Chart** (`tex_poster_*`, `tex_drawing_family_v4.png`, `tex_stickers_glow_v4.png`, `tex_heightchart_doorframe_v4.png`)
- **Open Pencil Doodle Sketchbook & Face-Down Vintage Kid Comic Spread** (`tex_sketchbook_open_v4.png`, `tex_comic_spread_v4.png`)
- **Toy Xylophone, Wooden Alphabet/Craft Blocks, Leaning Wooden Ruler Parkour Bridge, Wardrobe & Ghibli Outside-Window Vista**
