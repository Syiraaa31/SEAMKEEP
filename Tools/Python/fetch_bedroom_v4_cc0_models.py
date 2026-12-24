#!/usr/bin/env python3
"""
SEAMKEEP Phase 4B-2.5a — Live Poly Haven CC0 3D Model Discovery & Curation Fetcher

Queries the live open Poly Haven API:
  - https://api.polyhaven.com/assets?t=models
  - https://api.polyhaven.com/files/{asset_id}
using the required SEAMKEEP User-Agent header.

Modes:
  --discover   Fetch full live Poly Haven model catalog and print bedroom-friendly candidates by category.
  --fetch      Download curated CC0 models (1k gltf + textures) into Tools/Blender/Seamkeep/BedroomV4/CC0_Raw/
               with strict <= 1024px texture clamping via Pillow, and save raw metadata for Blender normalization.
"""

from __future__ import annotations

import argparse
import json
import os
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path
from typing import Any

from PIL import Image

PROJECT_ROOT = Path(__file__).resolve().parents[2]
RAW_CACHE_DIR = PROJECT_ROOT / "Tools" / "Blender" / "Seamkeep" / "BedroomV4" / "CC0_Raw"
CATALOG_CACHE = RAW_CACHE_DIR / "polyhaven_models_catalog.json"
MANIFEST_OUT = RAW_CACHE_DIR / "curated_manifest.json"

USER_AGENT = "SEAMKEEP/0.4 (Unity 6 handcrafted diorama room; CC0 model curation)"
API_MODELS_URL = "https://api.polyhaven.com/assets?t=models"
API_FILES_URL = "https://api.polyhaven.com/files/{asset_id}"

TARGET_CATEGORIES = {
    "furniture",
    "lighting",
    "containers",
    "decor",
    "office",
    "nature",
    "apparel",
    "electronics",
    "leisure",
    "tools",
    "props",
    "indoor",
    "seating",
    "table",
    "plants",
    "books",
}

EXCLUDE_KEYWORDS = {
    "skull", "weapon", "sword", "axe", "gun", "rifle", "pistol", "grenade", "bomb",
    "coffin", "grave", "tomb", "blood", "medieval", "dungeon", "torture", "zombie",
    "ruined", "rubble", "corpse", "concrete", "barrier", "dumpster", "trash_container",
    "barricade", "car_", "truck", "tank", "cannon", "cannonball", "anvil", "guillotine",
    "industrial_pipe", "oil_drum", "hazmat", "fire_hydrant", "street_", "road_",
    "traffic", "manhole", "sewer", "boulder", "cliff", "rock_", "tree_stump",
}

