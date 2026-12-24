#!/usr/bin/env python3
"""
Composites the labeled 6x3 visual contact sheet QA_Reports/phase4b25a_cc0_catalog.png
from Blender's 3/4 studio thumbnails + cc0_catalog_metadata.json.
"""

from __future__ import annotations

import json
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

PROJECT_ROOT = Path(__file__).resolve().parents[2]
META_PATH = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Art" / "Models" / "BedroomV4" / "CC0" / "cc0_catalog_metadata.json"
OUT_PATH = PROJECT_ROOT / "QA_Reports" / "phase4b25a_cc0_catalog.png"


def load_font(size: int, bold: bool = True) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    names = ("segoeuib.ttf", "arialbd.ttf", "DejaVuSans-Bold.ttf") if bold else ("segoeui.ttf", "arial.ttf", "DejaVuSans.ttf")
    for n in names:
        try:
            return ImageFont.truetype(n, size)
        except OSError:
            continue
    return ImageFont.load_default()


def main() -> None:
    data = json.loads(META_PATH.read_text(encoding="utf-8"))
    models = data.get("models", [])
    if not models:
        raise SystemExit("No models found in cc0_catalog_metadata.json")

    cols = 6 if len(models) >= 13 else 4
    rows = math.ceil(len(models) / cols)
    cell_w, cell_h = 436, 420
    pad = 16
    header_h = 84
    sheet_w = cols * cell_w + (cols + 1) * pad
    sheet_h = header_h + rows * cell_h + (rows + 1) * pad

    total_tris = sum(int(m["final_tris"]) for m in models)
    sheet = Image.new("RGB", (sheet_w, sheet_h), (34, 32, 30))
    d = ImageDraw.Draw(sheet)

    d.text(
        (sheet_w // 2, 32),
        f"SEAMKEEP Phase 4B-2.5a — Curated Poly Haven CC0 3D Model Catalog ({len(models)} Normalized 10x FBXs)",
        fill=(242, 234, 218),
        font=load_font(28, bold=True),
        anchor="mm",
    )
    d.text(
        (sheet_w // 2, 64),
        f"Total CC0 Footprint: {total_tris:,} tris (Budget: 150k-350k room) | All textures <= 1024px | Pivot: Bottom Y=0 | -Z Forward / Y Up",
        fill=(206, 186, 152),
        font=load_font(18, bold=False),
        anchor="mm",
    )

    f_title = load_font(17, bold=True)
    f_sub = load_font(14, bold=False)

    for idx, m in enumerate(models):
        r = idx // cols
        c = idx % cols
        x0 = pad + c * (cell_w + pad)
        y0 = header_h + pad + r * (cell_h + pad)
        d.rounded_rectangle([x0, y0, x0 + cell_w, y0 + cell_h], radius=10, fill=(52, 48, 44), outline=(92, 84, 74), width=2)

        thumb_p = PROJECT_ROOT / m["thumb_path"]
        if thumb_p.exists():
            im = Image.open(thumb_p).convert("RGB")
            im.thumbnail((cell_w - 16, 336), Image.Resampling.LANCZOS)
            tx = x0 + (cell_w - im.width) // 2
            ty = y0 + 8 + (336 - im.height) // 2
            sheet.paste(im, (tx, ty))

        dims = m["final_dims_uu"]
        d.text(
            (x0 + cell_w // 2, y0 + 362),
            f"{idx + 1}. {m['slot']} ({m['asset_id']})",
            fill=(245, 238, 224),
            font=f_title,
            anchor="mm",
        )
        d.text(
            (x0 + cell_w // 2, y0 + 388),
            f"{m['final_tris']:,} tris | {dims[0]:.1f}x{dims[1]:.1f}x{dims[2]:.1f} UU",
            fill=(208, 188, 150),
            font=f_sub,
            anchor="mm",
        )

    OUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(OUT_PATH)
    print(f"[Catalog] Saved CC0 contact sheet: {OUT_PATH} ({sheet_w}x{sheet_h})")


if __name__ == "__main__":
    main()
