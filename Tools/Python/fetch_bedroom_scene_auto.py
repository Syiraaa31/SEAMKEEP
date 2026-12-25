#!/usr/bin/env python3
"""
SEAMKEEP Phase 4R-2 — Autonomous Unified Artist Bedroom Scene Fetcher.

Searches Sketchfab Public Data API for ONE complete, unified, artist-authored
PBR bedroom interior scene (CC0 / CC-BY, downloadable, 15k-220k faces, >=4 textures),
downloads candidate thumbnails into QA_Reports/bedroom_candidates/ for visual review,
and downloads the chosen archive into Tools/RawDownloads/BedroomPack/ (gitignored).
"""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
import urllib.error
import urllib.parse
import urllib.request
import uuid
import zipfile
from pathlib import Path
from typing import Any

PROJECT_ROOT = Path(__file__).resolve().parents[2]
CANDIDATES_DIR = PROJECT_ROOT / "QA_Reports" / "bedroom_candidates"
RAW_DOWNLOADS_DIR = PROJECT_ROOT / "Tools" / "RawDownloads" / "BedroomPack"

SKETCHFAB_API_BASE = "https://api.sketchfab.com/v3"
BLENDERKIT_API_BASE = "https://www.blenderkit.com/api/v1"
USER_AGENT = "SEAMKEEP-Phase4R2-AssetDiscovery/1.0"

DEFAULT_QUERIES = [
    "cozy bedroom interior",
    "kids bedroom",
    "warm bedroom",
    "teen bedroom",
    "bedroom interior",
    "children bedroom",
    "modern cozy bedroom",
]

ALLOWED_LICENSES = {"cc0", "by"}
ALLOWED_LICENSE_LABELS = {
    "cc0 public domain",
    "cc attribution",
    "creative commons attribution",
    "public domain",
}


def is_allowed_license(lic: dict[str, Any] | None) -> bool:
    if not lic:
        return False
    slug = (lic.get("slug") or "").strip().lower()
    if slug:
        return slug in ALLOWED_LICENSES
    label = (lic.get("label") or "").strip().lower()
    return label in ALLOWED_LICENSE_LABELS

EXCLUDE_KEYWORDS = (
    "horror",
    "abandoned",
    "creepy",
    "scary",
    "haunted",
    "blood",
    "zombie",
    "ruin",
    "ruined",
    "apocalypse",
    "post-apocalyptic",
    "dungeon",
    "prison",
    "hospital",
    "asylum",
    "minecraft",
    "voxel",
    "roblox",
    "ps1",
    "psx",
    "retro low poly",
    "backrooms",
    "liminal",
    "dirty",
    "slum",
    "scan",
    "photogrammetry",
    "lidar",
    "polycam",
    "3dgs",
    "splat",
    "gaussian",
)

POSITIVE_KEYWORDS = (
    "cozy",
    "warm",
    "kids",
    "kid",
    "child",
    "children",
    "boy",
    "teen",
    "bedroom",
    "interior",
    "sunlit",
    "cute",
    "stylized",
    "cartoon",
    "desk",
    "bed",
    "window",
    "wood",
    "pbr",
    "room",
    "pixar",
    "ghibli",
    "anime",
)


def http_get_json(url: str, token: str | None = None, timeout: int = 30) -> dict[str, Any]:
    headers = {
        "User-Agent": USER_AGENT,
        "Accept": "application/json",
    }
    if token:
        headers["Authorization"] = f"Token {token}"
    req = urllib.request.Request(url, headers=headers)
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


def http_download_file(url: str, dest: Path, token: str | None = None, timeout: int = 180) -> int:
    dest.parent.mkdir(parents=True, exist_ok=True)
    headers = {"User-Agent": USER_AGENT}
    if token:
        headers["Authorization"] = f"Token {token}"
    req = urllib.request.Request(url, headers=headers)
    with urllib.request.urlopen(req, timeout=timeout) as resp, open(dest, "wb") as f:
        total = 0
        while True:
            chunk = resp.read(1024 * 256)
            if not chunk:
                break
            f.write(chunk)
            total += len(chunk)
    return total


def pick_best_thumbnail_url(model: dict[str, Any]) -> str | None:
    thumbs = (model.get("thumbnails") or {}).get("images") or []
    if not thumbs:
        return None
    # Prefer ~720-1024px wide crisp preview
    sorted_thumbs = sorted(thumbs, key=lambda t: abs((t.get("width") or 0) - 960))
    return sorted_thumbs[0].get("url")