# Verified curated selection from live https://api.polyhaven.com/assets?t=models
# Coherently scaled for Syira's 7-10yo boy bedroom at SEAMKEEP 10x Toy Scale (1 real m = 10 UU; SK_SeamDoll = 1.40 UU)
CURATED_MODELS: list[dict[str, Any]] = [
    {
        "asset_id": "painted_wooden_chair_01",
        "slot": "CC0_Chair_Study",
        "role": "Wooden study chair (seat ~3.20 UU matching 4.65 UU desk)",
        "zone": "Zone 3 — Study & Robot Desk",
        "target_height_uu": 6.50,
        "max_tris": 10000,
    },
    {
        "asset_id": "wooden_stool_02",
        "slot": "CC0_Stool_Wooden",
        "role": "Wooden step stool (floor-to-chair/bed parkour bridge)",
        "zone": "Zone 1 / Zone 3 — Parkour Bridge",
        "target_height_uu": 2.20,
        "max_tris": 4500,
    },
    {
        "asset_id": "painted_wooden_nightstand",
        "slot": "CC0_Nightstand_Painted",
        "role": "Bedside nightstand (top 2.85 UU between bookstack & bed)",
        "zone": "Zone 2 — Bed & Nightstand",
        "target_height_uu": 2.85,
        "max_tris": 8000,
    },
    {
        "asset_id": "potted_plant_01",
        "slot": "CC0_Plant_Terracotta",
        "role": "Terracotta potted floor houseplant with organic leaves",
        "zone": "Zone 5 — Window Corner",
        "target_height_uu": 5.80,
        "max_tris": 12000,
    },
    {
        "asset_id": "potted_plant_04",
        "slot": "CC0_Plant_Succulent",
        "role": "Small ceramic potted succulent/aloe for desk or windowsill",
        "zone": "Zone 3 / Zone 5 — Desk / Sill",
        "target_height_uu": 2.10,
        "max_tris": 5500,
    },
    {
        "asset_id": "desk_lamp_arm_01",
        "slot": "CC0_Lamp_DeskArm",
        "role": "Articulated swing-arm desk lamp (light beacon & thread anchor)",
        "zone": "Zone 3 — Study & Robot Desk",
        "target_height_uu": 4.20,
        "max_tris": 7500,
    },
    {
        "asset_id": "modern_ceiling_lamp_01",
        "slot": "CC0_Lamp_CeilingPendant",
        "role": "Warm rounded ceiling pendant lamp fixture",
        "zone": "Room Shell — Ceiling Center",
        "target_height_uu": 4.00,
        "max_tris": 4500,
    },
    {
        "asset_id": "book_encyclopedia_set_01",
        "slot": "CC0_Books_Encyclopedia",
        "role": "Hardcover encyclopedia book row for bookshelf & climb stacks",
        "zone": "Zone 4 / Zone 5 — Bookshelf & Steps",
        "target_height_uu": 2.20,
        "max_tris": 4500,
    },
    {
        "asset_id": "gamepad",
        "slot": "CC0_Toy_Gamepad",
        "role": "Classic retro game controller with coiled cord on rug/desk (true 10x scale)",
        "zone": "Zone 1 / Zone 3 — Play Rug & Desk",
        "max_tris": 4500,
    },
    {
        "asset_id": "stationery_supplies",
        "slot": "CC0_Desk_Stationery",
        "role": "Pencils, pens & masking tape set for drawing corner",
        "zone": "Zone 3 — Study & Robot Desk",
        "target_max_dim_uu": 3.40,
        "max_tris": 4000,
    },
    {
        "asset_id": "cardboard_box_01",
        "slot": "CC0_Box_Cardboard",
        "role": "Corrugated cardboard storage box for fort & climb steps",
        "zone": "Zone 2 / Zone 4 — Under-Bed & Steps",
        "target_height_uu": 2.60,
        "max_tris": 3500,
    },
    {
        "asset_id": "wooden_crate_02",
        "slot": "CC0_Crate_Wooden",
        "role": "Wooden storage trunk/crate for toys & scrap bins",
        "zone": "Zone 1 / Zone 4 — Toy Arena & Steps",
        "target_height_uu": 2.60,
        "max_tris": 5500,
    },
    {
        "asset_id": "wicker_basket_02",
        "slot": "CC0_Basket_Wicker",
        "role": "Handwoven rattan storage basket for toys/laundry corner",
        "zone": "Zone 4 — Wardrobe Corner",
        "target_height_uu": 2.80,
        "max_tris": 8000,
    },
    {
        "asset_id": "alarm_clock_01",
        "slot": "CC0_Clock_Alarm",
        "role": "Retro bedside alarm clock (doll-sized landmark)",
        "zone": "Zone 2 — Nightstand",
        "target_height_uu": 1.45,
        "max_tris": 4500,
    },
    {
        "asset_id": "standing_picture_frame_02",
        "slot": "CC0_Frame_Standing",
        "role": "Warm wooden standing photo frame for shelf/nightstand",
        "zone": "Zone 2 / Zone 3 — Nightstand & Shelf",
        "target_height_uu": 2.10,
        "max_tris": 3000,
    },
    {
        "asset_id": "throw_pillows_01",
        "slot": "CC0_Pillow_Throw",
        "role": "Sculpted soft cloth throw pillows for bed & Under-Bed Base",
        "zone": "Zone 2 — Bed & Under-Bed Base",
        "target_max_dim_uu": 4.60,
        "max_tris": 6000,
    },
    {
        "asset_id": "rubber_duck_toy",
        "slot": "CC0_Toy_RubberDuck",
        "role": "Classic rubber duck toy (Syira's cute kid side)",
        "zone": "Zone 1 / Zone 4 — Shelf & Toy Arena",
        "target_height_uu": 1.15,
        "max_tris": 3000,
    },
    {
        "asset_id": "football",
        "slot": "CC0_Toy_Football",
        "role": "Inflated soccer ball kicked beside play rug (Syira's cool kid side)",
        "zone": "Zone 1 — Toy Arena Floor",
        "target_height_uu": 2.15,
        "max_tris": 4500,
        "exclude_mesh_tokens": ["deflated"],
    },
]


