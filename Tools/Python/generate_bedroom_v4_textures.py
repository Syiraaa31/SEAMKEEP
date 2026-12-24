#!/usr/bin/env python3
"""
SEAMKEEP Phase 4B-2.5a — Handcrafted Kid-Room Graphic Texture Generator (<= 1024px)

Generates all 13 tactile, eye-comfort boy-bedroom graphic textures for Syira (~7-10yo)
using mature Toy Story warm primary tones (brick red, denim blue, mustard, sage, warm cream,
walnut, charcoal ink — ZERO neon glow, ZERO blurry AI gibberish) into:
  Assets/_Project/Seamkeep/Art/Textures/BedroomV4/Graphics/

Also composites the labeled visual QA contact sheet:
  QA_Reports/phase4b25a_textures_sheet.png
"""

from __future__ import annotations

import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

PROJECT_ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Art" / "Textures" / "BedroomV4" / "Graphics"
QA_SHEET_PATH = PROJECT_ROOT / "QA_Reports" / "phase4b25a_textures_sheet.png"

# Mature Warm Primary Palette (Toy Story Andy's Room + SEAMKEEP Style Guide)
PAL = {
    "cream": (239, 231, 213),
    "paper": (236, 226, 205),
    "paper_dark": (214, 200, 175),
    "brick": (182, 74, 58),
    "brick_dark": (136, 51, 40),
    "denim": (64, 96, 128),
    "denim_dark": (43, 66, 92),
    "denim_light": (108, 138, 166),
    "mustard": (204, 158, 70),
    "mustard_light": (228, 194, 118),
    "sage": (110, 138, 110),
    "sage_dark": (78, 102, 82),
    "sage_light": (152, 174, 146),
    "walnut": (94, 64, 44),
    "oak": (184, 145, 104),
    "kraft": (186, 148, 104),
    "kraft_dark": (152, 116, 76),
    "charcoal": (43, 39, 36),
    "ink": (54, 48, 43),
    "asphalt": (92, 100, 98),
    "asphalt_edge": (116, 122, 114),
    "pond": (112, 150, 166),
    "tape": (228, 214, 176),
    "mint_glow": (216, 240, 214),
    "mint_edge": (176, 214, 182),
    "blush": (208, 132, 116),
}


# ---------------------------------------------------------------------------
# Noise, Grain, Weave & Typography Helpers
# ---------------------------------------------------------------------------
def value_noise_2d(h: int, w: int, gy: int, gx: int, rng: np.random.Generator) -> np.ndarray:
    base = rng.random((gy, gx), dtype=np.float32)
    cy = np.linspace(0, gy, h, endpoint=False, dtype=np.float32)
    cx = np.linspace(0, gx, w, endpoint=False, dtype=np.float32)
    iy = np.floor(cy).astype(np.int32)
    ix = np.floor(cx).astype(np.int32)
    fy = cy - iy
    fx = cx - ix
    uy = fy * fy * fy * (fy * (fy * 6.0 - 15.0) + 10.0)
    ux = fx * fx * fx * (fx * (fx * 6.0 - 15.0) + 10.0)
    iy0, iy1 = iy % gy, (iy + 1) % gy
    ix0, ix1 = ix % gx, (ix + 1) % gx
    r0 = base[iy0[:, None], ix0[None, :]] * (1.0 - ux[None, :]) + base[iy0[:, None], ix1[None, :]] * ux[None, :]
    r1 = base[iy1[:, None], ix0[None, :]] * (1.0 - ux[None, :]) + base[iy1[:, None], ix1[None, :]] * ux[None, :]
    return r0 * (1.0 - uy[:, None]) + r1 * uy[:, None]


