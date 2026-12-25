"""
SEAMKEEP Phase 4R-1 — High-Frequency Seamless Micro-Detail Normal Map Generator
Generates strictly periodic, seamless 512x512 tangent-space Normal Maps (OpenGL +Y)
for 14 cm doll-scale tactile surface response under URP Lit Detail Normal Inputs:
  - T_Detail_WovenFabric_N.png  (linen/burlap cross-weave + yarn twist)
  - T_Detail_WoodGrain_N.png    (fine oak/walnut pores & longitudinal fibers)
  - T_Detail_PlasterMatte_N.png (subtle organic plaster trowel & mineral tooth)

NOTE: Strictly micro-surface normal detail math — NEVER 2D cartoon art or room props.
"""

from pathlib import Path
import numpy as np
from PIL import Image


OUT_DIR = Path(__file__).resolve().parents[2] / "Assets/_Project/Seamkeep/Art/Environment/DetailMaps"
SIZE = 512


def periodic_value_noise(size: int, grid: int, seed: int) -> np.ndarray:
    """Bilinear-Quintic tileable value noise on a periodic [0, grid) lattice."""
    rng = np.random.default_rng(seed)
    lattice = rng.random((grid, grid), dtype=np.float32)

    coords = np.linspace(0.0, grid, size, endpoint=False, dtype=np.float32)
    gx, gy = np.meshgrid(coords, coords)
    ix0 = np.floor(gx).astype(np.int32) % grid
    iy0 = np.floor(gy).astype(np.int32) % grid
    ix1 = (ix0 + 1) % grid
    iy1 = (iy0 + 1) % grid

    fx = gx - np.floor(gx)
    fy = gy - np.floor(gy)
    # Quintic smoothstep for C2 continuity (zero grid artifacts in normals!)
    ux = fx * fx * fx * (fx * (fx * 6.0 - 15.0) + 10.0)
    uy = fy * fy * fy * (fy * (fy * 6.0 - 15.0) + 10.0)

    v00 = lattice[iy0, ix0]
    v10 = lattice[iy0, ix1]
    v01 = lattice[iy1, ix0]
    v11 = lattice[iy1, ix1]

    nx0 = v00 * (1.0 - ux) + v10 * ux
    nx1 = v01 * (1.0 - ux) + v11 * ux
    return nx0 * (1.0 - uy) + nx1 * uy


def periodic_fbm(size: int, octaves: list[tuple[int, float]], base_seed: int) -> np.ndarray:
    acc = np.zeros((size, size), dtype=np.float32)
    total_w = 0.0
    for idx, (grid, weight) in enumerate(octaves):
        acc += periodic_value_noise(size, grid, base_seed + idx * 97) * weight
        total_w += weight
    return acc / max(total_w, 1e-6)


def height_to_normal_png(height: np.ndarray, strength: float, out_path: Path) -> None:
    """Converts periodic 2D heightfield to seamless tangent-space OpenGL normal map."""
    # Periodic central differences (Sobel-weighted for smooth isotropic derivatives)
    h = height.astype(np.float32)
    h_l = np.roll(h, 1, axis=1)
    h_r = np.roll(h, -1, axis=1)
    h_u = np.roll(h, 1, axis=0)
    h_d = np.roll(h, -1, axis=0)

    h_ul = np.roll(h_u, 1, axis=1)
    h_ur = np.roll(h_u, -1, axis=1)
    h_dl = np.roll(h_d, 1, axis=1)
    h_dr = np.roll(h_d, -1, axis=1)

    dx = ((h_ur + 2.0 * h_r + h_dr) - (h_ul + 2.0 * h_l + h_dl)) * 0.25 * strength
    # Image Y grows downward; OpenGL tangent +Y points UP -> invert dy sign
    dy = ((h_ul + 2.0 * h_u + h_ur) - (h_dl + 2.0 * h_d + h_dr)) * 0.25 * strength

    nx = -dx
    ny = -dy
    nz = np.ones_like(h)

    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-12)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len

    rgb = np.stack([
        np.clip((nx * 0.5 + 0.5) * 255.0, 0.0, 255.0),
        np.clip((ny * 0.5 + 0.5) * 255.0, 0.0, 255.0),
        np.clip((nz * 0.5 + 0.5) * 255.0, 0.0, 255.0),
    ], axis=-1).astype(np.uint8)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(rgb, mode="RGB").save(out_path, optimize=True)
    print(f"Wrote {out_path} ({SIZE}x{SIZE})")