def sanitize_slug(text: str) -> str:
    slug = re.sub(r"[^a-zA-Z0-9_-]+", "_", text.strip())
    return slug.strip("_")[:48] or "model"


def score_candidate(model: dict[str, Any]) -> tuple[float, list[str]]:
    name = (model.get("name") or "").lower()
    desc = (model.get("description") or "").lower()
    tags = " ".join((t.get("name") or "").lower() for t in (model.get("tags") or []))
    blob = f"{name} {tags} {desc[:300]}"
    reasons: list[str] = []

    for bad in EXCLUDE_KEYWORDS:
        if bad in name or bad in tags:
            return -1000.0, [f"excluded:{bad}"]

    score = 0.0
    if "bedroom" in name or "bed room" in name:
        score += 30.0
        reasons.append("title:bedroom")
    elif "room" in name:
        score += 12.0

    for kw in ("cozy", "warm", "kids", "kid", "child", "children", "boy", "teen", "stylized"):
        if kw in name:
            score += 18.0
            reasons.append(f"title:{kw}")
        elif kw in tags or kw in desc[:200]:
            score += 7.0

    if "interior" in name or "interior" in tags:
        score += 10.0

    # Penalize single furniture pieces instead of full bedroom rooms
    single_prop_terms = (
        "bed only",
        "nightstand",
        "pillow",
        "lamp",
        "chair",
        "table",
        "wardrobe",
        "bed frame",
        "mattress",
        "dresser",
        "cabinet",
    )
    if any(t in name for t in single_prop_terms) and "bedroom" not in name and "room" not in name:
        score -= 40.0
        reasons.append("likely_single_prop")

    face_count = model.get("faceCount") or 0
    if 35000 <= face_count <= 170000:
        score += 18.0
        reasons.append("ideal_polycount")
    elif 15000 <= face_count <= 220000:
        score += 10.0

    tex_count = model.get("textureCount") or 0
    if tex_count >= 12:
        score += 16.0
        reasons.append(f"rich_textures:{tex_count}")
    elif tex_count >= 4:
        score += 8.0

    mat_count = model.get("materialCount") or 0
    if mat_count >= 8:
        score += 10.0
        reasons.append(f"rich_materials:{mat_count}")

    likes = model.get("likeCount") or 0
    score += min(25.0, likes * 0.15)

    lic = model.get("license") or {}
    lic_slug = (lic.get("slug") or "").lower()
    lic_label = (lic.get("label") or "").lower()
    if lic_slug == "cc0" or "cc0" in lic_label or "public domain" in lic_label:
        score += 10.0
        reasons.append("CC0")
    elif lic_slug == "by" or lic_label == "cc attribution":
        score += 6.0
        reasons.append("CC-BY")

    return score, reasons


