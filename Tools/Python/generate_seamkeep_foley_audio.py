#!/usr/bin/env python3
"""
SEAMKEEP Phase 4B-2 — Starter Tactile Foley & Cozy Ambient Audio Generator

Synthesizes warm, organic, click-free 44.1 kHz 16-bit mono WAV clips locally
(zero external copyrighted audio) into:
  Assets/_Project/Seamkeep/Audio/SFX/

Clips generated:
  - Surface footsteps (3 variations each): Wood, Rug, Cardboard, Cloth, Paper
  - Movement Foley: JumpPuff, LandThump, Push_WoodScrape_Loop, LedgeRustle
  - Ambient Beds (seamless crossfaded loops): Bedroom_RoomTone_Loop, Window_RainMurmur_Loop
"""

from __future__ import annotations

import math
import wave
from pathlib import Path
import numpy as np

PROJECT_ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Audio" / "SFX"
SR = 44100


def write_wav(path: Path, samples: np.ndarray, peak: float = 0.82) -> None:
    arr = np.asarray(samples, dtype=np.float64)
    max_abs = float(np.max(np.abs(arr))) if arr.size > 0 else 1.0
    if max_abs > 1e-8:
        arr = arr * (peak / max_abs)
    pcm = np.clip(arr * 32767.0, -32767, 32767).astype(np.int16)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())


def one_pole_lowpass(x: np.ndarray, cutoff_hz: float) -> np.ndarray:
    rc = 1.0 / (2.0 * math.pi * max(cutoff_hz, 1.0))
    dt = 1.0 / SR
    alpha = dt / (rc + dt)
    y = np.empty_like(x, dtype=np.float64)
    acc = 0.0
    for i in range(x.size):
        acc += alpha * (x[i] - acc)
        y[i] = acc
    return y


def fft_bandpass(x: np.ndarray, low_hz: float, high_hz: float) -> np.ndarray:
    n = x.size
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(n, d=1.0 / SR)
    # Smooth cosine roll-off window
    gain = np.ones_like(freqs)
    if low_hz > 0:
        gain *= np.clip((freqs - low_hz * 0.5) / max(low_hz * 0.7, 1.0), 0.0, 1.0)
    if high_hz < SR * 0.5:
        gain *= np.clip((high_hz * 1.4 - freqs) / max(high_hz * 0.6, 1.0), 0.0, 1.0)
    return np.fft.irfft(spec * gain, n=n)


def make_seamless_loop(x: np.ndarray, fade_samples: int = 8820) -> np.ndarray:
    """Overlap-add crossfade tail onto head for zero-seam looping."""
    n = x.size
    f = min(fade_samples, n // 4)
    out = x[: n - f].copy()
    w = 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, f))
    out[:f] = out[:f] * w + x[n - f :] * (1.0 - w)
    return out