def build_woven_fabric_normal(out_path: Path) -> None:
    """Fine linen/burlap cross-weave normal for 14 cm cloth doll, quilts & rugs."""
    t = np.linspace(0.0, 1.0, SIZE, endpoint=False, dtype=np.float32)
    u, v = np.meshgrid(t, t)

    # 32 thread cells across 512 px -> 16 px per warp/weft thread (crisp, zero aliasing)
    cells = 32.0
    # Subtle organic hand-loomed thread jitter
    jitter_u = (periodic_fbm(SIZE, [(8, 0.6), (16, 0.4)], 101) - 0.5) * 0.012
    jitter_v = (periodic_fbm(SIZE, [(8, 0.6), (16, 0.4)], 202) - 0.5) * 0.012

    pu = (u + jitter_u) * cells
    pv = (v + jitter_v) * cells

    # Cell local coords in [0, 1)
    fu = pu - np.floor(pu)
    fv = pv - np.floor(pv)
    iu = np.floor(pu).astype(np.int32)
    iv = np.floor(pv).astype(np.int32)

    # Checkerboard over/under alternation: (iu + iv) % 2
    warp_on_top = ((iu + iv) & 1) == 0

    # Cross-section profile of each cylindrical thread (rounded fiber crest + dark valley)
    warp_cross = np.sin(np.pi * fu) ** 1.35
    weft_cross = np.sin(np.pi * fv) ** 1.35

    # Over-under arching wave along each thread's travel axis
    warp_arch = 0.55 + 0.45 * np.where(warp_on_top, np.sin(np.pi * fv), -np.sin(np.pi * fv))
    weft_arch = 0.55 + 0.45 * np.where(~warp_on_top, np.sin(np.pi * fu), -np.sin(np.pi * fu))

    # Subtle spun-yarn helical twist lines along threads
    warp_twist = 0.06 * np.sin(2.0 * np.pi * (fu * 3.0 + fv * 2.0))
    weft_twist = 0.06 * np.sin(2.0 * np.pi * (fv * 3.0 + fu * 2.0))

    warp_h = np.clip(warp_cross * warp_arch + warp_twist * warp_cross, 0.0, 1.4)
    weft_h = np.clip(weft_cross * weft_arch + weft_twist * weft_cross, 0.0, 1.4)

    # Smooth max where threads cross over each other + fine cotton slub
    slub = periodic_fbm(SIZE, [(16, 0.4), (32, 0.35), (64, 0.25)], 303) * 0.14
    height = np.maximum(warp_h, weft_h) + slub
    height_to_normal_png(height, strength=3.2, out_path=out_path)


def build_wood_grain_normal(out_path: Path) -> None:
    """Fine oak/walnut wood pore & longitudinal fiber normal."""
    t = np.linspace(0.0, 1.0, SIZE, endpoint=False, dtype=np.float32)
    u, v = np.meshgrid(t, t)

    # Anisotropic periodic fiber noise (long along V, fine across U)
    warp = (periodic_fbm(SIZE, [(4, 0.65), (8, 0.35)], 404) - 0.5) * 0.18
    fine_warp = (periodic_fbm(SIZE, [(16, 0.6), (32, 0.4)], 505) - 0.5) * 0.03

    # Growth ring cathedral ripples (periodic along U and V)
    rings = np.sin(2.0 * np.pi * (u * 10.0 + warp * 2.2 + fine_warp))
    rings_sharp = 0.5 * rings + 0.22 * np.sin(4.0 * np.pi * (u * 10.0 + warp * 2.2))

    # Fine elongated wood fibers along V
    fibers = np.sin(2.0 * np.pi * (u * 48.0 + fine_warp * 5.0)) * 0.24
    # Elongated micro-pores: stretch noise along V by sampling lower grid along V
    rng = np.random.default_rng(606)
    pore_lat = rng.random((16, 128), dtype=np.float32)
    gx = np.linspace(0.0, 128.0, SIZE, endpoint=False, dtype=np.float32)
    gy = np.linspace(0.0, 16.0, SIZE, endpoint=False, dtype=np.float32)
    gxx, gyy = np.meshgrid(gx, gy)
    ix0 = np.floor(gxx).astype(np.int32) % 128
    iy0 = np.floor(gyy).astype(np.int32) % 16
    ix1 = (ix0 + 1) % 128
    iy1 = (iy0 + 1) % 16
    fx = gxx - np.floor(gxx)
    fy = gyy - np.floor(gyy)
    ux = fx * fx * (3.0 - 2.0 * fx)
    uy = fy * fy * (3.0 - 2.0 * fy)
    pores_raw = (
        (pore_lat[iy0, ix0] * (1.0 - ux) + pore_lat[iy0, ix1] * ux) * (1.0 - uy)
        + (pore_lat[iy1, ix0] * (1.0 - ux) + pore_lat[iy1, ix1] * ux) * uy
    )
    # Carve sharp narrow oak pores where noise exceeds threshold
    pores = -np.clip((pores_raw - 0.72) / 0.28, 0.0, 1.0) ** 1.6 * 0.75

    micro = periodic_fbm(SIZE, [(32, 0.5), (64, 0.5)], 707) * 0.14
    height = rings_sharp * 0.45 + fibers + pores + micro
    height_to_normal_png(height, strength=2.6, out_path=out_path)


def build_plaster_matte_normal(out_path: Path) -> None:
    """Subtle organic matte wall plaster micro-bump (trowel waves + fine lime tooth)."""
    trowel = periodic_fbm(SIZE, [(4, 0.45), (8, 0.35), (16, 0.20)], 808)
    tooth = periodic_fbm(SIZE, [(32, 0.45), (64, 0.35), (128, 0.20)], 909)
    # Soft pinholes / lime dimples
    dimples_raw = periodic_value_noise(SIZE, 48, 1010)
    dimples = -np.clip((dimples_raw - 0.80) / 0.20, 0.0, 1.0) * 0.18

    height = trowel * 0.58 + tooth * 0.32 + dimples
    height_to_normal_png(height, strength=2.0, out_path=out_path)


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    build_woven_fabric_normal(OUT_DIR / "T_Detail_WovenFabric_N.png")
    build_wood_grain_normal(OUT_DIR / "T_Detail_WoodGrain_N.png")
    build_plaster_matte_normal(OUT_DIR / "T_Detail_PlasterMatte_N.png")
    print("All 3 seamless 512x512 Detail Normal maps generated cleanly.")


if __name__ == "__main__":
    main()
