#!/usr/bin/env python3
"""Fetch curated CC0 2K PBR textures from the official Poly Haven API.

Downloads Diffuse (2k), nor_gl (2k, OpenGL normal map for Unity), and Rough (2k)
for each slot into Assets/_Project/Seamkeep/Art/Textures/CC0/<slot>/, converts
Rough into a Unity URP Lit _MetallicGlossMap (mask_urp.png), writes
SOURCES_CC0.md, and renders QA_Reports/cc0_textures_preview.png.
"""

from __future__ import annotations

import argparse
import datetime as dt
import json
import sys
import tempfile
import urllib.error
import urllib.request
from pathlib import Path
from typing import Any

from PIL import Image, ImageDraw, ImageFont, ImageStat

API_ASSETS_URL = "https://api.polyhaven.com/assets?t=textures"
API_FILES_URL = "https://api.polyhaven.com/files/{asset_id}"
ASSET_PAGE_URL = "https://polyhaven.com/a/{asset_id}"
USER_AGENT = "SeamkeepCC0Fetcher/1.0 (+https://polyhaven.com; Unity 6 URP texture pipeline)"

DEFAULT_RESOLUTION = "2k"
RESOLUTION_PX: dict[str, int] = {"1k": 1024, "2k": 2048, "4k": 4096}
OUT_ROOT = Path("Assets/_Project/Seamkeep/Art/Textures/CC0")
SOURCES_MD = OUT_ROOT / "SOURCES_CC0.md"
PREVIEW_PNG = Path("QA_Reports/cc0_textures_preview.png")

# Curated defaults for a warm, calm, cozy diorama (no busy checkerboards or cracked concrete)
CURATED_SLOTS: dict[str, dict[str, str]] = {
    "Floor_WarmOak": {
        "asset_id": "laminate_floor_02",
        "description": "Calm, warm light/medium oak wood planks with low visual noise and natural grain.",
    },
    "Wood_Furniture": {
        "asset_id": "walnut_veneer",
        "description": "Warm walnut / smooth natural furniture wood with subtle straight grain.",
    },
    "Fabric_Linen": {
        "asset_id": "cotton_jersey",
        "description": "Soft neutral/warm woven cotton/linen fabric for bedding, rug, and cloth props.",
    },
    "Wall_Plaster": {
        "asset_id": "beige_wall_001",
        "description": "Soft, calm warm matte plaster with subtle surface tooth.",
    },
}

# Map keys in Poly Haven files API -> (preferred key names, local base filename)
MAP_SPECS: list[tuple[str, tuple[str, ...], str]] = [
    ("Diffuse", ("Diffuse", "diff", "albedo", "col"), "diffuse_2k"),
    ("nor_gl", ("nor_gl",), "nor_gl_2k"),
    ("Rough", ("Rough", "rough", "roughness"), "rough_2k"),
]


def http_get_bytes(url: str, timeout: int = 60) -> bytes:
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.read()


def http_get_json(url: str, timeout: int = 30) -> dict[str, Any]:
    raw = http_get_bytes(url, timeout=timeout)
    return json.loads(raw.decode("utf-8"))


def pick_format_entry(res_dict: dict[str, Any]) -> tuple[str, dict[str, Any]]:
    """Prefer PNG for lossless PBR data, fall back to JPG."""
    for fmt in ("png", "jpg"):
        if fmt in res_dict and isinstance(res_dict[fmt], dict) and "url" in res_dict[fmt]:
            return fmt, res_dict[fmt]
    raise KeyError(f"No supported format (png/jpg) found. Available: {list(res_dict.keys())}")