def search_sketchfab(
    queries: list[str],
    min_faces: int,
    max_faces: int,
    min_textures: int,
    top_n: int,
    token: str | None,
) -> list[dict[str, Any]]:
    seen: dict[str, dict[str, Any]] = {}

    for q in queries:
        for pbr_flag in ("true", None):
            param_dict: dict[str, str] = {
                "type": "models",
                "q": q,
                "downloadable": "true",
                "count": "24",
                "sort_by": "-likeCount",
            }
            if pbr_flag:
                param_dict["pbr_type"] = pbr_flag
            params = urllib.parse.urlencode(param_dict)
            url = f"{SKETCHFAB_API_BASE}/search?{params}"
            print(f"[Search] Querying Sketchfab: {q!r} (pbr_type={pbr_flag}) ...")
            try:
                payload = http_get_json(url, token=token)
            except Exception as exc:
                print(f"[Warn] Query {q!r} failed: {exc}", file=sys.stderr)
                continue

            for item in payload.get("results") or []:
                uid = item.get("uid")
                if not uid or uid in seen:
                    continue
                if not item.get("isDownloadable"):
                    continue
                if item.get("isInspectable") is False:
                    continue

                faces = item.get("faceCount") or 0
                if faces < min_faces or faces > max_faces:
                    continue

                if not is_allowed_license(item.get("license")):
                    continue

                score, reasons = score_candidate(item)
                if score < 0:
                    continue

                item["_initialScore"] = score
                item["_reasons"] = reasons
                item["_query"] = q
                seen[uid] = item

    # Sort preliminarily and enrich top 32 via /v3/models/{uid} to verify exact textureCount, materialCount, license
    prelim = sorted(seen.values(), key=lambda m: m["_initialScore"], reverse=True)[:32]
    enriched: list[dict[str, Any]] = []

    print(f"[Search] Enriching {len(prelim)} filtered CC0/CC-BY candidates via /v3/models/{{uid}} ...")
    for item in prelim:
        uid = item["uid"]
        try:
            detail = http_get_json(f"{SKETCHFAB_API_BASE}/models/{uid}", token=token)
        except Exception as exc:
            print(f"[Warn] Detail fetch failed for {uid}: {exc}", file=sys.stderr)
            continue

        tex_count = detail.get("textureCount") or 0
        if tex_count < min_textures:
            continue

        faces = detail.get("faceCount") or 0
        if faces < min_faces or faces > max_faces:
            continue

        if detail.get("isInspectable") is False or not detail.get("isDownloadable", False):
            continue

        lic = detail.get("license") or {}
        if not is_allowed_license(lic):
            continue
        lic_slug = (lic.get("slug") or "").lower() or ("cc0" if "cc0" in (lic.get("label") or "").lower() else "by")

        # Check archives availability (glb/gltf/source) when populated
        archives = detail.get("archives") or {}
        glb_size = ((archives.get("glb") or {}).get("size")) or 0
        gltf_size = ((archives.get("gltf") or {}).get("size")) or 0
        src_size = ((archives.get("source") or {}).get("size")) or 0
        best_size = glb_size or gltf_size or src_size
        if best_size > 250 * 1024 * 1024:
            continue

        final_score, reasons = score_candidate(detail)
        if final_score < 0:
            continue

        user_info = detail.get("user") or {}
        thumb_url = pick_best_thumbnail_url(detail)

        enriched.append(
            {
                "uid": uid,
                "name": detail.get("name"),
                "viewerUrl": detail.get("viewerUrl"),
                "author": user_info.get("displayName") or user_info.get("username"),
                "authorUrl": user_info.get("profileUrl"),
                "licenseSlug": lic_slug,
                "licenseLabel": lic.get("label"),
                "licenseUrl": lic.get("url"),
                "faceCount": faces,
                "vertexCount": detail.get("vertexCount"),
                "textureCount": tex_count,
                "materialCount": detail.get("materialCount"),
                "likeCount": detail.get("likeCount"),
                "viewCount": detail.get("viewCount"),
                "glbSizeMB": round(glb_size / (1024 * 1024), 2) if glb_size else None,
                "gltfSizeMB": round(gltf_size / (1024 * 1024), 2) if gltf_size else None,
                "sourceSizeMB": round(src_size / (1024 * 1024), 2) if src_size else None,
                "thumbnailUrl": thumb_url,
                "score": round(final_score, 2),
                "reasons": reasons,
                "query": item.get("_query"),
                "description": (detail.get("description") or "")[:400],
            }
        )

    enriched.sort(key=lambda c: c["score"], reverse=True)
    top = enriched[:top_n]

    CANDIDATES_DIR.mkdir(parents=True, exist_ok=True)
    # Download thumbnails for visual inspection
    for idx, cand in enumerate(top, start=1):
        thumb_url = cand.get("thumbnailUrl")
        if thumb_url:
            fname = f"cand_{idx:02d}_{cand['uid']}_{sanitize_slug(cand['name'])}.jpg"
            dest = CANDIDATES_DIR / fname
            try:
                http_download_file(thumb_url, dest)
                cand["thumbnailLocal"] = str(dest)
            except Exception as exc:
                print(f"[Warn] Thumbnail download failed for {cand['uid']}: {exc}", file=sys.stderr)

    manifest_path = CANDIDATES_DIR / "candidates.json"
    manifest_path.write_text(json.dumps(top, indent=2), encoding="utf-8")
    print(f"[Search] Saved {len(top)} verified candidates and thumbnails to {CANDIDATES_DIR}")
    for idx, c in enumerate(top, start=1):
        print(
            f"  #{idx:02d} [{c['score']:5.1f}] {c['name']} | uid={c['uid']} | "
            f"faces={c['faceCount']} tex={c['textureCount']} mat={c['materialCount']} "
            f"lic={c['licenseSlug']} glb={c['glbSizeMB']}MB likes={c['likeCount']} | {c['viewerUrl']}"
        )
    return top