def api_get_json(url: str, retries: int = 3) -> dict[str, Any]:
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT, "Accept": "application/json"})
    last_err: Exception | None = None
    for attempt in range(retries):
        try:
            with urllib.request.urlopen(req, timeout=30) as resp:
                return json.loads(resp.read().decode("utf-8"))
        except Exception as exc:
            last_err = exc
            time.sleep(1.0 + attempt)
    raise RuntimeError(f"Failed GET {url}: {last_err}")


def download_file(url: str, dest: Path, retries: int = 3) -> None:
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 0:
        return
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    last_err: Exception | None = None
    for attempt in range(retries):
        try:
            with urllib.request.urlopen(req, timeout=60) as resp:
                data = resp.read()
            tmp = dest.with_suffix(dest.suffix + ".tmp")
            tmp.write_bytes(data)
            tmp.replace(dest)
            return
        except Exception as exc:
            last_err = exc
            time.sleep(1.0 + attempt)
    raise RuntimeError(f"Failed download {url} -> {dest}: {last_err}")


def clamp_image_to_1024(path: Path) -> tuple[int, int]:
    """Ensure every downloaded texture file is strictly <= 1024px on disk before entering Blender/Unity."""
    ext = path.suffix.lower()
    if ext not in {".png", ".jpg", ".jpeg", ".webp", ".tif", ".tiff"}:
        return (0, 0)
    with Image.open(path) as img:
        w, h = img.size
        if max(w, h) > 1024:
            scale = 1024.0 / float(max(w, h))
            nw = max(1, int(round(w * scale)))
            nh = max(1, int(round(h * scale)))
            resized = img.resize((nw, nh), Image.Resampling.LANCZOS)
            resized.save(path)
            return (nw, nh)
        return (w, h)


def is_clean_candidate(asset_id: str, meta: dict[str, Any]) -> bool:
    aid = asset_id.lower()
    name = str(meta.get("name", "")).lower()
    tags = {str(t).lower() for t in meta.get("tags", [])}
    cats = {str(c).lower() for c in meta.get("categories", [])}
    blob = aid + " " + name + " " + " ".join(tags)
    for bad in EXCLUDE_KEYWORDS:
        if bad in blob:
            return False
    if cats & TARGET_CATEGORIES:
        return True
    return False


def cmd_discover(force_refresh: bool = False) -> None:
    RAW_CACHE_DIR.mkdir(parents=True, exist_ok=True)
    if force_refresh or not CATALOG_CACHE.exists():
        print(f"[PolyHaven] Querying live catalog: {API_MODELS_URL}")
        catalog = api_get_json(API_MODELS_URL)
        CATALOG_CACHE.write_text(json.dumps(catalog, indent=2), encoding="utf-8")
    else:
        catalog = json.loads(CATALOG_CACHE.read_text(encoding="utf-8"))

    print(f"[PolyHaven] Total live models in API: {len(catalog)}")

    # Group clean candidates by primary category
    by_cat: dict[str, list[tuple[str, str, list[str], list[str]]]] = {}
    for asset_id, meta in sorted(catalog.items()):
        if not is_clean_candidate(asset_id, meta):
            continue
        cats = [str(c) for c in meta.get("categories", [])]
        tags = [str(t) for t in meta.get("tags", [])]
        name = str(meta.get("name", asset_id))
        primary = cats[0] if cats else "other"
        by_cat.setdefault(primary, []).append((asset_id, name, cats, tags))

    for cat in sorted(by_cat.keys()):
        items = by_cat[cat]
        print(f"\n=== CATEGORY: {cat} ({len(items)}) ===")
        for aid, name, cats, tags in items:
            tag_str = ", ".join(tags[:6])
            print(f"  {aid:38s} | {name:34s} | cats={','.join(cats)} | tags={tag_str}")


def extract_model_entry(files_json: dict[str, Any]) -> tuple[str, str, dict[str, Any]]:
    """Select the 1k gltf payload (or fallback to blend if gltf absent — textures always clamped <= 1024px!)."""
    for fmt in ("gltf", "blend"):
        block = files_json.get(fmt) or {}
        for res in ("1k", "2k", "4k"):
            if res in block and fmt in block[res]:
                return fmt, res, block[res][fmt]
    raise RuntimeError(f"No gltf or blend block found in files JSON (keys={list(files_json.keys())})")


