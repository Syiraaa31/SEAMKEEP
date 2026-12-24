#!/usr/bin/env python3
"""
Generate 2 lightweight <=512px procedural BedroomV4 visual textures:
  1) tex_sunbeam_soft_v4.png (256x256 RGBA): soft feathered radial+vertical light shaft (zero hard quad edges!)
  2) tex_vista_sky_v4.png (512x512 RGB): painterly Ghibli horizon-to-zenith sky gradient with wispy clouds
"""
import math
from pathlib import Path
from PIL import Image

PROJECT_ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Art" / "Textures" / "BedroomV4" / "Graphics"
OUT_DIR.mkdir(parents=True, exist_ok=True)


def make_soft_sunbeam():
    w, h = 256, 256
    img = Image.new("RGBA", (w, h))
    px = img.load()
    for y in range(h):
        # PIL y=0 is top (window top), y=h-1 is bottom (near floor)
        v = y / (h - 1)
        # Soft fade-in at top, smooth long falloff toward bottom (0.0 at v=0 and v=1!)
        vert = math.sin(v * math.pi) ** 0.85 * (1.0 - 0.55 * v)
        for x in range(w):
            u = x / (w - 1)
            # Smooth bell curve horizontally (strictly 0.0 at left/right borders!)
            horiz = math.sin(u * math.pi) ** 2.2
            # Subtle warm airy ray streaks inside the shaft
            streak = 0.82 + 0.18 * math.sin(u * math.pi * 5.0 + v * 0.8)
            alpha = max(0.0, min(1.0, vert * horiz * streak))
            a8 = int(round(alpha * 255))
            px[x, y] = (255, 248, 232, a8)
    out = OUT_DIR / "tex_sunbeam_soft_v4.png"
    img.save(out)
    print(f"[VFXTex] Saved {out.name} ({w}x{h} RGBA)")


def make_vista_sky():
    w, h = 512, 512
    img = Image.new("RGB", (w, h))
    px = img.load()
    for y in range(h):
        # y=0 zenith, y=h-1 horizon
        v = 1.0 - (y / (h - 1))  # 0 horizon .. 1 zenith
        # Neutral-warm luminance gradient that tints gorgeously across Morning/Evening/Night/Rain!
        # Brighter warm glow near horizon, deeper calm sky at zenith
        r = 0.62 + 0.38 * ((1.0 - v) ** 1.35)
        g = 0.68 + 0.28 * ((1.0 - v) ** 1.45)
        b = 0.78 + 0.16 * ((1.0 - v) ** 1.60)
        for x in range(w):
            u = x / (w - 1)
            # Soft painterly Ghibli wispy clouds in upper-mid band (v in 0.26..0.72)
            cloud = 0.0
            if 0.22 < v < 0.78:
                band = math.sin(((v - 0.22) / 0.56) * math.pi)
                n1 = math.sin(u * math.pi * 6.0 + v * 5.0) * math.cos(u * math.pi * 3.0 - v * 2.5)
                n2 = math.sin(u * math.pi * 13.0 - v * 9.0) * 0.45
                n3 = math.cos(u * math.pi * 21.0 + v * 14.0) * 0.20
                val = (n1 + n2 + n3) * band
                if val > 0.18:
                    cloud = min(1.0, (val - 0.18) / 0.65) * 0.28
            rr = max(0, min(255, int(round((r * (1.0 - cloud) + 1.0 * cloud) * 255))))
            gg = max(0, min(255, int(round((g * (1.0 - cloud) + 0.98 * cloud) * 255))))
            bb = max(0, min(255, int(round((b * (1.0 - cloud) + 0.95 * cloud) * 255))))
            px[x, y] = (rr, gg, bb)
    out = OUT_DIR / "tex_vista_sky_v4.png"
    img.save(out)
    print(f"[VFXTex] Saved {out.name} ({w}x{h} RGB)")


def make_dust_mote():
    w, h = 64, 64
    img = Image.new("RGBA", (w, h))
    px = img.load()
    cx = (w - 1) * 0.5
    cy = (h - 1) * 0.5
    r_max = w * 0.46
    for y in range(h):
        for x in range(w):
            d = math.hypot(x - cx, y - cy) / r_max
            if d >= 1.0:
                a8 = 0
            else:
                alpha = ((1.0 - d * d) ** 2.2)
                a8 = int(round(alpha * 255))
            px[x, y] = (255, 246, 218, a8)
    out = OUT_DIR / "tex_dust_mote_v4.png"
    img.save(out)
    print(f"[VFXTex] Saved {out.name} ({w}x{h} RGBA)")


if __name__ == "__main__":
    make_soft_sunbeam()
    make_vista_sky()
    make_dust_mote()