def download_sketchfab_model(uid: str, token: str | None) -> int:
    url = f"{SKETCHFAB_API_BASE}/models/{uid}/download"
    print(f"[Download] Requesting download links for Sketchfab model {uid} (token_set={bool(token)}) ...")
    try:
        meta = http_get_json(f"{SKETCHFAB_API_BASE}/models/{uid}", token=token)
        dl = http_get_json(url, token=token)
    except urllib.error.HTTPError as e:
        body = e.read().decode("utf-8", errors="replace")[:300]
        print(f"[AuthError] HTTP {e.code} from Sketchfab /download: {body}", file=sys.stderr)
        return 401 if e.code == 401 else 1
    except Exception as exc:
        print(f"[Error] Failed to query Sketchfab /download: {exc}", file=sys.stderr)
        return 1

    # Prefer glb -> gltf -> source
    chosen_fmt = None
    chosen_info = None
    for fmt in ("glb", "gltf", "source"):
        if dl.get(fmt) and dl[fmt].get("url"):
            chosen_fmt = fmt
            chosen_info = dl[fmt]
            break

    if not chosen_info:
        print(f"[Error] No downloadable glb/gltf/source URL found in response: {list(dl.keys())}", file=sys.stderr)
        return 1

    RAW_DOWNLOADS_DIR.mkdir(parents=True, exist_ok=True)
    ext = ".glb" if chosen_fmt == "glb" else ".zip"
    out_file = RAW_DOWNLOADS_DIR / f"sketchfab_{uid}_{chosen_fmt}{ext}"
    print(f"[Download] Downloading {chosen_fmt} ({chosen_info.get('size', 0) / (1024*1024):.2f} MB) -> {out_file} ...")
    nbytes = http_download_file(chosen_info["url"], out_file)
    print(f"[Download] Downloaded {nbytes / (1024*1024):.2f} MB.")

    extracted_dir = None
    if ext == ".zip":
        extracted_dir = RAW_DOWNLOADS_DIR / f"sketchfab_{uid}_{chosen_fmt}"
        extracted_dir.mkdir(parents=True, exist_ok=True)
        with zipfile.ZipFile(out_file, "r") as zf:
            zf.extractall(extracted_dir)
        print(f"[Download] Extracted archive to {extracted_dir}")

    lic = meta.get("license") or {}
    user_info = meta.get("user") or {}
    manifest = {
        "source": "Sketchfab",
        "uid": uid,
        "name": meta.get("name"),
        "viewerUrl": meta.get("viewerUrl"),
        "author": user_info.get("displayName") or user_info.get("username"),
        "authorUrl": user_info.get("profileUrl"),
        "licenseSlug": lic.get("slug"),
        "licenseLabel": lic.get("label"),
        "licenseUrl": lic.get("url"),
        "faceCount": meta.get("faceCount"),
        "vertexCount": meta.get("vertexCount"),
        "textureCount": meta.get("textureCount"),
        "materialCount": meta.get("materialCount"),
        "downloadedFormat": chosen_fmt,
        "localArchive": str(out_file),
        "extractedDir": str(extracted_dir) if extracted_dir else None,
    }
    (RAW_DOWNLOADS_DIR / "manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(f"[Download] Wrote provenance manifest -> {RAW_DOWNLOADS_DIR / 'manifest.json'}")
    return 0


def download_direct_url(url: str, filename: str) -> int:
    RAW_DOWNLOADS_DIR.mkdir(parents=True, exist_ok=True)
    out_file = RAW_DOWNLOADS_DIR / filename
    print(f"[Download] Fetching direct URL {url} -> {out_file} ...")
    nbytes = http_download_file(url, out_file)
    print(f"[Download] Downloaded {nbytes / (1024*1024):.2f} MB.")
    if out_file.suffix.lower() == ".zip":
        extracted_dir = RAW_DOWNLOADS_DIR / out_file.stem
        extracted_dir.mkdir(parents=True, exist_ok=True)
        with zipfile.ZipFile(out_file, "r") as zf:
            zf.extractall(extracted_dir)
        print(f"[Download] Extracted archive to {extracted_dir}")
    return 0


def download_blenderkit_scene(asset_base_id: str) -> int:
    """Download a verified free BlenderKit scene (.blend) with full provenance manifest."""
    search_url = f"{BLENDERKIT_API_BASE}/search/?query=asset_base_id:{urllib.parse.quote(asset_base_id)}&page_size=5"
    print(f"[BlenderKit] Fetching metadata for asset_base_id={asset_base_id} ...")
    payload = http_get_json(search_url)
    results = payload.get("results") or []
    if not results:
        print(f"[Error] BlenderKit asset {asset_base_id} not found.", file=sys.stderr)
        return 1

    meta = results[0]
    if not meta.get("isFree"):
        print(f"[Error] BlenderKit asset '{meta.get('name')}' is not free.", file=sys.stderr)
        return 1

    files = meta.get("files") or []
    blend_file = next((f for f in files if f.get("fileType") == "blend"), None)
    if not blend_file or not blend_file.get("downloadUrl"):
        print(f"[Error] No .blend downloadUrl found for '{meta.get('name')}'.", file=sys.stderr)
        return 1

    dl_endpoint = f"{blend_file['downloadUrl']}?scene_uuid={uuid.uuid4()}"
    print(f"[BlenderKit] Resolving signed download link for '{meta.get('name')}' ...")
    dl_resp = http_get_json(dl_endpoint)
    file_url = dl_resp.get("filePath")
    if not file_url:
        print(f"[Error] BlenderKit download response missing filePath: {dl_resp}", file=sys.stderr)
        return 1

    RAW_DOWNLOADS_DIR.mkdir(parents=True, exist_ok=True)
    slug = sanitize_slug(meta.get("name") or asset_base_id)
    out_file = RAW_DOWNLOADS_DIR / f"blenderkit_{slug}.blend"
    print(f"[BlenderKit] Downloading .blend -> {out_file} ...")
    nbytes = http_download_file(file_url, out_file, timeout=300)
    print(f"[BlenderKit] Downloaded {nbytes / (1024*1024):.2f} MB.")

    author = meta.get("author") or {}
    author_name = author.get("fullName") or f"{author.get('firstName', '')} {author.get('lastName', '')}".strip() or "Unknown"
    params = {p.get("parameterType"): p.get("value") for p in (meta.get("parameters") or [])}
    lic_code = meta.get("license") or "royalty_free"
    lic_url = (
        "https://creativecommons.org/publicdomain/zero/1.0/"
        if lic_code == "cc_zero"
        else "https://www.blenderkit.com/docs/licenses/"
    )
    manifest = {
        "source": "BlenderKit",
        "assetBaseId": asset_base_id,
        "id": meta.get("id"),
        "name": meta.get("name"),
        "description": meta.get("description"),
        "viewerUrl": f"https://www.blenderkit.com/get-blenderkit/{asset_base_id}/",
        "author": author_name,
        "authorId": author.get("id"),
        "licenseSlug": lic_code,
        "licenseLabel": "CC0 Public Domain" if lic_code == "cc_zero" else "BlenderKit Royalty Free License (Free Asset)",
        "licenseUrl": lic_url,
        "faceCount": params.get("faceCount") or params.get("faceCountRender"),
        "downloadedFormat": "blend",
        "sizeMB": round(nbytes / (1024 * 1024), 2),
        "localArchive": str(out_file),
    }
    (RAW_DOWNLOADS_DIR / "manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(f"[BlenderKit] Wrote provenance manifest -> {RAW_DOWNLOADS_DIR / 'manifest.json'}")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="SEAMKEEP Phase 4R-2 Autonomous Bedroom Scene Discovery")
    sub = parser.add_subparsers(dest="cmd", required=True)

    p_search = sub.add_parser("search", help="Search Sketchfab Public API and download candidate thumbnails")
    p_search.add_argument("--queries", nargs="*", default=DEFAULT_QUERIES)
    p_search.add_argument("--min-faces", type=int, default=15000)
    p_search.add_argument("--max-faces", type=int, default=220000)
    p_search.add_argument("--min-textures", type=int, default=4)
    p_search.add_argument("--top", type=int, default=10)

    p_dl = sub.add_parser("download", help="Download chosen Sketchfab model by UID")
    p_dl.add_argument("uid", help="Sketchfab model UID")

    p_bk = sub.add_parser("download-blenderkit", help="Download a verified free BlenderKit scene by asset_base_id")
    p_bk.add_argument("asset_base_id", help="BlenderKit assetBaseId")

    p_url = sub.add_parser("download-url", help="Download verified open-license bedroom scene directly")
    p_url.add_argument("url")
    p_url.add_argument("--filename", required=True)

    args = parser.parse_args()
    token = os.environ.get("SKETCHFAB_API_TOKEN") or None

    if args.cmd == "search":
        search_sketchfab(
            queries=args.queries,
            min_faces=args.min_faces,
            max_faces=args.max_faces,
            min_textures=args.min_textures,
            top_n=args.top,
            token=token,
        )
        return 0
    if args.cmd == "download":
        return download_sketchfab_model(args.uid, token=token)
    if args.cmd == "download-blenderkit":
        return download_blenderkit_scene(args.asset_base_id)
    if args.cmd == "download-url":
        return download_direct_url(args.url, args.filename)
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
