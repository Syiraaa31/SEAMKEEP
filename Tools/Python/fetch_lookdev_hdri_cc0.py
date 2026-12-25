#!/usr/bin/env python3
"""Fetch a genuine CC0 warm sunlit afternoon sky/courtyard 2K .hdr from Poly Haven API.

Downloads into Assets/_Project/Seamkeep/Art/Lighting/HDRI/HDRI_SunlitAfternoon_2k.hdr,
analyzes the equirectangular HDR radiance peak (sun azimuth & elevation) for exact
Directional Key Light alignment in Unity, saves a tonemapped preview PNG in QA_Reports/,
and records verified CC0 provenance in Docs/SOURCES_HDRI_CC0.md.
"""

from __future__ import annotations

import argparse
import datetime as dt
import json
import math
import struct
import sys
import urllib.error
import urllib.request
from pathlib import Path
from typing import Any

import numpy as np
from PIL import Image

API_ASSETS_URL = "https://api.polyhaven.com/assets?t=hdris"
API_FILES_URL = "https://api.polyhaven.com/files/{asset_id}"
ASSET_PAGE_URL = "https://polyhaven.com/a/{asset_id}"
USER_AGENT = "SEAMKEEP/0.4 (Unity 6 IBL LookDev)"

PROJECT_ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = PROJECT_ROOT / "Assets/_Project/Seamkeep/Art/Lighting/HDRI"
OUT_HDR = OUT_DIR / "HDRI_SunlitAfternoon_2k.hdr"
SOURCES_MD = PROJECT_ROOT / "Docs/SOURCES_HDRI_CC0.md"
PREVIEW_PNG = PROJECT_ROOT / "QA_Reports/phase4r15a_hdri_preview.png"
META_JSON = PROJECT_ROOT / "QA_Reports/phase4r15a_hdri_meta.json"

# Preferred sunlit warm afternoon pure-sky / open sunlit daylight HDRIs (high dynamic range sun + crisp blue sky)
PREFERRED_IDS = (
    "kloofendal_48d_partly_cloudy_puresky",
    "qwantani_afternoon_puresky",
    "citrus_orchard_road_puresky",
    "syferfontein_18d_clear_puresky",
    "kloofendal_43d_clear_puresky",
    "sunflowers_puresky",
    "kloppenheim_06_puresky",
    "meadow_2",
)

BANNED_KEYWORDS = (
    "night",
    "indoor",
    "studio",
    "warehouse",
    "overcast",
    "cloudy_dark",
    "tunnel",
    "garage",
    "hall",
    "room",
    "church",
    "factory",
    "office",
    "cave",
    "sunset_dark",
    "dusk",
    "twilight",
    "midnight",
    "moon",
)


def http_get_bytes(url: str, timeout: int = 60) -> bytes:
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.read()


def http_get_json(url: str, timeout: int = 30) -> dict[str, Any]:
    return json.loads(http_get_bytes(url, timeout=timeout).decode("utf-8"))


def score_hdri_candidate(asset_id: str, meta: dict[str, Any]) -> float:
    """Rank candidate HDRIs for warm sunlit afternoon sky + blue sky dome."""
    lid = asset_id.lower()
    name = str(meta.get("name", "")).lower()
    cats = [str(c).lower() for c in meta.get("categories", [])]
    tags = [str(t).lower() for t in meta.get("tags", [])]
    blob = " ".join([lid, name] + cats + tags)

    for banned in BANNED_KEYWORDS:
        if banned in blob:
            return -1e6

    # Must be outdoor or sky
    if not any(k in cats for k in ("outdoor", "skies", "nature", "clear", "partly cloudy", "morning-afternoon")):
        return -1e5

    score = 0.0
    if "puresky" in lid or "skies" in cats:
        score += 45.0
    if "morning-afternoon" in cats or "afternoon" in blob:
        score += 30.0
    if "clear" in cats or "partly cloudy" in cats:
        score += 25.0
    if "sun" in tags or "sunny" in blob or "warm" in blob:
        score += 15.0
    if "midday" in cats:
        score += 5.0
    if "high contrast" in cats:
        score += 12.0

    # Prefer bright clear/partly-cloudy sky with clean horizon
    ev_span = float(meta.get("evs_cap", 0) or 0)
    if ev_span >= 14:
        score += 15.0
    elif ev_span >= 10:
        score += 8.0

    # Slight preference for popular battle-tested assets
    dl = float(meta.get("download_count", 0) or 0)
    score += min(15.0, math.log10(max(dl, 10.0)) * 3.0)
    return score


