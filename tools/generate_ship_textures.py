#!/usr/bin/env python3
"""Generate the ship hull and nozzle textures for Time to Explore.

The ship is a procedural kit, so its materials are generated too: one tileable
hull plate set (albedo and tangent-space normal) for the truss, crate, and tank,
and one banded set for the drive bell. The albedo is a light grey so a single map
can be tinted per part; the bell map carries darker rings at a constant V, which
the bell UVs run around the cone.

Outputs, in `TimeToExplore/Assets/Resources/Ship/` by default:

    hull_albedo.png    hull_normal.png
    nozzle_albedo.png  nozzle_normal.png

Usage:
    python3 tools/generate_ship_textures.py
    python3 tools/generate_ship_textures.py --out /tmp/ship
    python3 tools/generate_ship_textures.py --check   # report, write nothing

Requires numpy and Pillow. The output is deterministic for a given size and
seed.
"""

from __future__ import annotations

import argparse
import os

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
DEFAULT_OUT = os.path.join(ROOT, "TimeToExplore", "Assets", "Resources", "Ship")


def periodic_field(size: int, beta: float, seed: int) -> np.ndarray:
    """A tileable, zero-mean random field in 0..1."""
    rng = np.random.default_rng(seed)
    white = rng.standard_normal((size, size)).astype(np.float64)
    spectrum = np.fft.rfft2(white)
    ky = np.fft.fftfreq(size)[:, None]
    kx = np.fft.rfftfreq(size)[None, :]
    k_squared = kx * kx + ky * ky
    amplitude = np.maximum(k_squared, 1e-12) ** (-beta / 4.0)
    amplitude[0, 0] = 0.0
    field = np.fft.irfft2(spectrum * amplitude, s=(size, size))
    field -= field.mean()
    peak = np.max(np.abs(field))
    if peak > 0.0:
        field /= peak
    return field * 0.5 + 0.5


def distance_to_lines(size: int, spacing: int) -> np.ndarray:
    """Pixel distance from each coordinate to the nearest wrapped grid line."""
    coordinate = np.arange(size, dtype=np.float64)
    distance = np.mod(coordinate, spacing)
    return np.minimum(distance, spacing - distance)


def height_to_normal(height: np.ndarray, strength: float) -> np.ndarray:
    """Encode a height field as an OpenGL-style tangent-space normal in 0..1."""
    dh_dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5
    dh_drow = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5
    normal = np.stack(
        [-dh_dx * strength, dh_drow * strength, np.ones_like(height)], axis=-1
    )
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    return normal * 0.5 + 0.5


def to_rgb(values: np.ndarray) -> Image.Image:
    """Clip a 0..1 grey or RGB field and return an RGB image."""
    if values.ndim == 2:
        values = np.stack([values] * 3, axis=-1)
    data = np.clip(values * 255.0 + 0.5, 0, 255).astype(np.uint8)
    return Image.fromarray(data, "RGB")


def hull_textures(size: int) -> dict[str, Image.Image]:
    """A panelled, riveted hull plate and its matching normal map."""
    grime = periodic_field(size, 2.6, 17)
    fine = periodic_field(size, 1.4, 23)

    spacing = max(2, size // 2)
    dx = distance_to_lines(size, spacing)
    dy = distance_to_lines(size, spacing)
    groove_x = np.exp(-((dx / 3.5) ** 2))[:, None]
    groove_y = np.exp(-((dy / 3.5) ** 2))[None, :]
    grooves = np.clip(groove_x + groove_y, 0.0, 1.0)

    # Rivets march along both sets of panel lines, not only at the corners.
    rivet_step = max(4, size // 16)
    along_x = np.exp(-((distance_to_lines(size, rivet_step) / 3.0) ** 2))
    rivets_vertical = np.exp(-((dx / 3.0) ** 2))[:, None] * along_x[None, :]
    rivets_horizontal = np.exp(-((dy / 3.0) ** 2))[None, :] * along_x[:, None]
    rivets = np.clip(rivets_vertical + rivets_horizontal, 0.0, 1.0)

    albedo = 0.82 - 0.34 * grooves + 0.09 * rivets
    albedo *= 0.90 + 0.10 * grime
    albedo += 0.02 * (fine - 0.5)

    height = (
        0.55
        - 0.30 * grooves
        + 0.14 * rivets
        + 0.015 * (grime - 0.5)
        + 0.008 * (fine - 0.5)
    )
    normal = height_to_normal(height, 2.5)

    return {
        "hull_albedo": to_rgb(np.clip(albedo, 0.0, 1.0)),
        "hull_normal": to_rgb(normal),
    }


def nozzle_textures(size: int) -> dict[str, Image.Image]:
    """Heat-stained bands at a constant V, with faint longitudinal seams."""
    grime = periodic_field(size, 2.4, 41)
    fine = periodic_field(size, 1.2, 47)

    # Image row 0 is v = 1 at the rim; the throat is v = 0 at the bottom.
    v = (size - 1 - np.arange(size, dtype=np.float64)) / (size - 1)
    band_centres = [0.12, 0.24, 0.36, 0.48, 0.60, 0.72, 0.84, 0.94]
    band = np.zeros(size, dtype=np.float64)
    for centre in band_centres:
        band += np.exp(-(((v - centre) / 0.016) ** 2))
    band = np.clip(band, 0.0, 1.0)[:, None]

    seam = np.exp(-((distance_to_lines(size, max(2, size // 8)) / 1.5) ** 2))[:, None]
    seams = np.clip(seam, 0.0, 1.0)

    albedo = 0.78 - 0.38 * band - 0.10 * seams
    albedo = albedo * (0.92 + 0.08 * grime)
    albedo = albedo + 0.02 * (fine - 0.5)

    height = 0.50 + 0.35 * band - 0.10 * seams + 0.01 * (grime - 0.5)
    normal = height_to_normal(height, 3.0)

    return {
        "nozzle_albedo": to_rgb(np.clip(albedo, 0.0, 1.0)),
        "nozzle_normal": to_rgb(normal),
    }


def render(size: int) -> dict[str, Image.Image]:
    textures: dict[str, Image.Image] = {}
    textures.update(hull_textures(size))
    textures.update(nozzle_textures(size))
    return textures


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate the ship textures.")
    parser.add_argument("--out", default=DEFAULT_OUT, help="output folder")
    parser.add_argument("--size", type=int, default=1024, help="texture width and height")
    parser.add_argument(
        "--check", action="store_true", help="compare with the committed textures"
    )
    args = parser.parse_args()

    if args.size < 64 or args.size % 2:
        parser.error("--size must be an even number of at least 64")

    textures = render(args.size)

    if args.check:
        failed = False
        for name, image in textures.items():
            path = os.path.join(args.out, name + ".png")
            if not os.path.exists(path):
                print(f"missing {path}")
                failed = True
                continue
            fresh = np.asarray(image, dtype=np.uint8)
            committed = np.asarray(Image.open(path).convert("RGB"), dtype=np.uint8)
            if fresh.shape != committed.shape:
                print(f"{name}: {committed.shape} committed, {fresh.shape} fresh")
                failed = True
                continue
            different = int(np.count_nonzero(np.any(fresh != committed, axis=-1)))
            if different:
                print(f"{name}: {different} pixels differ")
                failed = True
            else:
                print(f"{name}: matches")
        return 1 if failed else 0

    os.makedirs(args.out, exist_ok=True)
    for name, image in textures.items():
        path = os.path.join(args.out, name + ".png")
        image.save(path, format="PNG", optimize=False)
        print(f"wrote {path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