def fbm_2d(h: int, w: int, octaves: list[tuple[int, float]], seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    wsum = 0.0
    for grid, weight in octaves:
        gy = max(2, int(round(grid * (h / max(h, w)))))
        gx = max(2, int(round(grid * (w / max(h, w)))))
        acc += value_noise_2d(h, w, gy, gx, rng) * weight
        wsum += weight
    return acc / max(wsum, 1e-6)


def apply_paper_grain(img: Image.Image, seed: int, strength: float = 0.06, warm_vignette: float = 0.06) -> Image.Image:
    w, h = img.size
    arr = np.asarray(img.convert("RGB"), dtype=np.float32) / 255.0
    n = fbm_2d(h, w, [(16, 0.30), (64, 0.35), (192, 0.35)], seed=seed)
    # Fine fiber speckle
    rng = np.random.default_rng(seed + 77)
    speck = rng.normal(0.0, 0.014, size=(h, w, 1)).astype(np.float32)
    arr = arr + (n[:, :, None] - 0.5) * strength + speck

    if warm_vignette > 0:
        yy = np.linspace(-1.0, 1.0, h, dtype=np.float32)[:, None]
        xx = np.linspace(-1.0, 1.0, w, dtype=np.float32)[None, :]
        rad = np.clip(xx * xx + yy * yy, 0.0, 1.5)
        arr = arr * (1.0 - rad[:, :, None] * warm_vignette)

    return Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")


def apply_woven_fabric_grain(img: Image.Image, seed: int, pitch: int = 4, strength: float = 0.075) -> Image.Image:
    w, h = img.size
    arr = np.asarray(img.convert("RGB"), dtype=np.float32) / 255.0
    y = np.arange(h, dtype=np.float32)[:, None]
    x = np.arange(w, dtype=np.float32)[None, :]
    warp = np.sin(x * (2.0 * math.pi / pitch))
    weft = np.sin(y * (2.0 * math.pi / pitch))
    checker = ((np.floor(x / pitch) + np.floor(y / pitch)) % 2.0) * 2.0 - 1.0
    weave = (warp * 0.45 + weft * 0.45 + checker * 0.25) * 0.5
    macro = fbm_2d(h, w, [(12, 0.4), (48, 0.35), (144, 0.25)], seed=seed) - 0.5
    arr = arr + weave[:, :, None] * strength + macro[:, :, None] * 0.055
    return Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")


def apply_cardboard_grain(w: int, h: int, seed: int) -> Image.Image:
    arr = np.zeros((h, w, 3), dtype=np.float32)
    base = np.array(PAL["kraft"], dtype=np.float32) / 255.0
    arr[:, :] = base
    # Horizontal corrugated flute ribs
    y = np.arange(h, dtype=np.float32)[:, None]
    flutes = np.sin(y * (2.0 * math.pi / 11.0)) * 0.032
    macro = fbm_2d(h, w, [(10, 0.45), (36, 0.35), (128, 0.20)], seed=seed) - 0.5
    rng = np.random.default_rng(seed + 19)
    # Kraft paper recycled fiber flecks
    flecks = (rng.random((h, w)) > 0.985).astype(np.float32) * -0.14
    flecks_light = (rng.random((h, w)) > 0.990).astype(np.float32) * 0.08
    arr = arr + flutes[:, :, None] + macro[:, :, None] * 0.11 + flecks[:, :, None] + flecks_light[:, :, None]
    return Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")


def load_font(size: int, style: str = "bold") -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    font_sets = {
        "marker": ("comicbd.ttf", "segoeuib.ttf", "arialbd.ttf", "DejaVuSans-Bold.ttf"),
        "hand": ("comic.ttf", "segoepr.ttf", "segoesc.ttf", "georgia.ttf", "arial.ttf"),
        "bold": ("arialbd.ttf", "segoeuib.ttf", "georgiab.ttf", "DejaVuSans-Bold.ttf"),
        "serif": ("georgiab.ttf", "georgia.ttf", "timesbd.ttf", "DejaVuSerif-Bold.ttf"),
        "mono": ("consolab.ttf", "courbd.ttf", "arialbd.ttf"),
    }
    for name in font_sets.get(style, font_sets["bold"]):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def draw_star(draw: ImageDraw.ImageDraw, cx: float, cy: float, r_outer: float, r_inner: float,
              fill, outline=None, width: int = 2, rot_deg: float = -90.0) -> None:
    pts = []
    for i in range(10):
        ang = math.radians(rot_deg + i * 36.0)
        r = r_outer if i % 2 == 0 else r_inner
        pts.append((cx + math.cos(ang) * r, cy + math.sin(ang) * r))
    draw.polygon(pts, fill=fill, outline=outline)
    if outline and width > 1:
        draw.line(pts + [pts[0]], fill=outline, width=width, joint="curve")


def draw_masking_tape(img: Image.Image, cx: int, cy: int, tw: int, th: int, angle_deg: float) -> None:
    tape = Image.new("RGBA", (tw + 16, th + 16), (0, 0, 0, 0))
    td = ImageDraw.Draw(tape)
    x0, y0, x1, y1 = 8, 8, 8 + tw, 8 + th
    td.rectangle([x0, y0, x1, y1], fill=(230, 215, 174, 212), outline=(190, 174, 134, 220), width=2)
    # Subtle crinkle lines
    for i in range(x0 + 6, x1 - 4, 14):
        td.line([(i, y0 + 2), (i + 3, y1 - 2)], fill=(214, 198, 158, 120), width=1)
    rot = tape.rotate(angle_deg, expand=True, resample=Image.Resampling.BICUBIC)
    img.paste(rot, (cx - rot.width // 2, cy - rot.height // 2), rot)


def draw_wobbly_line(draw: ImageDraw.ImageDraw, x0: float, y0: float, x1: float, y1: float,
                     color, width: int, seed: int, wobble: float = 2.5) -> None:
    rng = np.random.default_rng(seed)
    steps = max(4, int(math.hypot(x1 - x0, y1 - y0) / 14))
    pts = []
    for i in range(steps + 1):
        t = i / steps
        jx = float(rng.uniform(-wobble, wobble)) if 0 < i < steps else 0.0
        jy = float(rng.uniform(-wobble, wobble)) if 0 < i < steps else 0.0
        pts.append((x0 + (x1 - x0) * t + jx, y0 + (y1 - y0) * t + jy))
    draw.line(pts, fill=color, width=width, joint="curve")


def draw_crayon_stroke(img: Image.Image, pts: list[tuple[float, float]], color: tuple[int, int, int],
                       width: int, seed: int) -> None:
    """Layer multiple textured grainy passes to look genuinely like waxy kid crayon on paper."""
    rng = np.random.default_rng(seed)
    overlay = Image.new("RGBA", img.size, (0, 0, 0, 0))
    od = ImageDraw.Draw(overlay)
    for k in range(3):
        jitter_pts = [(p[0] + float(rng.uniform(-1.8, 1.8)), p[1] + float(rng.uniform(-1.8, 1.8))) for p in pts]
        alpha = 185 if k == 0 else 115
        od.line(jitter_pts, fill=(*color, alpha), width=max(2, width - k * 2), joint="curve")
    # Wax paper grain mask
    arr = np.asarray(overlay, dtype=np.float32)
    mask = rng.random((img.size[1], img.size[0]))
    arr[:, :, 3] *= (0.58 + 0.42 * (mask > 0.25))
    textured = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGBA")
    img.paste(textured, (0, 0), textured)


def draw_cloud(draw: ImageDraw.ImageDraw, cx: float, cy: float, s: float, fill, outline=None) -> None:
    puffs = [
        (-0.55, 0.10, 0.34),
        (-0.22, -0.14, 0.42),
        (0.20, -0.10, 0.38),
        (0.55, 0.12, 0.30),
        (0.0, 0.16, 0.38),
    ]
    for dx, dy, r in puffs:
        x0, y0 = cx + (dx - r) * s, cy + (dy - r) * s
        x1, y1 = cx + (dx + r) * s, cy + (dy + r) * s
        draw.ellipse([x0, y0, x1, y1], fill=fill)
    if outline:
        draw.arc([cx - 0.88 * s, cy - 0.26 * s, cx + 0.85 * s, cy + 0.50 * s], 160, 20, fill=outline, width=2)


# ---------------------------------------------------------------------------
# 1. tex_rug_cityroad_v4.png (1024x1024) — Classic Kids City Road-Map Play Rug
# ---------------------------------------------------------------------------
def gen_rug_cityroad() -> Image.Image:
    W = H = 1024
    img = Image.new("RGB", (W, H), PAL["sage_light"])
    d = ImageDraw.Draw(img)

    # Outer stitched border trim (warm denim & brick piping)
    d.rectangle([0, 0, W - 1, H - 1], fill=PAL["denim"])
    d.rectangle([20, 20, W - 21, H - 21], fill=PAL["cream"])
    d.rectangle([32, 32, W - 33, H - 33], fill=(158, 178, 138))

    # Stylized park grass zones & warm neighborhood blocks
    d.rounded_rectangle([54, 54, 430, 420], radius=24, fill=(142, 166, 126))
    d.rounded_rectangle([590, 560, 968, 968], radius=24, fill=(144, 168, 128))
    # Sand/plaza patches
    d.rounded_rectangle([580, 62, 962, 420], radius=20, fill=(214, 198, 164))
    d.rounded_rectangle([58, 575, 430, 962], radius=20, fill=(210, 196, 166))

    # Duck pond inside NW park
    d.ellipse([115, 115, 315, 255], fill=PAL["pond"], outline=(188, 178, 152), width=7)
    d.ellipse([142, 145, 220, 190], fill=(134, 170, 184))
    # Tiny mustard rubber-duck specks in pond!
    d.ellipse([235, 175, 252, 188], fill=PAL["mustard"])
    d.ellipse([258, 200, 272, 211], fill=PAL["mustard"])

    # Road network (outer oval race circuit + central cross + roundabout + cul-de-sac!)
    road_w = 88
    sidewalk_w = road_w + 18

    def draw_road_skeleton(width_px: int, color):
        # Outer loop perimeter track (great for Phase 8 Wheeled-Toy Races!)
        d.rounded_rectangle([120, 120, 904, 904], radius=130, outline=color, width=width_px)
        # Horizontal & vertical avenues meeting at central roundabout
        d.line([(120, 512), (904, 512)], fill=color, width=width_px)
        d.line([(512, 120), (512, 904)], fill=color, width=width_px)
        # Central roundabout
        r = 128
        d.ellipse([512 - r, 512 - r, 512 + r, 512 + r], fill=color)
        # Cul-de-sac spur into SE park
        d.line([(720, 512), (720, 720)], fill=color, width=width_px - 18)
        d.ellipse([660, 680, 780, 800], fill=color)

    draw_road_skeleton(sidewalk_w, (206, 198, 180))
    draw_road_skeleton(road_w, PAL["asphalt"])

    # Center island inside roundabout (mini park circle with tree!)
    d.ellipse([512 - 58, 512 - 58, 512 + 58, 512 + 58], fill=PAL["sage"], outline=(206, 198, 180), width=6)
    d.ellipse([512 - 22, 512 - 22, 512 + 22, 512 + 22], fill=PAL["sage_dark"])

    # Dashed cream lane markings along straightaways & roundabout
    def draw_dashed(x0, y0, x1, y1, dash=22, gap=18):
        dist = math.hypot(x1 - x0, y1 - y0)
        n = int(dist / (dash + gap))
        for i in range(n):
            t0 = (i * (dash + gap)) / dist
            t1 = min(1.0, (i * (dash + gap) + dash) / dist)
            d.line([(x0 + (x1 - x0) * t0, y0 + (y1 - y0) * t0), (x0 + (x1 - x0) * t1, y0 + (y1 - y0) * t1)],
                   fill=PAL["cream"], width=4)

    draw_dashed(240, 120, 784, 120)
    draw_dashed(240, 904, 784, 904)
    draw_dashed(120, 240, 120, 784)
    draw_dashed(904, 240, 904, 784)
    draw_dashed(175, 512, 390, 512)
    draw_dashed(634, 512, 850, 512)
    draw_dashed(512, 175, 512, 390)
    draw_dashed(512, 634, 512, 850)
    # Roundabout dashed ring
    for deg in range(0, 360, 24):
        d.arc([512 - 92, 512 - 92, 512 + 92, 512 + 92], deg, deg + 12, fill=PAL["cream"], width=4)

    # Crisp zebra crosswalks near intersections
    def draw_crosswalk(cx, cy, vertical=True):
        for k in range(-3, 4):
            if vertical:
                d.rectangle([cx + k * 10 - 3, cy - 16, cx + k * 10 + 3, cy + 16], fill=PAL["cream"])
            else:
                d.rectangle([cx - 16, cy + k * 10 - 3, cx + 16, cy + k * 10 + 3], fill=PAL["cream"])

    draw_crosswalk(512, 198, vertical=True)
    draw_crosswalk(512, 826, vertical=True)
    draw_crosswalk(198, 512, vertical=False)
    draw_crosswalk(826, 512, vertical=False)

    # Mini parking bays (NE & SW plazas)
    for idx in range(4):
        px = 610 + idx * 46
        d.rectangle([px, 384, px + 36, 444], fill=PAL["asphalt"], outline=PAL["cream"], width=3)
    for idx in range(3):
        py = 620 + idx * 52
        d.rectangle([176, py, 236, py + 40], fill=PAL["asphalt"], outline=PAL["cream"], width=3)

    # Top-down cozy village buildings (brick red, mustard, denim, cream roofs!)
    def draw_roof(x, y, rw, rh, roof_col, ridge_col, label=None):
        # Soft drop shadow
        d.rounded_rectangle([x + 6, y + 6, x + rw + 6, y + rh + 6], radius=8, fill=(104, 114, 96))
        d.rounded_rectangle([x, y, x + rw, y + rh], radius=8, fill=roof_col, outline=PAL["walnut"], width=3)
        if rw >= rh:
            d.line([(x + 12, y + rh // 2), (x + rw - 12, y + rh // 2)], fill=ridge_col, width=4)
        else:
            d.line([(x + rw // 2, y + 12), (x + rw // 2, y + rh - 12)], fill=ridge_col, width=4)
        if label:
            f = load_font(14 if rw < 90 else 16, "bold")
            d.text((x + rw // 2, y + rh // 2), label, fill=PAL["cream"], font=f, anchor="mm")

    draw_roof(614, 196, 152, 96, PAL["brick"], PAL["brick_dark"], "GARASI")
    draw_roof(782, 200, 82, 150, PAL["mustard"], PAL["walnut"], "TOKO")
    draw_roof(202, 286, 156, 98, PAL["denim"], PAL["denim_dark"], "SEKOLAH")
    draw_roof(265, 622, 134, 110, PAL["brick"], PAL["brick_dark"], "RUMAH")
    draw_roof(224, 758, 175, 86, PAL["mustard"], PAL["walnut"], "MARKAS")
    draw_roof(610, 804, 196, 62, PAL["denim"], PAL["denim_dark"], "STASIUN")

    # Cute top-down park trees (layered sage circles)
    trees = [
        (370, 210, 28), (392, 260, 22), (200, 210, 20), (358, 358, 20),
        (824, 620, 28), (830, 700, 24), (788, 764, 22), (618, 608, 24),
        (600, 680, 20), (632, 742, 22), (382, 588, 20), (206, 816, 18),
    ]
    for tx, ty, tr in trees:
        d.ellipse([tx - tr + 4, ty - tr + 5, tx + tr + 4, ty + tr + 5], fill=(96, 114, 88))
        d.ellipse([tx - tr, ty - tr, tx + tr, ty + tr], fill=PAL["sage_dark"], outline=PAL["walnut"], width=2)
        d.ellipse([tx - int(tr * 0.65), ty - int(tr * 0.65), tx + int(tr * 0.5), ty + int(tr * 0.5)], fill=PAL["sage"])

    # Stitched border hem dashes around rug edge
    for x in range(24, W - 24, 16):
        d.line([(x, 10), (x + 8, 10)], fill=PAL["cream"], width=2)
        d.line([(x, H - 11), (x + 8, H - 11)], fill=PAL["cream"], width=2)
    for y in range(24, H - 24, 16):
        d.line([(10, y), (10, y + 8)], fill=PAL["cream"], width=2)
        d.line([(W - 11, y), (W - 11, y + 8)], fill=PAL["cream"], width=2)

    img = apply_woven_fabric_grain(img, seed=401, pitch=4, strength=0.085)
    return img


# ---------------------------------------------------------------------------
# 2. tex_poster_rocket_v4.png (512x768) — Retro Red-Cream Space Rocket Poster
# ---------------------------------------------------------------------------
def gen_poster_rocket() -> Image.Image:
    W, H = 512, 768
    img = Image.new("RGB", (W, H), PAL["cream"])
    d = ImageDraw.Draw(img)

    # Poster inner deep-denim night sky field
    d.rectangle([28, 28, W - 29, H - 29], fill=PAL["denim_dark"], outline=PAL["walnut"], width=4)
    # Warm cream retro border rule
    d.rectangle([42, 42, W - 43, H - 43], outline=PAL["cream"], width=3)

    # Layered retro horizon arcs at bottom
    d.ellipse([-120, 560, W + 120, 920], fill=PAL["brick_dark"])
    d.ellipse([-40, 610, W + 40, 920], fill=PAL["mustard"])

    # Ringed Saturn planet + crescent moon + stars
    d.ellipse([325, 115, 435, 225], fill=PAL["mustard"], outline=PAL["cream"], width=3)
    d.arc([285, 148, 475, 198], 345, 195, fill=PAL["cream"], width=7)
    d.ellipse([86, 130, 152, 196], fill=PAL["cream"])
    d.ellipse([106, 122, 166, 186], fill=PAL["denim_dark"])

    rng = np.random.default_rng(402)
    for _ in range(38):
        sx, sy = int(rng.integers(58, W - 58)), int(rng.integers(64, 540))
        sr = int(rng.integers(2, 5))
        d.ellipse([sx - sr, sy - sr, sx + sr, sy + sr], fill=PAL["cream"])
    draw_star(d, 115, 310, 18, 8, PAL["mustard_light"])
    draw_star(d, 404, 340, 15, 7, PAL["cream"])

    # Exhaust plume (creamy flame & smoke clouds)
    d.polygon([(216, 488), (296, 488), (274, 620), (256, 585), (236, 622)], fill=PAL["mustard_light"])
    d.polygon([(232, 488), (280, 488), (256, 570)], fill=PAL["cream"])
    draw_cloud(d, 190, 615, 62, PAL["cream"])
    draw_cloud(d, 322, 620, 58, PAL["cream"])
    draw_cloud(d, 256, 648, 70, PAL["paper_dark"])

    # Retro Rocket Body (cream fuselage, brick nose cone & fins, denim porthole!)
    d.polygon([(256, 165), (206, 260), (306, 260)], fill=PAL["brick"], outline=PAL["charcoal"], width=4)
    d.rounded_rectangle([206, 250, 306, 470], radius=16, fill=PAL["cream"], outline=PAL["charcoal"], width=4)
    # Brick-red belly band
    d.rectangle([208, 396, 304, 434], fill=PAL["brick"])
    # Side fins
    d.polygon([(206, 372), (146, 488), (206, 466)], fill=PAL["brick"], outline=PAL["charcoal"], width=4)
    d.polygon([(306, 372), (366, 488), (306, 466)], fill=PAL["brick"], outline=PAL["charcoal"], width=4)
    # Center thruster nozzle
    d.polygon([(224, 470), (288, 470), (296, 494), (216, 494)], fill=PAL["charcoal"])
    # Porthole window
    d.ellipse([224, 290, 288, 354], fill=PAL["mustard"], outline=PAL["charcoal"], width=4)
    d.ellipse([234, 300, 278, 344], fill=PAL["denim_light"], outline=PAL["charcoal"], width=3)
    d.arc([240, 306, 272, 338], 200, 280, fill=PAL["cream"], width=4)

    # Crisp retro title header & footer
    f_big = load_font(48, "bold")
    f_sub = load_font(22, "bold")
    d.text((W // 2, 82), "ASTRO-7", fill=PAL["cream"], font=f_big, anchor="mm")
    d.text((W // 2, 692), "MISI KE BULAN!", fill=PAL["charcoal"], font=f_sub, anchor="mm")

    img = apply_paper_grain(img, seed=402, strength=0.065)
    # Crooked masking tape strips on corners
    draw_masking_tape(img, 58, 34, 92, 26, -34)
    draw_masking_tape(img, W - 58, 36, 88, 26, 29)
    draw_masking_tape(img, 54, H - 36, 82, 24, 38)
    draw_masking_tape(img, W - 56, H - 34, 86, 24, -32)
    return img


# ---------------------------------------------------------------------------
# 3. tex_poster_dino_v4.png (512x768) — Friendly T-Rex Field-Guide Poster
# ---------------------------------------------------------------------------
def gen_poster_dino() -> Image.Image:
    W, H = 512, 768
    img = Image.new("RGB", (W, H), PAL["paper"])
    d = ImageDraw.Draw(img)

    d.rectangle([26, 26, W - 27, H - 27], fill=(228, 218, 194), outline=PAL["sage_dark"], width=5)
    d.rectangle([38, 38, W - 39, H - 39], outline=PAL["walnut"], width=2)

    # Warm sun disc behind dino
    d.ellipse([120, 175, 420, 475], fill=PAL["mustard_light"])

    # Botanical fern sprigs in background
    for side in (-1, 1):
        bx = 100 if side < 0 else 412
        d.line([(bx, 565), (bx + side * 32, 430)], fill=PAL["sage_dark"], width=4)
        for k in range(6):
            fy = 540 - k * 18
            fx = bx + side * (k * 5)
            d.ellipse([fx - 26, fy - 7, fx + 26, fy + 7], fill=PAL["sage"])

    # Ground line
    d.rounded_rectangle([58, 560, W - 58, 594], radius=12, fill=PAL["oak"], outline=PAL["walnut"], width=3)

    # Charming chunky friendly T-Rex silhouette (sage green + warm cream belly!)
    # Tail + back + head polygon
    dino_body = [
        (82, 452), (168, 412), (222, 336), (264, 244), (314, 198),
        (398, 202), (420, 232), (416, 264), (344, 272), (394, 286),
        (386, 308), (318, 308), (298, 368), (292, 466), (236, 496),
        (158, 488),
    ]
    d.polygon(dino_body, fill=PAL["sage_dark"], outline=PAL["charcoal"], width=4)
    # Soft cream belly stripe
    d.polygon([(284, 344), (312, 360), (296, 456), (254, 478), (266, 396)], fill=PAL["cream"])
    # Back ridges (mustard triangles!)
    for rx, ry in [(152, 408), (186, 378), (216, 334), (242, 286), (268, 240)]:
        d.polygon([(rx - 8, ry + 8), (rx - 14, ry - 12), (rx + 8, ry - 4)], fill=PAL["mustard"], outline=PAL["charcoal"], width=2)
    # Tiny cute T-Rex arm
    d.line([(304, 358), (344, 370), (350, 384)], fill=PAL["charcoal"], width=8)
    d.line([(304, 358), (344, 370), (350, 384)], fill=PAL["sage"], width=4)
    # Muscular hind legs + claws
    d.polygon([(224, 462), (268, 462), (258, 562), (292, 562), (292, 574), (226, 574), (232, 514)], fill=PAL["sage_dark"], outline=PAL["charcoal"], width=4)
    d.polygon([(176, 472), (216, 472), (196, 562), (224, 562), (224, 574), (166, 574), (180, 518)], fill=PAL["sage"], outline=PAL["charcoal"], width=4)
    # Friendly eye & cheerful smile teeth
    d.ellipse([334, 222, 354, 242], fill=PAL["cream"], outline=PAL["charcoal"], width=3)
    d.ellipse([341, 228, 350, 237], fill=PAL["charcoal"])
    for tx in (354, 370, 386):
        d.polygon([(tx, 266), (tx + 5, 278), (tx + 10, 266)], fill=PAL["cream"])

    # Field-guide callout boxes at bottom (footprint + scale note)
    d.rounded_rectangle([62, 614, 226, 704], radius=10, fill=PAL["cream"], outline=PAL["walnut"], width=3)
    # Footprint icon
    d.ellipse([104, 650, 144, 684], fill=PAL["brick"])
    d.polygon([(110, 656), (98, 628), (118, 646)], fill=PAL["brick"])
    d.polygon([(124, 650), (124, 622), (134, 650)], fill=PAL["brick"])
    d.polygon([(136, 656), (152, 630), (144, 660)], fill=PAL["brick"])
    d.text((178, 658), "JEJAK\n60 CM", fill=PAL["charcoal"], font=load_font(15, "bold"), anchor="mm")

    d.rounded_rectangle([244, 614, 450, 704], radius=10, fill=PAL["cream"], outline=PAL["walnut"], width=3)
    d.text((347, 642), "TINGGI: 6 METER", fill=PAL["brick_dark"], font=load_font(17, "bold"), anchor="mm")
    d.text((347, 676), "RAJA DINO KEREN!", fill=PAL["sage_dark"], font=load_font(17, "bold"), anchor="mm")

    # Header typography
    d.text((W // 2, 82), "TYRANNOSAURUS", fill=PAL["brick_dark"], font=load_font(38, "serif"), anchor="mm")
    d.text((W // 2, 126), "— REX · SERI DINO #01 —", fill=PAL["walnut"], font=load_font(20, "bold"), anchor="mm")

    img = apply_paper_grain(img, seed=403, strength=0.065)
    draw_masking_tape(img, 60, 34, 86, 24, -26)
    draw_masking_tape(img, W - 58, 36, 90, 24, 34)
    draw_masking_tape(img, 58, H - 36, 80, 24, 30)
    draw_masking_tape(img, W - 56, H - 36, 84, 24, -28)
    return img


# ---------------------------------------------------------------------------
# 4. tex_poster_mecha_v4.png (512x768) — Blue-Grid Mecha-Bot Blueprint Poster
# ---------------------------------------------------------------------------
def gen_poster_mecha() -> Image.Image:
    W, H = 512, 768
    img = Image.new("RGB", (W, H), PAL["denim_dark"])
    d = ImageDraw.Draw(img)

    # Blueprint technical drafting grid
    for x in range(24, W - 24, 24):
        col = (62, 92, 124) if (x - 24) % 96 != 0 else (84, 120, 156)
        d.line([(x, 24), (x, H - 24)], fill=col, width=1)
    for y in range(24, H - 24, 24):
        col = (62, 92, 124) if (y - 24) % 96 != 0 else (84, 120, 156)
        d.line([(24, y), (W - 24, y)], fill=col, width=1)

    d.rectangle([24, 24, W - 25, H - 25], outline=PAL["cream"], width=4)
    d.rectangle([34, 34, W - 35, H - 35], outline=PAL["cream"], width=2)

    # Header block
    d.text((W // 2, 76), "ROBO-SYIRA MK.1", fill=PAL["cream"], font=load_font(34, "mono"), anchor="mm")
    d.text((W // 2, 112), "BLUEPRINT ROBOT KARDUS + PER", fill=PAL["mustard_light"], font=load_font(17, "mono"), anchor="mm")

    # Technical Mecha-Bot schematic (clean cream drafting lines + warm accents!)
    # Antenna
    d.line([(256, 156), (256, 198)], fill=PAL["cream"], width=4)
    d.ellipse([246, 144, 266, 164], fill=PAL["mustard"], outline=PAL["cream"], width=3)
    # Head box + visor eyes
    d.rounded_rectangle([196, 198, 316, 276], radius=12, fill=(52, 80, 110), outline=PAL["cream"], width=4)
    d.rounded_rectangle([212, 218, 300, 254], radius=8, fill=PAL["denim_dark"], outline=PAL["mustard_light"], width=3)
    d.ellipse([226, 226, 246, 246], fill=PAL["mustard_light"])
    d.ellipse([266, 226, 286, 246], fill=PAL["mustard_light"])
    # Neck
    d.rectangle([238, 276, 274, 298], fill=PAL["denim"], outline=PAL["cream"], width=3)
    # Torso chest with gear & battery core!
    d.rounded_rectangle([168, 298, 344, 466], radius=14, fill=(52, 80, 110), outline=PAL["cream"], width=4)
    d.rectangle([192, 326, 320, 412], outline=PAL["cream"], width=2)
    # Gear icon inside chest
    d.ellipse([226, 340, 286, 400], outline=PAL["mustard_light"], width=4)
    d.ellipse([246, 360, 266, 380], fill=PAL["mustard_light"])
    for ang in range(0, 360, 45):
        r1, r2 = 30, 38
        a = math.radians(ang)
        d.line([(256 + math.cos(a) * r1, 370 + math.sin(a) * r1),
                (256 + math.cos(a) * r2, 370 + math.sin(a) * r2)], fill=PAL["mustard_light"], width=6)
    # Chest buttons
    d.ellipse([204, 428, 224, 448], fill=PAL["brick"], outline=PAL["cream"], width=2)
    d.ellipse([246, 428, 266, 448], fill=PAL["mustard"], outline=PAL["cream"], width=2)
    d.ellipse([288, 428, 308, 448], fill=PAL["sage_light"], outline=PAL["cream"], width=2)

    # Left & Right arms (spring joints + pincer claws!)
    for side in (-1, 1):
        sx = 168 if side < 0 else 344
        ax = sx + side * 48
        d.ellipse([sx - 12, 314, sx + 12, 338], fill=PAL["mustard"], outline=PAL["cream"], width=3)
        d.line([(sx, 326), (ax, 380), (ax - side * 8, 442)], fill=PAL["cream"], width=12)
        d.line([(sx, 326), (ax, 380), (ax - side * 8, 442)], fill=PAL["denim"], width=6)
        # Claw pincer
        cx, cy = ax - side * 8, 456
        d.arc([cx - 22, cy - 18, cx + 22, cy + 24], 20, 160, fill=PAL["cream"], width=5)

    # Legs (coiled pen-spring shins + chunky bottle-cap boots!)
    for lx in (206, 306):
        d.rectangle([lx - 22, 466, lx + 22, 520], fill=(52, 80, 110), outline=PAL["cream"], width=3)
        # Spring zig-zag
        pts = [(lx - 14, 524), (lx + 14, 538), (lx - 14, 552), (lx + 14, 566), (lx - 14, 580)]
        d.line(pts, fill=PAL["mustard_light"], width=4)
        # Boot
        d.rounded_rectangle([lx - 32, 580, lx + 32, 616], radius=10, fill=(52, 80, 110), outline=PAL["cream"], width=4)

    # Callout arrows & blueprint notes
    f_note = load_font(15, "mono")
    d.line([(320, 232), (382, 206)], fill=PAL["mustard_light"], width=2)
    d.text((434, 204), "SENSOR\nMATA", fill=PAL["cream"], font=f_note, anchor="mm")
    d.line([(332, 550), (388, 538)], fill=PAL["mustard_light"], width=2)
    d.text((434, 538), "PER\nPULPEN", fill=PAL["cream"], font=f_note, anchor="mm")
    d.line([(174, 370), (118, 370)], fill=PAL["mustard_light"], width=2)
    d.text((80, 370), "GEAR\nMESIN", fill=PAL["cream"], font=f_note, anchor="mm")

    # Bottom title block (engineering stamp)
    d.rectangle([48, 650, W - 48, 720], outline=PAL["cream"], width=2)
    d.line([(290, 650), (290, 720)], fill=PAL["cream"], width=2)
    d.text((168, 672), "DESAINER: SYIRA", fill=PAL["cream"], font=load_font(18, "mono"), anchor="mm")
    d.text((168, 700), "STATUS: SUPER KEREN", fill=PAL["mustard_light"], font=load_font(15, "mono"), anchor="mm")
    d.text((376, 685), "SKALA 1:10", fill=PAL["cream"], font=load_font(20, "mono"), anchor="mm")

    img = apply_paper_grain(img, seed=404, strength=0.055)
    draw_masking_tape(img, 58, 34, 86, 24, -30)
    draw_masking_tape(img, W - 56, 36, 86, 24, 28)
    return img


# ---------------------------------------------------------------------------
# 5. tex_drawing_family_v4.png (512x512) — Sweet Crooked Kid Crayon Drawing
# ---------------------------------------------------------------------------
def gen_drawing_family() -> Image.Image:
    W = H = 512
    img = Image.new("RGB", (W, H), (242, 235, 220))
    d = ImageDraw.Draw(img)

    # Light sky crayon scribble at top
    for y in range(28, 128, 12):
        draw_crayon_stroke(img, [(26, y), (190, y + 5), (360, y - 4), (486, y + 3)], (142, 174, 200), 10, seed=500 + y)

    # Green grassy hill at bottom
    for y in range(380, 488, 11):
        draw_crayon_stroke(img, [(22, y), (180, y - 6), (340, y + 5), (490, y - 3)], PAL["sage"], 11, seed=600 + y)

    # Smiling mustard crayon sun in top-left corner
    d.ellipse([44, 42, 118, 116], fill=PAL["mustard_light"], outline=PAL["mustard"], width=5)
    for ang in range(0, 360, 40):
        a = math.radians(ang)
        draw_crayon_stroke(img, [(81 + math.cos(a) * 44, 79 + math.sin(a) * 44),
                                 (81 + math.cos(a) * 62, 79 + math.sin(a) * 62)], PAL["mustard"], 5, seed=700 + ang)
    d.ellipse([66, 68, 74, 76], fill=PAL["charcoal"])
    d.ellipse([88, 68, 96, 76], fill=PAL["charcoal"])
    d.arc([66, 76, 96, 98], 15, 165, fill=PAL["charcoal"], width=3)

    # Puffy clouds
    draw_cloud(d, 260, 82, 46, (250, 247, 238), outline=PAL["denim_light"])
    draw_cloud(d, 412, 92, 40, (250, 247, 238), outline=PAL["denim_light"])

    # Little cozy house on the right
    draw_crayon_stroke(img, [(378, 290), (464, 290), (464, 386), (378, 386), (378, 290)], PAL["oak"], 6, seed=710)
    draw_crayon_stroke(img, [(366, 292), (421, 236), (476, 292), (366, 292)], PAL["brick"], 7, seed=711)
    d.rectangle([408, 336, 434, 384], fill=PAL["walnut"])

    # Helper to draw charming kid stick-figure family members
    def draw_kid_person(cx, foot_y, h_px, shirt_col, seed_base, is_doll=False):
        head_r = max(12, int(h_px * 0.16))
        head_y = foot_y - h_px + head_r
        neck_y = head_y + head_r
        hip_y = foot_y - int(h_px * 0.36)
        # Head
        d.ellipse([cx - head_r, head_y - head_r, cx + head_r, head_y + head_r], fill=(246, 224, 198), outline=PAL["charcoal"], width=4)
        # Eyes & smile
        if is_doll:
            # Cute little beanie & button eyes for SK_SeamDoll!
            d.chord([cx - head_r - 2, head_y - head_r - 6, cx + head_r + 2, head_y + 2], 180, 360, fill=PAL["brick"])
            d.ellipse([cx - 6, head_y - 2, cx - 2, head_y + 2], fill=PAL["charcoal"])
            d.ellipse([cx + 2, head_y - 2, cx + 6, head_y + 2], fill=PAL["charcoal"])
        else:
            d.ellipse([cx - 7, head_y - 5, cx - 3, head_y - 1], fill=PAL["charcoal"])
            d.ellipse([cx + 3, head_y - 5, cx + 7, head_y - 1], fill=PAL["charcoal"])
            d.arc([cx - 9, head_y - 2, cx + 9, head_y + 10], 15, 165, fill=PAL["charcoal"], width=3)
        # Body triangle/shirt
        bw = max(14, int(h_px * 0.22))
        d.polygon([(cx, neck_y), (cx - bw, hip_y), (cx + bw, hip_y)], fill=shirt_col, outline=PAL["charcoal"], width=4)
        # Arms
        arm_y = neck_y + int((hip_y - neck_y) * 0.35)
        draw_crayon_stroke(img, [(cx - bw * 0.5, arm_y), (cx - bw * 1.5, arm_y + 14)], PAL["charcoal"], 5, seed_base + 1)
        draw_crayon_stroke(img, [(cx + bw * 0.5, arm_y), (cx + bw * 1.5, arm_y + 14)], PAL["charcoal"], 5, seed_base + 2)
        # Legs
        draw_crayon_stroke(img, [(cx - bw * 0.4, hip_y), (cx - bw * 0.55, foot_y)], PAL["charcoal"], 5, seed_base + 3)
        draw_crayon_stroke(img, [(cx + bw * 0.4, hip_y), (cx + bw * 0.55, foot_y)], PAL["charcoal"], 5, seed_base + 4)

    # Parent 1, Parent 2, Syira (center-right), and tiny cloth doll friend!
    draw_kid_person(108, 396, 178, PAL["denim"], 720)
    draw_kid_person(192, 398, 168, PAL["brick"], 730)
    draw_kid_person(268, 402, 122, PAL["mustard"], 740)
    draw_kid_person(324, 404, 62, PAL["denim_light"], 750, is_doll=True)

    # Sweet warm terracotta crayon heart floating above Syira & cloth doll!
    hx, hy = 296, 224
    d.ellipse([hx - 22, hy - 14, hx + 2, hy + 10], fill=PAL["brick"])
    d.ellipse([hx - 2, hy - 14, hx + 22, hy + 10], fill=PAL["brick"])
    d.polygon([(hx - 20, hy + 2), (hx + 20, hy + 2), (hx, hy + 28)], fill=PAL["brick"])

    # Crooked child crayon label at bottom
    f_hand = load_font(28, "marker")
    d.text((256, 456), "KELUARGA SYIRA + BONEKA", fill=PAL["charcoal"], font=f_hand, anchor="mm")

    img = apply_paper_grain(img, seed=405, strength=0.075)
    draw_masking_tape(img, 256, 24, 96, 26, -4)
    return img


# ---------------------------------------------------------------------------
# 6. tex_sign_secretbase_v4.png (1024x512) — "MARKAS RAHASIA" Cardboard Fort Sign
# ---------------------------------------------------------------------------
def gen_sign_secretbase() -> Image.Image:
    W, H = 1024, 512
    img = apply_cardboard_grain(W, H, seed=406)
    d = ImageDraw.Draw(img)

    # Darkened torn/folded cardboard edges
    d.rectangle([10, 10, W - 11, H - 11], outline=PAL["kraft_dark"], width=12)
    # Chunky hand-drawn marker border frame (slightly crooked & energetic!)
    draw_wobbly_line(d, 34, 38, W - 36, 32, PAL["charcoal"], 7, seed=801, wobble=3.5)
    draw_wobbly_line(d, W - 36, 32, W - 32, H - 36, PAL["charcoal"], 7, seed=802, wobble=3.5)
    draw_wobbly_line(d, W - 32, H - 36, 38, H - 30, PAL["charcoal"], 7, seed=803, wobble=3.5)
    draw_wobbly_line(d, 38, H - 30, 34, 38, PAL["charcoal"], 7, seed=804, wobble=3.5)

    # Main bold marker lettering (generous breathing room inside border & beside doodle bot)
    f_title = load_font(72, "marker")
    f_sub = load_font(40, "marker")
    d.text((426, 154), "MARKAS RAHASIA", fill=PAL["charcoal"], font=f_title, anchor="mm")
    # Hand-drawn brick-red double underline
    draw_wobbly_line(d, 102, 204, 748, 200, PAL["brick_dark"], 8, seed=805, wobble=3.0)
    draw_wobbly_line(d, 122, 220, 732, 218, PAL["brick_dark"], 5, seed=806, wobble=2.5)

    d.text((426, 314), "YG GAK KEREN", fill=PAL["brick_dark"], font=f_sub, anchor="mm")
    d.text((426, 376), "DILARANG MASUK!", fill=PAL["charcoal"], font=f_sub, anchor="mm")

    # Cute smiling doodle bot on the right side!
    bx, by = 886, 266
    # Antenna
    draw_wobbly_line(d, bx, by - 96, bx + 4, by - 62, PAL["charcoal"], 5, seed=810)
    d.ellipse([bx - 10, by - 114, bx + 12, by - 92], fill=PAL["mustard"], outline=PAL["charcoal"], width=4)
    # Head
    d.rounded_rectangle([bx - 56, by - 62, bx + 56, by + 22], radius=14, fill=(214, 184, 140), outline=PAL["charcoal"], width=6)
    d.ellipse([bx - 30, by - 36, bx - 12, by - 18], fill=PAL["charcoal"])
    d.ellipse([bx + 12, by - 36, bx + 30, by - 18], fill=PAL["charcoal"])
    d.arc([bx - 28, by - 16, bx + 28, by + 12], 15, 165, fill=PAL["charcoal"], width=5)
    # Body box
    d.rounded_rectangle([bx - 48, by + 28, bx + 48, by + 114], radius=10, fill=(208, 174, 128), outline=PAL["charcoal"], width=6)
    # Lightning bolt on chest
    d.polygon([(bx + 4, by + 44), (bx - 14, by + 74), (bx + 2, by + 74), (bx - 8, by + 102), (bx + 18, by + 68), (bx + 2, by + 68)], fill=PAL["brick_dark"])

    # Crooked hand-drawn stars around corners
    draw_star(d, 96, 86, 26, 11, PAL["mustard"], outline=PAL["charcoal"], width=3, rot_deg=-78)
    draw_star(d, 804, 86, 22, 10, PAL["mustard"], outline=PAL["charcoal"], width=3, rot_deg=-102)
    draw_star(d, 104, 428, 22, 10, PAL["brick"], outline=PAL["charcoal"], width=3, rot_deg=-84)

    # Masking tape strips holding sign up
    draw_masking_tape(img, 140, 26, 116, 32, -12)
    draw_masking_tape(img, W - 145, 28, 116, 32, 14)
    return img


# ---------------------------------------------------------------------------
# 7. tex_sign_cooljunk_v4.png (512x256) — "BARANG KEREN" Scrap Box Label
# ---------------------------------------------------------------------------
def gen_sign_cooljunk() -> Image.Image:
    W, H = 512, 256
    img = apply_cardboard_grain(W, H, seed=407)
    d = ImageDraw.Draw(img)

    # Slightly tilted cream sticky-paper label taped onto cardboard
    d.rounded_rectangle([24, 24, W - 24, H - 24], radius=12, fill=PAL["paper"], outline=PAL["charcoal"], width=5)
    d.text((W // 2, 86), "BARANG KEREN", fill=PAL["charcoal"], font=load_font(48, "marker"), anchor="mm")
    draw_wobbly_line(d, 68, 122, W - 68, 120, PAL["brick_dark"], 5, seed=820, wobble=2.0)

    # Sketched scrap icons underneath: Gear, Pen Spring, Hex Bolt, Wooden Button!
    # 1. Gear
    gx, gy = 110, 178
    d.ellipse([gx - 22, gy - 22, gx + 22, gy + 22], outline=PAL["charcoal"], width=4)
    d.ellipse([gx - 8, gy - 8, gx + 8, gy + 8], fill=PAL["charcoal"])
    for ang in range(0, 360, 45):
        a = math.radians(ang)
        d.line([(gx + math.cos(a) * 20, gy + math.sin(a) * 20),
                (gx + math.cos(a) * 29, gy + math.sin(a) * 29)], fill=PAL["charcoal"], width=5)

    # 2. Coiled spring
    sx, sy = 210, 178
    spts = [(sx - 26, sy - 14), (sx - 14, sy + 16), (sx - 2, sy - 16), (sx + 10, sy + 16), (sx + 22, sy - 16), (sx + 30, sy + 10)]
    d.line(spts, fill=PAL["denim_dark"], width=5, joint="curve")

    # 3. Hex bolt
    bx, by = 310, 178
    d.rectangle([bx - 8, by - 10, bx + 8, by + 26], fill=PAL["paper_dark"], outline=PAL["charcoal"], width=4)
    d.rectangle([bx - 18, by - 24, bx + 18, by - 6], fill=PAL["oak"], outline=PAL["charcoal"], width=4)
    d.line([(bx - 7, by + 4), (bx + 7, by + 4)], fill=PAL["charcoal"], width=2)
    d.line([(bx - 7, by + 13), (bx + 7, by + 13)], fill=PAL["charcoal"], width=2)

    # 4. 4-hole wooden button
    ux, uy = 406, 178
    d.ellipse([ux - 24, uy - 24, ux + 24, uy + 24], fill=PAL["mustard_light"], outline=PAL["charcoal"], width=4)
    d.ellipse([ux - 17, uy - 17, ux + 17, uy + 17], outline=PAL["walnut"], width=2)
    for dx, dy in [(-6, -6), (6, -6), (-6, 6), (6, 6)]:
        d.ellipse([ux + dx - 3, uy + dy - 3, ux + dx + 3, uy + dy + 3], fill=PAL["charcoal"])

    img = apply_paper_grain(img, seed=407, strength=0.05)
    draw_masking_tape(img, 76, 26, 78, 22, -22)
    draw_masking_tape(img, W - 76, 26, 78, 22, 18)
    return img


# ---------------------------------------------------------------------------
# 8. tex_sketchbook_open_v4.png (1024x512) — Open Cotton Doodle Sketchbook
# ---------------------------------------------------------------------------
def gen_sketchbook_open() -> Image.Image:
    W, H = 1024, 512
    img = Image.new("RGB", (W, H), PAL["paper"])
    d = ImageDraw.Draw(img)

    # Outer dark book cover rim
    d.rectangle([0, 0, W - 1, H - 1], outline=PAL["walnut"], width=12)
    # Faint notebook rules on right page
    for y in range(74, H - 44, 34):
        d.line([(544, y), (W - 38, y)], fill=(214, 206, 190), width=1)

    # Spine crease gradient in center (X=512)
    arr = np.asarray(img, dtype=np.float32)
    xs = np.arange(W, dtype=np.float32)[None, :]
    crease = np.exp(-((xs - 512.0) / 26.0) ** 2) * 0.22
    arr = arr * (1.0 - crease[:, :, None])
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGB")
    d = ImageDraw.Draw(img)
    d.line([(512, 10), (512, H - 10)], fill=(120, 108, 92), width=3)

    pencil = (78, 74, 70)
    pencil_soft = (128, 120, 110)

    # LEFT PAGE: Syira's pencil doodle of his handmade cloth doll (SK_SeamDoll) with back spool!
    d.text((258, 52), "TEMANKU (BONEKA KAIN)", fill=pencil, font=load_font(24, "hand"), anchor="mm")
    # Doll sketch
    cx, cy = 236, 232
    # Beanie + pom-pom
    d.chord([cx - 56, cy - 118, cx + 56, cy - 28], 180, 360, fill=(216, 168, 152), outline=pencil, width=4)
    d.ellipse([cx - 14, cy - 134, cx + 14, cy - 106], fill=PAL["cream"], outline=pencil, width=3)
    # Round plush head + button eyes + stitched smile
    d.ellipse([cx - 52, cy - 82, cx + 52, cy + 16], fill=(242, 232, 212), outline=pencil, width=4)
    d.ellipse([cx - 26, cy - 42, cx - 8, cy - 24], fill=pencil)
    d.ellipse([cx + 8, cy - 42, cx + 26, cy - 24], fill=pencil)
    d.arc([cx - 18, cy - 24, cx + 18, cy + 2], 20, 160, fill=pencil, width=3)
    # Scarf + denim overalls body
    d.rounded_rectangle([cx - 46, cy + 14, cx + 46, cy + 36], radius=8, fill=(212, 148, 128), outline=pencil, width=3)
    d.rounded_rectangle([cx - 44, cy + 36, cx + 44, cy + 128], radius=12, fill=(142, 166, 190), outline=pencil, width=4)
    # Arms & legs
    draw_wobbly_line(d, cx - 44, cy + 52, cx - 86, cy + 92, pencil, 6, seed=830)
    draw_wobbly_line(d, cx + 44, cy + 52, cx + 88, cy + 78, pencil, 6, seed=831)
    draw_wobbly_line(d, cx - 20, cy + 128, cx - 26, cy + 190, pencil, 7, seed=832)
    draw_wobbly_line(d, cx + 20, cy + 128, cx + 26, cy + 190, pencil, 7, seed=833)

    # Back wooden thread spool callout sketch beside doll!
    sx, sy = 382, 260
    d.rectangle([sx - 30, sy - 44, sx + 30, sy - 30], fill=(208, 176, 134), outline=pencil, width=3)
    d.rectangle([sx - 30, sy + 30, sx + 30, sy + 44], fill=(208, 176, 134), outline=pencil, width=3)
    d.rectangle([sx - 20, sy - 30, sx + 20, sy + 30], fill=PAL["mustard_light"], outline=pencil, width=3)
    for wy in range(sy - 24, sy + 28, 7):
        d.line([(sx - 20, wy), (sx + 20, wy)], fill=pencil_soft, width=2)
    draw_wobbly_line(d, sx - 32, sy, cx + 48, cy + 62, pencil, 2, seed=834)
    d.text((sx, sy + 64), "GULUNGAN\nBENANG", fill=pencil, font=load_font(16, "hand"), anchor="mm")
    # Stitched red heart
    d.ellipse([104, 152, 128, 176], fill=PAL["brick"])
    d.ellipse([124, 152, 148, 176], fill=PAL["brick"])
    d.polygon([(106, 168), (146, 168), (126, 194)], fill=PAL["brick"])

    # RIGHT PAGE: Syira's Rocket-Car Toy Blueprint doodle!
    d.text((768, 52), "IDE MOBIL ROKET!", fill=pencil, font=load_font(26, "hand"), anchor="mm")
    # Cardboard box car chassis
    d.rounded_rectangle([626, 210, 886, 304], radius=10, fill=(224, 204, 170), outline=pencil, width=4)
    # Nose cone
    d.polygon([(886, 210), (948, 257), (886, 304)], fill=(214, 148, 132), outline=pencil, width=4)
    # Bottle-cap wheels
    for wx in (686, 836):
        d.ellipse([wx - 34, 276, wx + 34, 344], fill=(160, 176, 192), outline=pencil, width=4)
        d.ellipse([wx - 14, 296, wx + 14, 324], fill=PAL["paper"], outline=pencil, width=3)
    # Pen-spring rear booster
    d.polygon([(584, 228), (626, 236), (626, 282), (584, 290)], fill=PAL["mustard_light"], outline=pencil, width=3)
    draw_wobbly_line(d, 582, 244, 548, 236, PAL["brick"], 4, seed=835)
    draw_wobbly_line(d, 582, 260, 540, 260, PAL["mustard"], 4, seed=836)
    draw_wobbly_line(d, 582, 276, 548, 284, PAL["brick"], 4, seed=837)
    # Little labels
    f_note = load_font(18, "hand")
    d.text((756, 176), "BODY KARDUS + MAGNET", fill=pencil, font=f_note, anchor="mm")
    d.text((760, 384), "RODA TUTUP BOTOL + PER PULPEN", fill=pencil, font=f_note, anchor="mm")
    d.text((760, 434), "CATATAN: SIMPAN DI KOTAK BARANG KEREN!", fill=PAL["brick_dark"], font=load_font(18, "bold"), anchor="mm")

    img = apply_paper_grain(img, seed=408, strength=0.06, warm_vignette=0.05)
    return img


# ---------------------------------------------------------------------------
# 9. tex_comic_spread_v4.png (1024x512) — Matte Vintage Kid Comic Spread
# ---------------------------------------------------------------------------
def gen_comic_spread() -> Image.Image:
    W, H = 1024, 512
    img = Image.new("RGB", (W, H), (235, 224, 198))
    d = ImageDraw.Draw(img)

    # 2-page comic panel grid (3 panels left page, 3 panels right page)
    # Left Page Panels
    # P1 (top-left): Space comet streak!
    d.rectangle([32, 28, 482, 226], fill=PAL["denim_dark"], outline=PAL["charcoal"], width=5)
    d.polygon([(46, 190), (310, 74), (344, 128), (74, 212)], fill=PAL["mustard_light"])
    d.ellipse([292, 66, 366, 140], fill=PAL["brick"], outline=PAL["charcoal"], width=4)
    draw_star(d, 412, 86, 18, 8, PAL["cream"])
    draw_star(d, 118, 78, 14, 6, PAL["cream"])
    d.rounded_rectangle([54, 42, 230, 88], radius=14, fill=PAL["cream"], outline=PAL["charcoal"], width=3)
    d.text((142, 65), "WUUUSH!!", fill=PAL["brick_dark"], font=load_font(26, "marker"), anchor="mm")

    # P2 (bottom-left): Hero toy-robot leaping!
    d.rectangle([32, 246, 250, 482], fill=PAL["mustard_light"], outline=PAL["charcoal"], width=5)
    # Action speed rays
    for ang in range(0, 360, 30):
        a = math.radians(ang)
        d.line([(140, 370), (140 + math.cos(a) * 100, 370 + math.sin(a) * 100)], fill=(238, 212, 148), width=4)
    d.rounded_rectangle([104, 314, 178, 396], radius=10, fill=PAL["brick"], outline=PAL["charcoal"], width=4)
    d.rounded_rectangle([114, 276, 168, 316], radius=8, fill=PAL["cream"], outline=PAL["charcoal"], width=4)
    d.ellipse([124, 288, 136, 300], fill=PAL["denim_dark"])
    d.ellipse([146, 288, 158, 300], fill=PAL["denim_dark"])
    d.text((140, 444), "KLANK!!", fill=PAL["charcoal"], font=load_font(28, "marker"), anchor="mm")

    # P3 (bottom-mid-left): Friendly dinosaur pal cheering
    d.rectangle([266, 246, 482, 482], fill=PAL["sage_light"], outline=PAL["charcoal"], width=5)
    # Dino head + snout + back ridges + grin
    d.polygon([(312, 476), (318, 368), (350, 326), (434, 328), (452, 356), (444, 386), (392, 392), (416, 404), (398, 424), (376, 422), (372, 476)],
              fill=PAL["sage_dark"], outline=PAL["charcoal"], width=4)
    d.polygon([(318, 368), (304, 356), (324, 344)], fill=PAL["mustard"], outline=PAL["charcoal"], width=2)
    d.polygon([(314, 402), (298, 392), (318, 380)], fill=PAL["mustard"], outline=PAL["charcoal"], width=2)
    d.ellipse([362, 344, 384, 366], fill=PAL["cream"], outline=PAL["charcoal"], width=3)
    d.ellipse([370, 350, 379, 359], fill=PAL["charcoal"])
    d.rounded_rectangle([282, 260, 466, 308], radius=14, fill=PAL["cream"], outline=PAL["charcoal"], width=3)
    d.text((374, 284), "AYO CEPAT!", fill=PAL["charcoal"], font=load_font(22, "marker"), anchor="mm")

    # Right Page Panels
    # P4 (top-right): Rocket zoom across city rooftops
    d.rectangle([542, 28, 992, 266], fill=(122, 158, 180), outline=PAL["charcoal"], width=5)
    # Rooftops silhouettes
    d.rectangle([546, 206, 650, 262], fill=PAL["brick_dark"])
    d.rectangle([660, 184, 780, 262], fill=PAL["walnut"])
    d.rectangle([790, 210, 900, 262], fill=PAL["denim_dark"])
    d.rectangle([906, 190, 988, 262], fill=PAL["brick"])
    # Zooming mini rocket
    d.polygon([(706, 108), (854, 108), (906, 134), (854, 160), (706, 160)], fill=PAL["brick"], outline=PAL["charcoal"], width=4)
    d.ellipse([782, 118, 814, 150], fill=PAL["cream"], outline=PAL["charcoal"], width=3)
    d.polygon([(706, 114), (634, 134), (706, 154)], fill=PAL["mustard_light"])
    d.rounded_rectangle([564, 44, 774, 92], radius=14, fill=PAL["cream"], outline=PAL["charcoal"], width=3)
    d.text((669, 68), "GAS TERUS!!", fill=PAL["brick_dark"], font=load_font(24, "marker"), anchor="mm")

    # P5 (bottom-mid-right): Gears & spring gadget close-up
    d.rectangle([542, 284, 756, 482], fill=PAL["paper"], outline=PAL["charcoal"], width=5)
    d.ellipse([604, 336, 694, 426], fill=PAL["mustard"], outline=PAL["charcoal"], width=4)
    d.ellipse([632, 364, 666, 398], fill=PAL["paper"], outline=PAL["charcoal"], width=4)
    d.text((649, 308), "TURBO AKTIF!", fill=PAL["denim_dark"], font=load_font(20, "bold"), anchor="mm")

    # P6 (bottom-right): Victory star panel with crisp caption banner!
    d.rectangle([774, 284, 992, 482], fill=PAL["brick"], outline=PAL["charcoal"], width=5)
    draw_star(d, 883, 376, 74, 34, PAL["mustard_light"], outline=PAL["charcoal"], width=4)
    d.rounded_rectangle([792, 422, 974, 466], radius=8, fill=PAL["cream"], outline=PAL["charcoal"], width=3)
    d.text((883, 444), "BERSAMBUNG!", fill=PAL["charcoal"], font=load_font(19, "marker"), anchor="mm")

    # Center gutter crease shadow
    arr = np.asarray(img, dtype=np.float32)
    xs = np.arange(W, dtype=np.float32)[None, :]
    crease = np.exp(-((xs - 512.0) / 22.0) ** 2) * 0.24
    arr = arr * (1.0 - crease[:, :, None])
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGB")
    img = apply_paper_grain(img, seed=409, strength=0.065)
    return img


# ---------------------------------------------------------------------------
# 10. tex_heightchart_doorframe_v4.png (256x1024) — Doorframe Crayon Height Marks
# ---------------------------------------------------------------------------
def gen_heightchart_doorframe() -> Image.Image:
    W, H = 256, 1024
    # Painted warm cream wood doorframe strip with subtle vertical wood grain
    arr = np.zeros((H, W, 3), dtype=np.float32)
    base = np.array([234, 224, 204], dtype=np.float32) / 255.0
    arr[:, :] = base
    x = np.arange(W, dtype=np.float32)[None, :]
    wood_streak = fbm_2d(H, W, [(8, 0.4), (32, 0.35), (96, 0.25)], seed=410)
    grain_x = np.sin(x * 0.22 + wood_streak * 5.0) * 0.022
    arr = arr + grain_x[:, :, None] + (wood_streak[:, :, None] - 0.5) * 0.04
    img = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")
    d = ImageDraw.Draw(img)

    # Subtle vertical trim edge shading
    d.rectangle([0, 0, 14, H - 1], fill=(214, 202, 180))
    d.rectangle([W - 15, 0, W - 1, H - 1], fill=(214, 202, 180))

    # Playful header at top
    d.text((W // 2, 74), "TINGGI", fill=PAL["denim_dark"], font=load_font(30, "marker"), anchor="mm")
    d.text((W // 2, 114), "SYIRA!", fill=PAL["brick_dark"], font=load_font(36, "marker"), anchor="mm")
    draw_star(d, W // 2, 162, 20, 9, PAL["mustard"], outline=PAL["charcoal"], width=2)

    # Crayon ruler minor tick marks along left edge
    for ty in range(220, H - 60, 26):
        tl = 36 if (ty - 220) % 78 == 0 else 20
        draw_crayon_stroke(img, [(20, ty), (20 + tl, ty + 1)], PAL["walnut"], 3, seed=900 + ty)

    # 3 Big Milestone Crayon Marks: 8 thn (top), 7 thn (mid), 6 thn (lower)
    marks = [
        (332, "8 thn", PAL["brick"], "SYIRA"),
        (548, "7 thn", PAL["denim"], "NAIK!"),
        (764, "6 thn", PAL["sage_dark"], "KECIL"),
    ]
    f_age = load_font(38, "marker")
    f_sm = load_font(22, "marker")
    for my, label, col, note in marks:
        draw_crayon_stroke(img, [(22, my), (222, my - 3)], col, 9, seed=950 + my)
        d.text((130, my - 30), label, fill=col, font=f_age, anchor="mm")
        d.text((136, my + 24), note, fill=PAL["charcoal"], font=f_sm, anchor="mm")
        draw_star(d, 214, my - 28, 16, 7, PAL["mustard"], outline=col, width=2)

    # Cute little crayon smiley at the bottom
    d.ellipse([96, 872, 160, 936], fill=PAL["mustard_light"], outline=PAL["charcoal"], width=4)
    d.ellipse([114, 892, 122, 900], fill=PAL["charcoal"])
    d.ellipse([134, 892, 142, 900], fill=PAL["charcoal"])
    d.arc([112, 900, 144, 922], 15, 165, fill=PAL["charcoal"], width=3)

    img = apply_paper_grain(img, seed=410, strength=0.04, warm_vignette=0.03)
    return img


# ---------------------------------------------------------------------------
# 11. tex_quilt_starcloud_v4.png (1024x1024) — Faded Denim Star & Cloud Patchwork Quilt
# ---------------------------------------------------------------------------
def gen_quilt_starcloud() -> Image.Image:
    W = H = 1024
    img = Image.new("RGB", (W, H), PAL["denim"])
    d = ImageDraw.Draw(img)

    # 4x4 cozy patchwork squares in faded denim, warm cream, muted brick, and soft mustard-oat!
    patch_colors = [
        (PAL["denim"], PAL["cream"], PAL["denim_light"], PAL["cream"]),
        (PAL["cream"], (166, 94, 78), PAL["cream"], PAL["denim"]),
        (PAL["denim_light"], PAL["cream"], PAL["denim"], (196, 162, 102)),
        (PAL["cream"], PAL["denim"], (166, 94, 78), PAL["cream"]),
    ]
    cell = W // 4
    for r in range(4):
        for c in range(4):
            x0, y0 = c * cell, r * cell
            col = patch_colors[r][c]
            d.rectangle([x0, y0, x0 + cell, y0 + cell], fill=col)

            # Motif inside each square (alternating stars, clouds, crescent moons!)
            cx, cy = x0 + cell // 2, y0 + cell // 2
            if (r + c) % 3 == 0:
                star_col = PAL["mustard_light"] if col != PAL["cream"] else PAL["denim"]
                draw_star(d, cx, cy, 56, 25, star_col, outline=PAL["walnut"], width=2, rot_deg=-90 + (r * 11 - c * 7))
                draw_star(d, cx - 70, cy - 66, 16, 7, star_col)
                draw_star(d, cx + 68, cy + 62, 14, 6, star_col)
            elif (r + c) % 3 == 1:
                cloud_col = PAL["cream"] if col != PAL["cream"] else PAL["denim_light"]
                draw_cloud(d, cx, cy + 8, 74, cloud_col)
                draw_star(d, cx + 62, cy - 58, 16, 7, PAL["mustard"])
            else:
                # Crescent moon + mini stars
                moon_col = PAL["mustard_light"] if col != PAL["cream"] else PAL["brick"]
                d.ellipse([cx - 42, cy - 42, cx + 42, cy + 42], fill=moon_col)
                d.ellipse([cx - 18, cy - 50, cx + 52, cy + 28], fill=col)
                draw_star(d, cx + 38, cy - 20, 18, 8, PAL["cream"] if col != PAL["cream"] else PAL["mustard"])
                draw_star(d, cx - 54, cy + 54, 14, 6, PAL["mustard_light"] if col != PAL["cream"] else PAL["denim"])

    # Stitched patchwork seam lines (running dash stitch + subtle puffiness shading along seams!)
    for i in range(1, 4):
        pos = i * cell
        d.line([(pos, 0), (pos, H)], fill=(70, 62, 54), width=3)
        d.line([(0, pos), (W, pos)], fill=(70, 62, 54), width=3)
        for t in range(8, W, 18):
            d.line([(pos - 6, t), (pos - 6, t + 8)], fill=PAL["cream"], width=2)
            d.line([(pos + 6, t), (pos + 6, t + 8)], fill=PAL["cream"], width=2)
            d.line([(t, pos - 6), (t + 8, pos - 6)], fill=PAL["cream"], width=2)
            d.line([(t, pos + 6), (t + 8, pos + 6)], fill=PAL["cream"], width=2)

    # Diagonal subtle quilted diamond stitch texture
    for k in range(-H, W + H, 128):
        for s in range(0, H, 22):
            x = k + s
            if 0 <= x < W:
                d.line([(x, s), (x + 10, s + 10)], fill=(235, 228, 214), width=1)

    img = apply_woven_fabric_grain(img, seed=411, pitch=5, strength=0.08)
    return img


# ---------------------------------------------------------------------------
# 12. tex_cuttingmat_v4.png (1024x1024) — Muted Sage Craft Cutting Mat
# ---------------------------------------------------------------------------
def gen_cuttingmat() -> Image.Image:
    W = H = 1024
    # Muted sage-green self-healing mat base
    arr = np.zeros((H, W, 3), dtype=np.float32)
    arr[:, :] = np.array([92, 126, 102], dtype=np.float32) / 255.0
    n = fbm_2d(H, W, [(16, 0.35), (64, 0.35), (256, 0.30)], seed=412) - 0.5
    arr = arr + n[:, :, None] * 0.05
    img = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")
    d = ImageDraw.Draw(img)

    margin = 56
    grid_col_minor = (162, 188, 166)
    grid_col_major = (218, 226, 208)

    d.rectangle([margin, margin, W - margin, H - margin], outline=grid_col_major, width=4)

    # Metric grid (24 cells across)
    cells = 24
    span = W - 2 * margin
    step = span / cells
    for i in range(1, cells):
        p = int(round(margin + i * step))
        is_major = (i % 4 == 0)
        col = grid_col_major if is_major else grid_col_minor
        w = 3 if is_major else 1
        d.line([(p, margin), (p, H - margin)], fill=col, width=w)
        d.line([(margin, p), (W - margin, p)], fill=col, width=w)

    # Numbered ruler ticks along borders
    f_num = load_font(16, "mono")
    for i in range(0, cells + 1, 2):
        p = int(round(margin + i * step))
        d.text((p, margin - 18), str(i), fill=grid_col_major, font=f_num, anchor="mm")
        d.text((p, H - margin + 18), str(i), fill=grid_col_major, font=f_num, anchor="mm")
        d.text((margin - 20, p), str(i), fill=grid_col_major, font=f_num, anchor="mm")
        d.text((W - margin + 20, p), str(i), fill=grid_col_major, font=f_num, anchor="mm")

    # Protractor / 30-45-60 deg angle guide lines in center
    cx, cy = W // 2, H // 2
    d.arc([cx - 180, cy - 180, cx + 180, cy + 180], 180, 360, fill=grid_col_major, width=2)
    for deg in (30, 45, 60, 120, 135, 150):
        a = math.radians(-deg)
        d.line([(cx, cy), (cx + math.cos(a) * 180, cy + math.sin(a) * 180)], fill=grid_col_minor, width=2)
    d.text((W // 2, H - margin - 24), "SEAMKEEP CRAFT MAT · 1 CM METRIC", fill=grid_col_major, font=load_font(18, "mono"), anchor="mm")

    # Gentle faint craft-knife score marks near center
    rng = np.random.default_rng(4120)
    for _ in range(28):
        x0 = float(rng.uniform(220, 800))
        y0 = float(rng.uniform(220, 800))
        ang = float(rng.uniform(0, math.pi))
        ln = float(rng.uniform(30, 130))
        d.line([(x0, y0), (x0 + math.cos(ang) * ln, y0 + math.sin(ang) * ln)], fill=(76, 108, 86), width=1)

    return img


# ---------------------------------------------------------------------------
# 13. tex_stickers_glow_v4.png (512x512 RGBA) — Pale Mint-Cream Glow Stickers
# ---------------------------------------------------------------------------
def gen_stickers_glow() -> Image.Image:
    W = H = 512
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    fill_main = (*PAL["mint_glow"], 255)
    edge_col = (*PAL["mint_edge"], 255)
    hi_col = (238, 250, 236, 255)

    # 1. Big Hero 5-Point Star (top-left)
    draw_star(d, 132, 132, 86, 38, fill_main, outline=edge_col, width=4, rot_deg=-90)
    draw_star(d, 132, 132, 58, 24, hi_col, rot_deg=-90)

    # 2. Crescent Moon (top-right)
    moon = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    md = ImageDraw.Draw(moon)
    md.ellipse([292, 48, 456, 212], fill=fill_main, outline=edge_col, width=4)
    md.ellipse([340, 32, 486, 182], fill=(0, 0, 0, 0))
    # Clear punch-out using alpha mask
    m_arr = np.asarray(moon, dtype=np.uint8).copy()
    yy, xx = np.ogrid[:H, :W]
    cut = ((xx - 413) ** 2 + (yy - 107) ** 2) <= (72 ** 2)
    m_arr[cut, 3] = 0
    img.alpha_composite(Image.fromarray(m_arr, mode="RGBA"))

    # 3. Ringed Planet (bottom-left)
    px, py = 152, 368
    d.ellipse([px - 58, py - 58, px + 58, py + 58], fill=fill_main, outline=edge_col, width=4)
    d.ellipse([px - 42, py - 42, px + 34, py + 34], fill=hi_col)
    # Tilted planet ring
    ring = Image.new("RGBA", (280, 140), (0, 0, 0, 0))
    rd = ImageDraw.Draw(ring)
    rd.arc([16, 40, 264, 102], 345, 195, fill=fill_main, width=16)
    rd.arc([16, 40, 264, 102], 345, 195, fill=edge_col, width=3)
    ring_rot = ring.rotate(-22, expand=True, resample=Image.Resampling.BICUBIC)
    img.alpha_composite(ring_rot, (px - ring_rot.width // 2, py - ring_rot.height // 2))

    # 4. Shooting Comet + Small Scattered Stars (bottom-right)
    d.polygon([(292, 344), (446, 294), (412, 370)], fill=(*PAL["mint_edge"], 205))
    draw_star(d, 428, 322, 42, 18, fill_main, outline=edge_col, width=3, rot_deg=-72)
    draw_star(d, 318, 434, 34, 15, fill_main, outline=edge_col, width=3, rot_deg=-98)
    draw_star(d, 424, 442, 26, 12, fill_main, outline=edge_col, width=2, rot_deg=-80)
    draw_star(d, 266, 240, 24, 11, fill_main, outline=edge_col, width=2, rot_deg=-90)

    return img


# ---------------------------------------------------------------------------
# Build All 13 Textures + Composite Labeled QA Contact Sheet
# ---------------------------------------------------------------------------
SPECS = [
    ("tex_rug_cityroad_v4.png", "1. City Road-Map Rug (1024x1024)", gen_rug_cityroad),
    ("tex_poster_rocket_v4.png", "2. Poster: Rocket (512x768)", gen_poster_rocket),
    ("tex_poster_dino_v4.png", "3. Poster: Dino (512x768)", gen_poster_dino),
    ("tex_poster_mecha_v4.png", "4. Poster: Mecha (512x768)", gen_poster_mecha),
    ("tex_drawing_family_v4.png", "5. Crayon Family Drawing (512x512)", gen_drawing_family),
    ("tex_sign_secretbase_v4.png", "6. Sign: MARKAS RAHASIA (1024x512)", gen_sign_secretbase),
    ("tex_sign_cooljunk_v4.png", "7. Sign: BARANG KEREN (512x256)", gen_sign_cooljunk),
    ("tex_sketchbook_open_v4.png", "8. Open Doodle Sketchbook (1024x512)", gen_sketchbook_open),
    ("tex_comic_spread_v4.png", "9. Vintage Kid Comic Spread (1024x512)", gen_comic_spread),
    ("tex_heightchart_doorframe_v4.png", "10. Doorframe Height Chart (256x1024)", gen_heightchart_doorframe),
    ("tex_quilt_starcloud_v4.png", "11. Star-Cloud Quilt (1024x1024)", gen_quilt_starcloud),
    ("tex_cuttingmat_v4.png", "12. Sage Craft Cutting Mat (1024x1024)", gen_cuttingmat),
    ("tex_stickers_glow_v4.png", "13. Glow Stickers RGBA (512x512)", gen_stickers_glow),
]


def build_contact_sheet(rendered: list[tuple[str, str, Image.Image]]) -> None:
    cols = 4
    rows = math.ceil(len(rendered) / cols)
    cell_w, cell_h = 460, 390
    pad = 20
    header_h = 74
    sheet_w = cols * cell_w + (cols + 1) * pad
    sheet_h = header_h + rows * cell_h + (rows + 1) * pad

    sheet = Image.new("RGB", (sheet_w, sheet_h), (38, 36, 34))
    sd = ImageDraw.Draw(sheet)
    sd.text(
        (sheet_w // 2, 38),
        "SEAMKEEP Phase 4B-2.5a — 13 Handcrafted Kid-Room Graphic Textures (<= 1024px, Zero AI Slop)",
        fill=PAL["cream"],
        font=load_font(28, "bold"),
        anchor="mm",
    )

    f_lbl = load_font(18, "bold")
    for idx, (fname, label, im) in enumerate(rendered):
        r = idx // cols
        c = idx % cols
        x0 = pad + c * (cell_w + pad)
        y0 = header_h + pad + r * (cell_h + pad)
        sd.rounded_rectangle([x0, y0, x0 + cell_w, y0 + cell_h], radius=10, fill=(56, 52, 48), outline=(92, 86, 78), width=2)

        # Thumbnail frame inside cell (leave 42px bar at bottom for crisp label)
        avail_w = cell_w - 24
        avail_h = cell_h - 62
        scale = min(avail_w / im.width, avail_h / im.height)
        tw = max(1, int(round(im.width * scale)))
        th = max(1, int(round(im.height * scale)))
        thumb = im.resize((tw, th), Image.Resampling.LANCZOS)

        tx = x0 + (cell_w - tw) // 2
        ty = y0 + 12 + (avail_h - th) // 2

        if thumb.mode == "RGBA":
            # Dark indigo night-wall checkerboard behind glow stickers so alpha & shapes read crystal clear!
            bg = Image.new("RGB", (tw, th), (42, 54, 72))
            bd = ImageDraw.Draw(bg)
            for cy in range(0, th, 16):
                for cx in range(0, tw, 16):
                    if ((cx // 16) + (cy // 16)) % 2 == 0:
                        bd.rectangle([cx, cy, cx + 15, cy + 15], fill=(54, 68, 90))
            bg.paste(thumb, (0, 0), thumb)
            sheet.paste(bg, (tx, ty))
        else:
            sheet.paste(thumb, (tx, ty))

        sd.text((x0 + cell_w // 2, y0 + cell_h - 22), label, fill=PAL["cream"], font=f_lbl, anchor="mm")

    QA_SHEET_PATH.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(QA_SHEET_PATH)
    print(f"[Textures] Saved contact sheet: {QA_SHEET_PATH} ({sheet_w}x{sheet_h})")


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    rendered: list[tuple[str, str, Image.Image]] = []
    for fname, label, fn in SPECS:
        im = fn()
        assert max(im.size) <= 1024, f"{fname} exceeds 1024px: {im.size}"
        out_path = OUT_DIR / fname
        im.save(out_path)
        print(f"[Textures] Wrote {out_path.relative_to(PROJECT_ROOT)} ({im.size[0]}x{im.size[1]}, mode={im.mode})")
        rendered.append((fname, label, im))

    build_contact_sheet(rendered)
    print(f"[Textures] Done! All {len(rendered)} handcrafted textures ready.")


if __name__ == "__main__":
    main()