def select_hdri(catalog: dict[str, Any], override_id: str | None) -> tuple[str, dict[str, Any]]:
    if override_id:
        if override_id not in catalog:
            raise KeyError(f"Asset '{override_id}' not found in Poly Haven HDRI catalog.")
        return override_id, catalog[override_id]

    for pid in PREFERRED_IDS:
        if pid in catalog:
            return pid, catalog[pid]

    ranked = sorted(
        ((score_hdri_candidate(aid, meta), aid, meta) for aid, meta in catalog.items()),
        key=lambda x: x[0],
        reverse=True,
    )
    if not ranked or ranked[0][0] < 0:
        raise RuntimeError("No suitable sunlit afternoon HDRI found in Poly Haven catalog.")
    _, best_id, best_meta = ranked[0]
    return best_id, best_meta


def read_radiance_hdr(path: Path) -> np.ndarray:
    """Minimal Radiance .hdr (RGBE + RLE) reader returning float32 (H, W, 3) linear RGB."""
    raw = path.read_bytes()
    pos = 0
    # Skip header lines until blank line
    while pos < len(raw):
        nl = raw.find(b"\n", pos)
        if nl == -1:
            raise ValueError("Malformed HDR header")
        line = raw[pos:nl].strip()
        pos = nl + 1
        if not line:
            break

    nl = raw.find(b"\n", pos)
    res_line = raw[pos:nl].decode("ascii", errors="ignore").strip()
    pos = nl + 1
    tokens = res_line.split()
    # Standard orientation: -Y <height> +X <width>
    height = int(tokens[1])
    width = int(tokens[3])

    data = memoryview(raw)[pos:]
    idx = 0
    rgbe = np.empty((height, width, 4), dtype=np.uint8)

    for y in range(height):
        if idx + 4 > len(data):
            break
        b0, b1, b2, b3 = data[idx], data[idx + 1], data[idx + 2], data[idx + 3]
        if b0 == 2 and b1 == 2 and ((b2 << 8) | b3) == width:
            # New-style adaptive RLE per channel
            idx += 4
            for ch in range(4):
                x = 0
                while x < width:
                    code = data[idx]
                    idx += 1
                    if code > 128:
                        run_len = code - 128
                        val = data[idx]
                        idx += 1
                        rgbe[y, x : x + run_len, ch] = val
                        x += run_len
                    else:
                        run_len = code
                        rgbe[y, x : x + run_len, ch] = np.frombuffer(
                            data[idx : idx + run_len], dtype=np.uint8
                        )
                        idx += run_len
                        x += run_len
        else:
            # Uncompressed scanline
            row_bytes = width * 4
            rgbe[y] = np.frombuffer(data[idx : idx + row_bytes], dtype=np.uint8).reshape(width, 4)
            idx += row_bytes

    rgb = rgbe[:, :, :3].astype(np.float32)
    exp = rgbe[:, :, 3].astype(np.int32)
    scale = np.where(exp > 0, np.ldexp(1.0, exp - (128 + 8)), 0.0).astype(np.float32)
    return rgb * scale[:, :, None]


