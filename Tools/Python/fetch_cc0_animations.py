#!/usr/bin/env python3
"""Auto-fetch genuine human-authored CC0 1.0 humanoid animations for SEAMKEEP.

Source:
  Mesh2Motion (https://github.com/Mesh2Motion/mesh2motion-app &
  https://github.com/Mesh2Motion/mesh2motion-assets)
  Art & Animation Assets License: CC0 1.0 Universal (Public Domain)
  License Proof: https://github.com/Mesh2Motion/mesh2motion-assets/blob/main/LICENSE

Pipeline:
  1. Downloads verified individual human animation .glb files (plus reference
     human model/rest-pose) from the official Mesh2Motion GitHub repository
     into Tools/Blender/Seamkeep/_cc0_glb_cache/ (outside Assets/).
  2. Verifies GLB binary headers & animation chunks.
  3. Invokes local Blender 5.3.1 headless to convert each .glb into a clean,
     individual Unity-Humanoid-ready .fbx inside
     Assets/_Project/Seamkeep/Art/Animations/CC0_Humanoid/ and renders a
     visual verification sheet QA_Reports/blender_CC0_Anims_Preview.png.
  4. Generates Assets/_Project/Seamkeep/Art/Animations/CC0_Humanoid/SOURCES_ANIM_CC0.md.
"""

from __future__ import annotations

import argparse
import datetime as dt
import json
import struct
import subprocess
import sys
import urllib.error
import urllib.request
from pathlib import Path

PROJECT_ROOT = Path(__file__).resolve().parents[2]
CACHE_DIR = PROJECT_ROOT / "Tools" / "Blender" / "Seamkeep" / "_cc0_glb_cache"
OUT_FBX_DIR = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Art" / "Animations" / "CC0_Humanoid"
SOURCES_MD = OUT_FBX_DIR / "SOURCES_ANIM_CC0.md"
MANIFEST_JSON = CACHE_DIR / "cc0_fetch_manifest.json"
BLENDER_EXE = Path(r"D:\SteamLibrary\steamapps\common\Blender\blender.exe")
CONVERTER_SCRIPT = PROJECT_ROOT / "Tools" / "Blender" / "Seamkeep" / "convert_cc0_anims_to_fbx.py"

REPO_APP = "Mesh2Motion/mesh2motion-app"
REPO_ASSETS = "Mesh2Motion/mesh2motion-assets"
RAW_BASE = f"https://raw.githubusercontent.com/{REPO_APP}/main/static/assets/human"
LICENSE_URL = f"https://github.com/{REPO_ASSETS}/blob/main/LICENSE"
LICENSE_RAW_URL = f"https://raw.githubusercontent.com/{REPO_ASSETS}/main/LICENSE"
USER_AGENT = "SeamkeepCC0AnimFetcher/1.0 (+Unity 6 Humanoid pipeline)"

# Reference mannequin mesh + rest pose (for Blender visual QA previews only)
REFERENCE_FILES = [
    ("model.glb", f"{RAW_BASE}/model.glb"),
    ("rest-pose.glb", f"{RAW_BASE}/animations/rest-pose.glb"),
]

# Curated Seamkeep clip mapping -> Mesh2Motion CC0 human animation .glb
# Format: (seamkeep_clip_name, remote_filename, looping, notes)
CLIP_CATALOG = [
    ("Anim_Idle", "idle-a.glb", True, "Relaxed natural human standing idle"),
    ("Anim_Walk", "walk.glb", True, "Natural human forward walk cycle"),
    ("Anim_Run", "jog.glb", True, "Upright energetic human run/jog cycle (zero squat)"),
    ("Anim_RunSprintRef", "sprint.glb", True, "Optional fast sprint reference (cached for evaluation)"),
    ("Anim_CrouchIdle", "crouch-idle.glb", True, "Forward-leaning grounded human crouch idle"),
    ("Anim_CrouchWalk", "crouch-walk.glb", True, "Forward-leaning grounded human crouch walk"),
    ("Anim_JumpStart", "jump-start.glb", False, "Jump anticipation and upward takeoff"),
    ("Anim_Fall", "jump-air.glb", True, "Mid-air falling / airborne loop"),
    ("Anim_LandSettle", "jump-land.glb", False, "Soft knee-bend landing settle"),
    ("Anim_Push", "push.glb", True, "Two-hand forward pushing loop"),
    ("Anim_LedgeClimb", "ledge-climb-up.glb", False, "Two-hand ledge pull-up and mantle onto top"),
    ("Anim_BrakeStop", "jump-land.glb", False, "Upright athletic braking weight-catch recovery (trimmed F02..F26)"),
    ("Anim_Idle_BoredA", "idle-shakeoff.glb", False, "Playful calm bored idle A (gentle head wiggle)"),
    ("Anim_Idle_BoredB", "greeting.glb", False, "Friendly bored idle B (warm wave returning to straight idle)"),
]