def resolve_map_url(files_json: dict[str, Any], candidates: tuple[str, ...], resolution: str) -> tuple[str, str, str, int]:
    """Return (api_map_key, ext, url, expected_size) for the requested resolution."""
    for key in candidates:
        if key not in files_json:
            continue
        map_obj = files_json[key]
        if not isinstance(map_obj, dict):
            continue
        if resolution not in map_obj:
            raise KeyError(
                f"Map '{key}' missing resolution '{resolution}'. Available: {list(map_obj.keys())}"
            )
        ext, entry = pick_format_entry(map_obj[resolution])
        return key, ext, entry["url"], int(entry.get("size", 0))
    raise KeyError(
        f"None of map keys {candidates} found. Available keys: {list(files_json.keys())}"
    )


def _to_grayscale_8bit(img: Image.Image) -> Image.Image:
    """Convert 8-bit, RGB, or 16-bit grayscale images cleanly into 8-bit 'L'."""
    if img.mode in ("I;16", "I;16L", "I;16B", "I;16N", "I"):
        return img.point(lambda p: p * (1.0 / 257.0)).convert("L")
    if img.mode == "F":
        return img.point(lambda p: p * 255.0).convert("L")
    return img.convert("L")


def enforce_pot(img: Image.Image, target_px: int) -> tuple[Image.Image, str]:
    """Enforce exact square power-of-two dimensions (lossless center-crop if slightly larger)."""
    w, h = img.size
    if (w, h) == (target_px, target_px):
        return img, "exact"
    if w >= target_px and h >= target_px and (w - target_px) <= 16 and (h - target_px) <= 16:
        left = (w - target_px) // 2
        top = (h - target_px) // 2
        return img.crop((left, top, left + target_px, top + target_px)), f"cropped {w}x{h}->{target_px}x{target_px}"
    return img.resize((target_px, target_px), Image.Resampling.LANCZOS), f"resized {w}x{h}->{target_px}x{target_px}"


def enforce_pot_file(path: Path, target_px: int) -> str:
    """Enforce exact POT dimensions on an image file in place when needed."""
    with Image.open(path) as img:
        out_img, action = enforce_pot(img, target_px)
        if action != "exact":
            out_img.save(path)
    return action


def convert_rough_to_urp_mask(
    rough_path: Path,
    mask_path: Path,
    target_px: int,
) -> tuple[float, float, str]:
    """Convert a grayscale roughness map to a Unity URP Lit _MetallicGlossMap.

    URP Lit expects Metallic in R (0 for dielectrics) and Smoothness in A
    (1 - Roughness). G and B are unused and kept at 0.
    Returns (mean_roughness_0_1, mean_smoothness_0_1, pot_action).
    """
    with Image.open(rough_path) as img:
        rough_l = _to_grayscale_8bit(img)
        rough_l, pot_action = enforce_pot(rough_l, target_px)
        mean_rough = ImageStat.Stat(rough_l).mean[0] / 255.0
        smooth_l = rough_l.point(lambda p: 255 - p)
        mean_smooth = ImageStat.Stat(smooth_l).mean[0] / 255.0
        zero = Image.new("L", rough_l.size, 0)
        mask_rgba = Image.merge("RGBA", (zero, zero, zero, smooth_l))
        mask_rgba.save(mask_path, format="PNG")
    return mean_rough, mean_smooth, pot_action