def analyze_and_preview_hdr(hdr_path: Path, preview_path: Path) -> dict[str, Any]:
    img = read_radiance_hdr(hdr_path)
    h, w, _ = img.shape
    lum = 0.2126 * img[:, :, 0] + 0.7152 * img[:, :, 1] + 0.0722 * img[:, :, 2]

    # Restrict sun search to upper hemisphere (y < h/2)
    upper_lum = lum[: h // 2, :]
    flat_idx = int(np.argmax(upper_lum))
    sun_y, sun_x = divmod(flat_idx, w)
    sun_peak_lum = float(upper_lum[sun_y, sun_x])

    # Equirectangular mapping: u in [0,1], v in [0,1] from top (+90 deg) to bottom (-90 deg)
    u = (sun_x + 0.5) / float(w)
    v = (sun_y + 0.5) / float(h)
    elevation_deg = (0.5 - v) * 180.0
    # Unity Skybox/Panoramic maps u around horizontal azimuth; report u_deg in [0, 360)
    u_deg = u * 360.0

    # Compute sky hemisphere average color vs lower hemisphere bounce color
    sky_avg = img[: h // 2, :, :].mean(axis=(0, 1))
    ground_avg = img[h // 2 :, :, :].mean(axis=(0, 1))

    # ACES-like filmic tonemap preview for visual inspection
    exposed = img * 0.75
    tm = (exposed * (2.51 * exposed + 0.03)) / (exposed * (2.43 * exposed + 0.59) + 0.14)
    srgb = np.clip(tm, 0.0, 1.0) ** (1.0 / 2.2)
    preview_u8 = (srgb * 255.0).astype(np.uint8)
    preview_img = Image.fromarray(preview_u8, mode="RGB").resize((1024, 512), Image.Resampling.LANCZOS)
    preview_path.parent.mkdir(parents=True, exist_ok=True)
    preview_img.save(preview_path, optimize=True)

    return {
        "width": w,
        "height": h,
        "sun_pixel": [int(sun_x), int(sun_y)],
        "sun_u": round(u, 5),
        "sun_v": round(v, 5),
        "sun_u_deg": round(u_deg, 2),
        "sun_elevation_deg": round(elevation_deg, 2),
        "sun_peak_luminance": round(sun_peak_lum, 2),
        "sky_avg_rgb": [round(float(c), 4) for c in sky_avg],
        "ground_avg_rgb": [round(float(c), 4) for c in ground_avg],
    }


def write_sources_md(
    asset_id: str,
    meta: dict[str, Any],
    download_url: str,
    file_size: int,
    stats: dict[str, Any],
) -> None:
    timestamp = dt.datetime.now(dt.timezone.utc).strftime("%Y-%m-%d %H:%M UTC")
    authors_raw = meta.get("authors", {})
    authors = ", ".join(authors_raw.keys()) if isinstance(authors_raw, dict) and authors_raw else "Poly Haven"
    cats = ", ".join(meta.get("categories", [])) or "outdoor, skies"
    tags = ", ".join(meta.get("tags", [])) or "sun, sky"

    lines = [
        "# SEAMKEEP — CC0 HDRI Lighting Provenance (`Docs/SOURCES_HDRI_CC0.md`)",
        "",
        f"Fetched: **{timestamp}** via official Poly Haven API (`{API_ASSETS_URL}`, `https://api.polyhaven.com/files/{asset_id}`).",
        f"User-Agent: `{USER_AGENT}`",
        "",
        "## License",
        "",
        "Released under **CC0 1.0 Universal (Public Domain Dedication)** via [Poly Haven](https://polyhaven.com/).",
        "",
        "## Active LookDev Sunlit Afternoon HDRI",
        "",
        "| Field | Value |",
        "| :--- | :--- |",
        f"| **Poly Haven Asset ID** | [`{asset_id}`]({ASSET_PAGE_URL.format(asset_id=asset_id)}) |",
        f"| **Display Name** | {meta.get('name', asset_id)} |",
        f"| **Author(s)** | {authors} |",
        f"| **Categories** | {cats} |",
        f"| **Tags** | {tags} |",
        f"| **Resolution / Format** | `2k` Radiance `.hdr` (`{stats['width']}×{stats['height']}`, `{file_size:,}` bytes) |",
        f"| **Unity Asset Path** | `Assets/_Project/Seamkeep/Art/Lighting/HDRI/HDRI_SunlitAfternoon_2k.hdr` |",
        f"| **Source URL** | {download_url} |",
        f"| **Measured Sun Peak** | `u = {stats['sun_u']}` (`{stats['sun_u_deg']}°`), Elevation = `{stats['sun_elevation_deg']}°`, Peak Lum = `{stats['sun_peak_luminance']}` |",
        f"| **Upper Sky Avg Linear RGB** | `{stats['sky_avg_rgb']}` |",
        f"| **Lower Bounce Avg Linear RGB** | `{stats['ground_avg_rgb']}` |",
        f"| **License** | CC0 1.0 Universal |",
        "",
        "## Unity Import & Skybox Alignment",
        "",
        "- Imported as `TextureShape = 2D`, `sRGB = false`, `maxTextureSize = 2048`, uncompressed/float HDR (`RGBAHalf` / `BC6H`), `wrapModeU = Repeat`, `wrapModeV = Clamp`.",
        "- Bound to `Assets/_Project/Seamkeep/Art/Lighting/HDRI/MAT_Skybox_SunlitSoft.mat` (`Skybox/Panoramic`) with `_Rotation` aligned so the real HDRI sun coincides with `Sun_GoldenAfternoon_Key`.",
        "- `RenderSettings.ambientMode = AmbientMode.Skybox` & `RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox` for authentic warm sunlit key + cool sky dome IBL across button eyes, wood grain, ceramic, brass, and plush cloth.",
        "",
    ]
    SOURCES_MD.parent.mkdir(parents=True, exist_ok=True)
    SOURCES_MD.write_text("\n".join(lines), encoding="utf-8")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--asset-id", default=None, help="Explicit Poly Haven HDRI asset ID override.")
    parser.add_argument("--force", action="store_true", help="Re-download even if HDR already exists.")
    args = parser.parse_args()

    print(f"Querying Poly Haven HDRI catalog: {API_ASSETS_URL}")
    catalog = http_get_json(API_ASSETS_URL)
    print(f"Loaded {len(catalog)} HDRIs from Poly Haven.")

    asset_id, meta = select_hdri(catalog, args.asset_id)
    print(f"Selected sunlit afternoon HDRI: '{asset_id}' ({meta.get('name', asset_id)})")

    files_json = http_get_json(API_FILES_URL.format(asset_id=asset_id))
    hdri_block = files_json.get("hdri", {})
    if "2k" not in hdri_block or "hdr" not in hdri_block["2k"]:
        raise KeyError(f"Asset '{asset_id}' missing 2k .hdr entry.")
    entry = hdri_block["2k"]["hdr"]
    url = entry["url"]

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    if OUT_HDR.exists() and not args.force:
        print(f"Cached HDR already present: {OUT_HDR} ({OUT_HDR.stat().st_size:,} bytes)")
    else:
        print(f"Downloading 2k .hdr from {url} ...")
        data = http_get_bytes(url, timeout=120)
        OUT_HDR.write_bytes(data)
        print(f"Saved {OUT_HDR} ({len(data):,} bytes)")

    stats = analyze_and_preview_hdr(OUT_HDR, PREVIEW_PNG)
    print(f"HDRI Sun Analysis: {json.dumps(stats)}")

    META_JSON.parent.mkdir(parents=True, exist_ok=True)
    META_JSON.write_text(
        json.dumps({"asset_id": asset_id, "name": meta.get("name", asset_id), "url": url, "stats": stats}, indent=2),
        encoding="utf-8",
    )

    write_sources_md(asset_id, meta, url, OUT_HDR.stat().st_size, stats)
    print(f"Wrote provenance log: {SOURCES_MD}")
    print(f"Wrote tonemapped preview: {PREVIEW_PNG}")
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