# Final 13 clips exported to Unity Assets/_Project/Seamkeep/Art/Animations/CC0_Humanoid/
EXPORT_CLIP_NAMES = [
    "Anim_Idle",
    "Anim_Walk",
    "Anim_Run",
    "Anim_CrouchIdle",
    "Anim_CrouchWalk",
    "Anim_JumpStart",
    "Anim_Fall",
    "Anim_LandSettle",
    "Anim_Push",
    "Anim_LedgeClimb",
    "Anim_BrakeStop",
    "Anim_Idle_BoredA",
    "Anim_Idle_BoredB",
]


def http_get_bytes(url: str, timeout: int = 45) -> bytes:
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        if resp.status != 200:
            raise RuntimeError(f"HTTP {resp.status} for {url}")
        return resp.read()


def parse_glb_summary(raw: bytes) -> dict:
    if len(raw) < 20:
        raise ValueError("File too small to be valid GLB")
    magic, version, total_len = struct.unpack_from("<4sII", raw, 0)
    if magic != b"glTF":
        raise ValueError(f"Invalid GLB magic: {magic!r}")
    chunk_len, chunk_type = struct.unpack_from("<II", raw, 12)
    if chunk_type != 0x4E4F534A:
        raise ValueError(f"Unexpected first GLB chunk type: {hex(chunk_type)}")
    doc = json.loads(raw[20 : 20 + chunk_len].decode("utf-8"))
    anims = [a.get("name", f"anim_{i}") for i, a in enumerate(doc.get("animations", []))]
    nodes = [n.get("name", f"node_{i}") for i, n in enumerate(doc.get("nodes", []))]
    return {
        "glb_version": version,
        "byte_size": len(raw),
        "animation_names": anims,
        "node_count": len(nodes),
    }


def verify_cc0_license() -> str:
    text = http_get_bytes(LICENSE_RAW_URL).decode("utf-8", errors="replace")
    if "CC0 1.0 Universal" not in text:
        raise RuntimeError(f"Expected CC0 1.0 Universal license text at {LICENSE_RAW_URL}")
    return "CC0 1.0 Universal (Public Domain)"


def download_all(force: bool = False) -> dict:
    CACHE_DIR.mkdir(parents=True, exist_ok=True)
    OUT_FBX_DIR.mkdir(parents=True, exist_ok=True)

    license_str = verify_cc0_license()
    print(f"[CC0 Fetch] Verified license: {license_str}")

    manifest = {
        "fetched_utc": dt.datetime.now(dt.timezone.utc).isoformat(),
        "source_app_repo": f"https://github.com/{REPO_APP}",
        "source_assets_repo": f"https://github.com/{REPO_ASSETS}",
        "license": license_str,
        "license_url": LICENSE_URL,
        "references": [],
        "clips": [],
    }

    for local_name, url in REFERENCE_FILES:
        dst = CACHE_DIR / local_name
        if force or not dst.exists() or dst.stat().st_size == 0:
            raw = http_get_bytes(url)
            dst.write_bytes(raw)
        else:
            raw = dst.read_bytes()
        summary = parse_glb_summary(raw)
        print(f"  [REF] {local_name}: {summary['byte_size']} B, nodes={summary['node_count']}")
        manifest["references"].append(
            {"local_file": str(dst), "url": url, **summary}
        )

    for clip_name, remote_file, looping, notes in CLIP_CATALOG:
        url = f"{RAW_BASE}/animations/{remote_file}"
        dst = CACHE_DIR / remote_file
        if force or not dst.exists() or dst.stat().st_size == 0:
            raw = http_get_bytes(url)
            dst.write_bytes(raw)
        else:
            raw = dst.read_bytes()
        summary = parse_glb_summary(raw)
        if not summary["animation_names"]:
            raise RuntimeError(f"GLB {remote_file} contains 0 animations!")
        export_to_unity = clip_name in EXPORT_CLIP_NAMES
        print(
            f"  [CLIP] {clip_name:20s} <- {remote_file:22s} "
            f"({summary['byte_size']:6d} B, anim={summary['animation_names'][0]}, export={export_to_unity})"
        )
        manifest["clips"].append(
            {
                "seamkeep_name": clip_name,
                "remote_file": remote_file,
                "local_glb": str(dst),
                "url": url,
                "looping": looping,
                "export_to_unity": export_to_unity,
                "notes": notes,
                **summary,
            }
        )

    MANIFEST_JSON.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(f"[CC0 Fetch] Wrote manifest: {MANIFEST_JSON}")
    return manifest