def load_font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for font_name in ("arial.ttf", "segoeui.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(font_name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def build_contact_sheet(records: list[dict[str, Any]], output_path: Path) -> None:
    """Render all 4 diffuse tiles side-by-side into a single preview PNG."""
    tile_size = 512
    pad = 28
    header_h = 84
    label_h = 88
    footer_h = 40

    cols = len(records)
    width = pad + cols * (tile_size + pad)
    height = header_h + tile_size + label_h + footer_h

    canvas = Image.new("RGB", (width, height), (245, 241, 234))
    draw = ImageDraw.Draw(canvas)

    font_title = load_font(28)
    font_sub = load_font(16)
    font_slot = load_font(20)
    font_meta = load_font(15)

    draw.text(
        (pad, 18),
        "Seamkeep — CC0 2K Texture Preview (Poly Haven Diffuse Tiles)",
        fill=(48, 39, 32),
        font=font_title,
    )
    draw.text(
        (pad, 52),
        f"Generated {dt.datetime.now(dt.timezone.utc).strftime('%Y-%m-%d %H:%M UTC')}  |  "
        "Maps per slot: Diffuse (2k), nor_gl (2k), Rough (2k) -> mask_urp.png (RGB=0, A=255-Rough)",
        fill=(102, 88, 76),
        font=font_sub,
    )

    for idx, rec in enumerate(records):
        x = pad + idx * (tile_size + pad)
        y = header_h

        # Subtle frame
        draw.rectangle(
            [x - 2, y - 2, x + tile_size + 1, y + tile_size + 1],
            outline=(196, 186, 173),
            width=2,
        )

        with Image.open(rec["diffuse_path"]) as diff_img:
            tile = diff_img.convert("RGB").resize((tile_size, tile_size), Image.Resampling.LANCZOS)
            canvas.paste(tile, (x, y))

        ty = y + tile_size + 12
        draw.text((x, ty), rec["slot"], fill=(48, 39, 32), font=font_slot)
        draw.text((x, ty + 28), f"ID: {rec['asset_id']}", fill=(86, 72, 60), font=font_meta)
        draw.text(
            (x, ty + 50),
            f"Rough avg: {rec['mean_rough']:.2f}  |  Smooth avg: {rec['mean_smooth']:.2f}",
            fill=(112, 98, 86),
            font=font_meta,
        )

    draw.text(
        (pad, height - footer_h + 10),
        "All assets sourced from Poly Haven under CC0 1.0 Universal (Public Domain). See Assets/_Project/Seamkeep/Art/Textures/CC0/SOURCES_CC0.md",
        fill=(112, 98, 86),
        font=font_meta,
    )

    output_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(output_path, format="PNG")


def write_sources_md(records: list[dict[str, Any]], output_path: Path) -> None:
    timestamp = dt.datetime.now(dt.timezone.utc).strftime("%Y-%m-%d %H:%M UTC")
    lines = [
        "# CC0 Texture Sources — Seamkeep",
        "",
        f"Fetched: {timestamp} via official Poly Haven API (`{API_ASSETS_URL}`, `https://api.polyhaven.com/files/<id>`).",
        "",
        "## License",
        "",
        "All assets below are hosted on [Poly Haven](https://polyhaven.com/) and released under **CC0 1.0 Universal (Public Domain Dedication)**.",
        "No attribution is legally required, though this log records exact asset IDs, authors, and map conversions for traceability.",
        "",
        "## Unity URP Lit Packing Note",
        "",
        "Each slot includes `mask_urp.png` generated from the downloaded 2K `Rough` map:",
        "- `R = 0`, `G = 0`, `B = 0` (non-metallic dielectric)",
        "- `A = 255 - Roughness` (Unity URP Lit Smoothness channel in `_MetallicGlossMap`)",
        "- Normal maps use **`nor_gl`** (OpenGL convention, matching Unity's Y+ green channel).",
        "- All active textures are enforced to exact square Power-of-Two dimensions (`2048x2048`) for clean BC7/DXT5 GPU block compression.",
        "- Raw `rough_2k.png` files are processed in a temporary folder outside `Assets/` and not retained inside the Unity project.",
        "",
        "### Sprint 2 Material Setup Reminder",
        "",
        "- Dial down the URP Lit `_Smoothness` multiplier on:",
        "  - `Floor_WarmOak`: **`~0.55`** (satin oak floor, avoids plastic glare)",
        "  - `Wall_Plaster`: **`~0.45`** (calm matte plaster, avoids glossy sheen)",
        "",
        "## Slot Summary",
        "",
        "| Slot | Poly Haven ID | Display Name | Authors | Resolution | Avg Rough | Avg Smooth | License |",
        "| :--- | :--- | :--- | :--- | :--- | :---: | :---: | :--- |",
    ]
    for rec in records:
        authors = ", ".join(rec["authors"]) if rec["authors"] else "Poly Haven"
        lines.append(
            f"| `{rec['slot']}` | [`{rec['asset_id']}`]({ASSET_PAGE_URL.format(asset_id=rec['asset_id'])}) "
            f"| {rec['name']} | {authors} | {rec['resolution']} "
            f"| {rec['mean_rough']:.2f} | {rec['mean_smooth']:.2f} | CC0 1.0 |"
        )

    lines.append("")
    lines.append("## Detailed Files")
    lines.append("")
    for rec in records:
        lines.append(f"### `{rec['slot']}` — `{rec['asset_id']}`")
        lines.append(f"- **Description:** {rec['description']}")
        lines.append(f"- **Poly Haven Page:** {ASSET_PAGE_URL.format(asset_id=rec['asset_id'])}")
        lines.append(f"- **API Metadata:** {API_FILES_URL.format(asset_id=rec['asset_id'])}")
        lines.append(f"- **Categories:** {', '.join(rec['categories']) or 'n/a'}")
        lines.append("- **Files (active Unity maps only):**")
        for f_label, f_path, f_key in rec["files"]:
            lines.append(f"  - `{f_path.name}` ({f_label}, API key: `{f_key}`, `{rec['pot_px']}x{rec['pot_px']}`)")
        lines.append(f"  - `mask_urp.png` (generated URP `_MetallicGlossMap`: RGB=0, A=255-Rough, `{rec['pot_px']}x{rec['pot_px']}`)")
        lines.append("")

    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text("\n".join(lines), encoding="utf-8")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--resolution",
        default=DEFAULT_RESOLUTION,
        choices=("1k", "2k", "4k"),
        help="Texture resolution to download (default: 2k).",
    )
    parser.add_argument(
        "--slot",
        action="append",
        default=[],
        metavar="SLOT=ASSET_ID",
        help="Override a slot's Poly Haven asset ID (repeatable).",
    )
    parser.add_argument(
        "--force",
        action="store_true",
        help="Re-download files even if already present on disk.",
    )
    parser.add_argument(
        "--out-root",
        type=Path,
        default=OUT_ROOT,
        help=f"Output root directory (default: {OUT_ROOT}).",
    )
    parser.add_argument(
        "--preview",
        type=Path,
        default=PREVIEW_PNG,
        help=f"Preview contact sheet output path (default: {PREVIEW_PNG}).",
    )
    return parser.parse_args()