def env_attack_decay(n: int, attack_s: float, decay_tau_s: float) -> np.ndarray:
    t = np.arange(n, dtype=np.float64) / SR
    att = np.clip(t / max(attack_s, 1e-4), 0.0, 1.0)
    dec = np.exp(-t / max(decay_tau_s, 1e-4))
    # Smooth zero-tail fade last 5ms
    tail = min(int(0.005 * SR), n // 3)
    e = att * dec
    if tail > 0:
        e[-tail:] *= np.linspace(1.0, 0.0, tail)
    return e


# ---------------------------------------------------------------------------
# Surface Footsteps (14cm cloth doll: warm, soft, tactile!)
# ---------------------------------------------------------------------------
def gen_step_wood(variant: int) -> np.ndarray:
    rng = np.random.default_rng(1000 + variant)
    n = int(0.11 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    f0 = 185.0 + variant * 14.0
    # Warm hollow oak plank modes + tiny soft bootie tap
    body = (
        0.55 * np.sin(2 * math.pi * f0 * t) * np.exp(-t / 0.018)
        + 0.35 * np.sin(2 * math.pi * (f0 * 2.15) * t) * np.exp(-t / 0.011)
        + 0.18 * np.sin(2 * math.pi * (f0 * 3.80) * t) * np.exp(-t / 0.007)
    )
    tap = fft_bandpass(rng.normal(0, 1, n), 350.0, 1800.0) * env_attack_decay(n, 0.002, 0.012) * 0.35
    return (body + tap) * env_attack_decay(n, 0.002, 0.025)


def gen_step_rug(variant: int) -> np.ndarray:
    rng = np.random.default_rng(1100 + variant)
    n = int(0.12 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    f0 = 105.0 + variant * 8.0
    thud = np.sin(2 * math.pi * f0 * t) * env_attack_decay(n, 0.006, 0.020) * 0.55
    wool = fft_bandpass(rng.normal(0, 1, n), 140.0, 950.0) * env_attack_decay(n, 0.008, 0.026) * 0.50
    return thud + wool


def gen_step_cardboard(variant: int) -> np.ndarray:
    rng = np.random.default_rng(1200 + variant)
    n = int(0.13 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    f0 = 235.0 + variant * 18.0
    hollow = (
        0.65 * np.sin(2 * math.pi * f0 * t) * np.exp(-t / 0.022)
        + 0.30 * np.sin(2 * math.pi * (f0 * 1.62) * t) * np.exp(-t / 0.014)
    )
    paper = fft_bandpass(rng.normal(0, 1, n), 600.0, 2600.0) * env_attack_decay(n, 0.003, 0.016) * 0.32
    return (hollow + paper) * env_attack_decay(n, 0.002, 0.032)


def gen_step_cloth(variant: int) -> np.ndarray:
    rng = np.random.default_rng(1300 + variant)
    n = int(0.14 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    f0 = 92.0 + variant * 6.0
    puff = np.sin(2 * math.pi * f0 * t) * env_attack_decay(n, 0.010, 0.026) * 0.40
    rustle = fft_bandpass(rng.normal(0, 1, n), 450.0, 2200.0) * env_attack_decay(n, 0.012, 0.034) * 0.38
    return puff + rustle


def gen_step_paper(variant: int) -> np.ndarray:
    rng = np.random.default_rng(1400 + variant)
    n = int(0.11 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    f0 = 210.0 + variant * 15.0
    cover = np.sin(2 * math.pi * f0 * t) * env_attack_decay(n, 0.002, 0.014) * 0.50
    crisp = fft_bandpass(rng.normal(0, 1, n), 900.0, 3800.0) * env_attack_decay(n, 0.002, 0.014) * 0.42
    return cover + crisp


# ---------------------------------------------------------------------------
# Action Foley: Jump Puff, Land Thump, Push Wood Scrape Loop, Ledge Rustle
# ---------------------------------------------------------------------------
def gen_jump_puff() -> np.ndarray:
    rng = np.random.default_rng(2001)
    n = int(0.18 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Rising gentle cloth whoosh + cozy low spring pop
    freq = 120.0 + 170.0 * (t / 0.18)
    phase = 2.0 * math.pi * np.cumsum(freq) / SR
    pop = np.sin(phase) * env_attack_decay(n, 0.008, 0.045) * 0.45
    whoosh = fft_bandpass(rng.normal(0, 1, n), 380.0, 2200.0) * env_attack_decay(n, 0.018, 0.055) * 0.52
    return pop + whoosh


def gen_land_thump() -> np.ndarray:
    rng = np.random.default_rng(2002)
    n = int(0.24 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Pitch-dropping soft plush impact + subtle cloth settle
    freq = 138.0 * np.exp(-t * 9.0) + 52.0
    phase = 2.0 * math.pi * np.cumsum(freq) / SR
    thump = np.sin(phase) * env_attack_decay(n, 0.004, 0.045) * 0.78
    settle = fft_bandpass(rng.normal(0, 1, n), 220.0, 1400.0) * env_attack_decay(n, 0.010, 0.052) * 0.35
    return thump + settle


def gen_ledge_rustle() -> np.ndarray:
    rng = np.random.default_rng(2003)
    n = int(0.28 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Two soft palm-grip cloth brushes
    e1 = np.exp(-np.square((t - 0.06) / 0.035))
    e2 = np.exp(-np.square((t - 0.16) / 0.048))
    cloth = fft_bandpass(rng.normal(0, 1, n), 550.0, 3200.0) * (0.65 * e1 + 0.50 * e2)
    pat = np.sin(2 * math.pi * 155.0 * t) * e1 * 0.28
    tail = int(0.015 * SR)
    out = cloth + pat
    out[:tail] *= np.linspace(0.0, 1.0, tail)
    out[-tail:] *= np.linspace(1.0, 0.0, tail)
    return out


def gen_push_wood_scrape_loop() -> np.ndarray:
    rng = np.random.default_rng(2004)
    n = int(2.8 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    raw = rng.normal(0, 1, n)
    # Warm matte wooden friction rumble (low wood body + dry mid rub, zero high screech)
    low_body = fft_bandpass(raw, 95.0, 320.0) * 0.68
    grain_rub = fft_bandpass(rng.normal(0, 1, n), 340.0, 1150.0) * 0.34
    # Subtle natural slide cadence modulation
    mod = 0.85 + 0.15 * np.sin(2 * math.pi * 2.2 * t)
    sig = (low_body + grain_rub) * mod
    return make_seamless_loop(sig, fade_samples=int(0.35 * SR))


# ---------------------------------------------------------------------------
# Cozy Ambient Beds (Room Tone + Window Rain Murmur)
# ---------------------------------------------------------------------------
def gen_room_tone_loop() -> np.ndarray:
    rng = np.random.default_rng(3001)
    n = int(6.5 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    white = rng.normal(0, 1, n)
    # Soft warm pink/brown air roll-off (very gentle, cozy quiet room presence)
    warm_air = fft_bandpass(white, 55.0, 480.0) * 0.72
    soft_hush = fft_bandpass(rng.normal(0, 1, n), 480.0, 1600.0) * 0.18
    # Ultra-subtle slow air swell
    swell = 0.92 + 0.08 * np.sin(2 * math.pi * (t / 6.0))
    return make_seamless_loop((warm_air + soft_hush) * swell, fade_samples=int(0.6 * SR))


def gen_rain_murmur_loop() -> np.ndarray:
    rng = np.random.default_rng(3002)
    n = int(6.5 * SR)
    # Soft steady rain-on-window wash
    bed = fft_bandpass(rng.normal(0, 1, n), 240.0, 2600.0) * 0.55
    low_hum = fft_bandpass(rng.normal(0, 1, n), 70.0, 260.0) * 0.38
    sig = bed + low_hum

    # Add gentle randomized soft raindrop taps on windowpane
    drop_len = int(0.022 * SR)
    dt_arr = np.arange(drop_len, dtype=np.float64) / SR
    for _ in range(160):
        pos = int(rng.integers(0, n - drop_len - 1))
        f_drop = float(rng.uniform(750.0, 2100.0))
        amp = float(rng.uniform(0.04, 0.14))
        drop = np.sin(2 * math.pi * f_drop * dt_arr) * np.exp(-dt_arr / 0.0045) * amp
        sig[pos : pos + drop_len] += drop

    return make_seamless_loop(sig, fade_samples=int(0.6 * SR))


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    print(f"[Seamkeep Audio] Generating starter tactile Foley & ambient WAVs into: {OUT_DIR}")

    for v in range(1, 4):
        write_wav(OUT_DIR / f"SFX_Step_Wood_0{v}.wav", gen_step_wood(v), peak=0.72)
        write_wav(OUT_DIR / f"SFX_Step_Rug_0{v}.wav", gen_step_rug(v), peak=0.68)
        write_wav(OUT_DIR / f"SFX_Step_Cardboard_0{v}.wav", gen_step_cardboard(v), peak=0.72)
        write_wav(OUT_DIR / f"SFX_Step_Cloth_0{v}.wav", gen_step_cloth(v), peak=0.62)
        write_wav(OUT_DIR / f"SFX_Step_Paper_0{v}.wav", gen_step_paper(v), peak=0.70)

    write_wav(OUT_DIR / "SFX_Doll_JumpPuff.wav", gen_jump_puff(), peak=0.70)
    write_wav(OUT_DIR / "SFX_Doll_LandThump.wav", gen_land_thump(), peak=0.78)
    write_wav(OUT_DIR / "SFX_Doll_LedgeRustle.wav", gen_ledge_rustle(), peak=0.68)
    write_wav(OUT_DIR / "SFX_Push_WoodScrape_Loop.wav", gen_push_wood_scrape_loop(), peak=0.62)
    write_wav(OUT_DIR / "AMB_Bedroom_RoomTone_Loop.wav", gen_room_tone_loop(), peak=0.35)
    write_wav(OUT_DIR / "AMB_Window_RainMurmur_Loop.wav", gen_rain_murmur_loop(), peak=0.55)

    count = len(list(OUT_DIR.glob("*.wav")))
    print(f"[Seamkeep Audio] Generated {count} WAV clips successfully!")


if __name__ == "__main__":
    main()