def cmd_fetch(only_ids: set[str] | None = None) -> None:
    if not CURATED_MODELS:
        raise SystemExit("CURATED_MODELS is empty. Run --discover first and populate curated models.")

    RAW_CACHE_DIR.mkdir(parents=True, exist_ok=True)
    if not CATALOG_CACHE.exists():
        catalog = api_get_json(API_MODELS_URL)
        CATALOG_CACHE.write_text(json.dumps(catalog, indent=2), encoding="utf-8")
    else:
        catalog = json.loads(CATALOG_CACHE.read_text(encoding="utf-8"))

    manifest_items: list[dict[str, Any]] = []
    for spec in CURATED_MODELS:
        aid = spec["asset_id"]
        if only_ids and aid not in only_ids:
            continue
        if aid not in catalog:
            raise RuntimeError(f"Curated asset_id '{aid}' not present in live Poly Haven catalog!")

        meta = catalog[aid]
        authors_raw = meta.get("authors", {})
        authors = list(authors_raw.keys()) if isinstance(authors_raw, dict) else [str(authors_raw)]

        print(f"\n[Fetch] {aid} ({meta.get('name', aid)}) by {', '.join(authors)}")
        files_json = api_get_json(API_FILES_URL.format(asset_id=aid))
        fmt_used, res_used, model_info = extract_model_entry(files_json)

        asset_dir = RAW_CACHE_DIR / aid
        asset_dir.mkdir(parents=True, exist_ok=True)

        model_url = model_info["url"]
        model_name = Path(model_url).name
        model_dest = asset_dir / model_name
        download_file(model_url, model_dest)

        includes = model_info.get("include") or {}
        downloaded_textures: list[dict[str, Any]] = []
        for rel_path, inc_info in includes.items():
            inc_url = inc_info["url"]
            inc_dest = asset_dir / rel_path
            download_file(inc_url, inc_dest)
            dims = clamp_image_to_1024(inc_dest)
            if dims != (0, 0):
                downloaded_textures.append({"rel_path": rel_path, "width": dims[0], "height": dims[1]})
                print(f"  tex ({fmt_used}/{res_used}): {rel_path} -> {dims[0]}x{dims[1]}")

        manifest_items.append({
            "asset_id": aid,
            "name": meta.get("name", aid),
            "authors": authors,
            "license": "CC0",
            "page_url": f"https://polyhaven.com/a/{aid}",
            "categories": meta.get("categories", []),
            "tags": meta.get("tags", []),
            "source_format": fmt_used,
            "resolution_downloaded": res_used,
            "model_path": str(model_dest.relative_to(PROJECT_ROOT)).replace("\\", "/"),
            "gltf_path": str(model_dest.relative_to(PROJECT_ROOT)).replace("\\", "/"),
            "textures": downloaded_textures,
            "slot": spec["slot"],
            "role": spec["role"],
            "zone": spec["zone"],
            "target_height_uu": spec.get("target_height_uu"),
            "target_max_dim_uu": spec.get("target_max_dim_uu"),
            "max_tris": spec.get("max_tris", 6000),
            "yaw_offset_deg": spec.get("yaw_offset_deg", 0.0),
            "exclude_mesh_tokens": spec.get("exclude_mesh_tokens", []),
        })
        time.sleep(0.25)

    MANIFEST_OUT.write_text(json.dumps({"models": manifest_items}, indent=2), encoding="utf-8")
    print(f"\n[PolyHaven] Done! Saved {len(manifest_items)} curated model manifests to {MANIFEST_OUT}")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--discover", action="store_true", help="Query live Poly Haven model catalog")
    parser.add_argument("--refresh", action="store_true", help="Force refresh cached catalog JSON")
    parser.add_argument("--fetch", action="store_true", help="Download curated CC0 models")
    parser.add_argument("--only", nargs="*", help="Optional subset of asset_ids to fetch")
    args = parser.parse_args()

    if args.discover:
        cmd_discover(force_refresh=args.refresh)
    elif args.fetch:
        cmd_fetch(set(args.only) if args.only else None)
    else:
        parser.print_help()


if __name__ == "__main__":
    main()