def main() -> int:
    args = parse_args()

    slot_config = {k: dict(v) for k, v in CURATED_SLOTS.items()}
    for override in args.slot:
        if "=" not in override:
            print(f"ERROR: --slot must be SLOT=ASSET_ID, got: {override}", file=sys.stderr)
            return 2
        slot_name, asset_id = override.split("=", 1)
        slot_name = slot_name.strip()
        asset_id = asset_id.strip()
        if slot_name not in slot_config:
            print(f"ERROR: Unknown slot '{slot_name}'. Valid: {list(slot_config.keys())}", file=sys.stderr)
            return 2
        slot_config[slot_name]["asset_id"] = asset_id

    print(f"Querying Poly Haven texture catalog: {API_ASSETS_URL}")
    catalog = http_get_json(API_ASSETS_URL)
    print(f"Catalog loaded ({len(catalog)} textures).")

    target_px = RESOLUTION_PX[args.resolution]
    records: list[dict[str, Any]] = []

    with tempfile.TemporaryDirectory(prefix="seamkeep_rough_") as tmp_dir_str:
        tmp_dir = Path(tmp_dir_str)

        for slot_name, cfg in slot_config.items():
            asset_id = cfg["asset_id"]
            if asset_id not in catalog:
                print(f"ERROR: Asset ID '{asset_id}' not found in Poly Haven textures catalog.", file=sys.stderr)
                return 1

            meta = catalog[asset_id]
            slot_dir: Path = args.out_root / slot_name
            slot_dir.mkdir(parents=True, exist_ok=True)

            print(f"\n[{slot_name}] Fetching file manifest for '{asset_id}' ({meta.get('name', asset_id)})...")
            files_json = http_get_json(API_FILES_URL.format(asset_id=asset_id))

            downloaded_files: list[tuple[str, Path, str]] = []
            diffuse_path: Path | None = None
            rough_tmp_path: Path | None = None

            for label, key_candidates, base_name in MAP_SPECS:
                api_key, ext, url, expected_size = resolve_map_url(files_json, key_candidates, args.resolution)
                target_base = base_name.replace("2k", args.resolution)

                if label == "Rough":
                    # Process raw roughness strictly outside Assets/ so Unity never imports unused maps.
                    rough_tmp_path = tmp_dir / f"{slot_name}_{target_base}.{ext}"
                    legacy_rough = slot_dir / f"{target_base}.{ext}"
                    if legacy_rough.exists() and not args.force:
                        print(f"  - Rough: reading existing {legacy_rough.name} (will remove from Assets/)")
                        rough_tmp_path.write_bytes(legacy_rough.read_bytes())
                    else:
                        print(f"  - Rough: downloading {api_key} ({args.resolution} {ext}) to temp dir")
                        rough_tmp_path.write_bytes(http_get_bytes(url, timeout=120))
                    continue

                target_path = slot_dir / f"{target_base}.{ext}"
                if target_path.exists() and not args.force:
                    print(f"  - {label}: cached ({target_path.name})")
                else:
                    print(f"  - {label}: downloading {api_key} ({args.resolution} {ext}) -> {target_path.name}")
                    data = http_get_bytes(url, timeout=120)
                    target_path.write_bytes(data)
                    print(f"    saved {len(data):,} bytes")

                pot_action = enforce_pot_file(target_path, target_px)
                if pot_action != "exact":
                    print(f"    POT enforced: {pot_action}")

                downloaded_files.append((label, target_path, api_key))
                if label == "Diffuse":
                    diffuse_path = target_path

            assert diffuse_path is not None and rough_tmp_path is not None

            mask_path = slot_dir / "mask_urp.png"
            mean_rough, mean_smooth, mask_pot = convert_rough_to_urp_mask(rough_tmp_path, mask_path, target_px)
            pot_note = f", POT {mask_pot}" if mask_pot != "exact" else ""
            print(
                f"  - URP Mask: saved {mask_path.name} ({target_px}x{target_px}{pot_note}, "
                f"avg rough={mean_rough:.2f}, avg smooth={mean_smooth:.2f})"
            )

            # Remove any raw roughness maps inside Assets/ so only active URP maps remain.
            for stale_rough in slot_dir.glob("rough_*"):
                stale_rough.unlink()
                print(f"  - Cleanup: removed unused {stale_rough.name} from Assets/")

            authors_raw = meta.get("authors", {})
            authors = list(authors_raw.keys()) if isinstance(authors_raw, dict) else []
            categories = meta.get("categories", []) if isinstance(meta.get("categories"), list) else []

            records.append(
                {
                    "slot": slot_name,
                    "asset_id": asset_id,
                    "name": meta.get("name", asset_id),
                    "description": cfg["description"],
                    "authors": authors,
                    "categories": categories,
                    "resolution": args.resolution,
                    "pot_px": target_px,
                    "files": downloaded_files,
                    "diffuse_path": diffuse_path,
                    "mask_path": mask_path,
                    "mean_rough": mean_rough,
                    "mean_smooth": mean_smooth,
                }
            )

    sources_path = args.out_root / "SOURCES_CC0.md"
    write_sources_md(records, sources_path)
    print(f"\nWrote license log: {sources_path}")

    build_contact_sheet(records, args.preview)
    print(f"Wrote preview contact sheet: {args.preview}")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except urllib.error.HTTPError as exc:
        print(f"HTTP ERROR {exc.code}: {exc.reason} ({exc.url})", file=sys.stderr)
        raise SystemExit(1)
    except Exception as exc:  # noqa: BLE001
        print(f"ERROR: {exc}", file=sys.stderr)
        raise SystemExit(1)