def write_sources_md(manifest: dict) -> None:
    lines = [
        "# SEAMKEEP CC0 Humanoid Animation Sources",
        "",
        "All humanoid animation clips in this directory were automatically fetched from the open-source **Mesh2Motion** asset library and converted via headless Blender 5.3.1 into clean Unity Humanoid FBX clips.",
        "",
        f"- **Primary Repository (GLB Exports):** {manifest['source_app_repo']}",
        f"- **Source Art Repository (Blender Rigs & License):** {manifest['source_assets_repo']}",
        f"- **License:** {manifest['license']} ([Official LICENSE]({manifest['license_url']}))",
        f"- **Fetched (UTC):** `{manifest['fetched_utc']}`",
        "- **Attribution Required:** None (CC0 1.0 Public Domain), credited here for clean provenance.",
        "",
        "## Exported Unity Humanoid Clips",
        "",
        "| Unity FBX File | Source GLB | Source Action | Looping | Notes |",
        "|---|---|---|---|---|",
    ]
    for clip in manifest["clips"]:
        if not clip.get("export_to_unity"):
            continue
        fbx_name = f"{clip['seamkeep_name']}.fbx"
        src_anim = clip["animation_names"][0] if clip["animation_names"] else ""
        loop_str = "Yes" if clip["looping"] else "No"
        lines.append(
            f"| `{fbx_name}` | [{clip['remote_file']}]({clip['url']}) | `{src_anim}` | {loop_str} | {clip['notes']} |"
        )
    lines.append("")
    SOURCES_MD.write_text("\n".join(lines), encoding="utf-8")
    print(f"[CC0 Fetch] Wrote provenance doc: {SOURCES_MD}")


def run_blender_conversion() -> None:
    if not BLENDER_EXE.exists():
        raise FileNotFoundError(f"Blender executable not found at {BLENDER_EXE}")
    if not CONVERTER_SCRIPT.exists():
        raise FileNotFoundError(f"Blender converter script not found at {CONVERTER_SCRIPT}")
    cmd = [
        str(BLENDER_EXE),
        "--background",
        "--factory-startup",
        "--python",
        str(CONVERTER_SCRIPT),
        "--",
        "--manifest",
        str(MANIFEST_JSON),
        "--out-dir",
        str(OUT_FBX_DIR),
    ]
    print(f"[CC0 Fetch] Running Blender converter: {' '.join(cmd)}")
    proc = subprocess.run(cmd, check=False)
    if proc.returncode != 0:
        raise RuntimeError(f"Blender conversion failed with exit code {proc.returncode}")


def main() -> int:
    parser = argparse.ArgumentParser(description="Fetch CC0 Mesh2Motion humanoid animations for SEAMKEEP.")
    parser.add_argument("--force", action="store_true", help="Re-download all GLBs even if cached.")
    parser.add_argument("--download-only", action="store_true", help="Only fetch GLBs and write manifest + SOURCES_ANIM_CC0.md.")
    args = parser.parse_args()

    manifest = download_all(force=args.force)
    write_sources_md(manifest)
    if not args.download_only:
        run_blender_conversion()
    return 0


if __name__ == "__main__":
    sys.exit(main())
