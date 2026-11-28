#!/usr/bin/env python3
"""Tests for the planet icon generator.

Run with: python3 -m unittest discover -s tools -p 'test_*.py'

The render is slow enough to be worth caching once per module; every test that
needs pixels shares `SPRITES`.
"""

import io
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import generate_planet_icons as icons  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
CATALOGUE = ROOT / "TimeToExplore" / "Assets" / "Resources" / "solar_system.json"

SPRITES = icons.sprites()


def as_rgba(data: bytes) -> np.ndarray:
    with Image.open(io.BytesIO(data)) as image:
        return np.asarray(image.convert("RGBA"))


def composite(body_id: str) -> np.ndarray:
    disc = as_rgba(SPRITES[icons.disc_sprite(body_id)]).astype(np.float32)
    ring = as_rgba(SPRITES[icons.RING_SPRITE]).astype(np.float32)
    # Straight-alpha over, matching what uGUI does with two images.
    alpha = ring[..., 3:4] / 255.0
    out = disc.copy()
    out[..., :3] = disc[..., :3] * (1.0 - alpha) + ring[..., :3] * alpha
    out[..., 3:4] = 255.0
    return out


class DesignTests(unittest.TestCase):
    def test_every_catalogued_star_and_planet_has_a_design(self):
        data = json.loads(CATALOGUE.read_text(encoding="utf-8"))
        wanted = [b["id"] for b in data["bodies"] if b["kind"] in ("star", "planet")]

        self.assertEqual(wanted, list(icons.ORDER))
        # The Sun has no albedo portrait, so the suite's contract is ORDER.
        self.assertEqual("sun", icons.ORDER[0])

    def test_the_disc_key_is_the_resource_stem(self):
        self.assertEqual(icons.disc_sprite("earth"), "planet_earth")
        self.assertNotEqual(icons.disc_sprite("earth"), icons.RING_SPRITE)

    def test_every_sprite_is_the_same_square_size(self):
        self.assertEqual(len(SPRITES), len(icons.ORDER) + 1)
        for stem, data in SPRITES.items():
            image = as_rgba(data)
            self.assertEqual(image.shape[:2], (icons.SIZE, icons.SIZE), stem)

    def test_every_sprite_has_a_transparent_margin(self):
        # The ring's outer edge sits well inside the square, so bilinear
        # sampling and the mip chain never pick up the canvas edge.
        for stem, data in SPRITES.items():
            alpha = as_rgba(data)[..., 3]
            self.assertEqual(alpha[0, :].max(), 0, stem)
            self.assertEqual(alpha[:, 0].max(), 0, stem)
            self.assertEqual(alpha[-1, :].max(), 0, stem)
            self.assertEqual(alpha[:, -1].max(), 0, stem)


class RingTests(unittest.TestCase):
    def test_the_ring_is_identical_on_every_icon(self):
        # The visible band, from outside the disc to the ring's outer edge.
        yy, xx = np.mgrid[0:icons.SIZE, 0:icons.SIZE]
        radius = np.hypot(xx - icons.CENTRE, yy - icons.CENTRE)
        band = (radius > icons.DISC_RADIUS + 2) & (radius < icons.RING_RADIUS + 8)

        reference = composite(icons.ORDER[0])[band]
        for body_id in icons.ORDER[1:]:
            self.assertTrue(
                np.array_equal(reference, composite(body_id)[band]),
                f"the ring differs on {body_id}",
            )

    def test_the_ring_reads_as_gold(self):
        image = composite("earth")
        yy, xx = np.mgrid[0:icons.SIZE, 0:icons.SIZE]
        radius = np.hypot(xx - icons.CENTRE, yy - icons.CENTRE)
        band = (radius > icons.RING_RADIUS - 2) & (radius < icons.RING_RADIUS + 2)
        r, g, b = image[band][:, :3].mean(axis=0)

        self.assertGreater(r, 120, "the ring is not bright enough")
        self.assertGreater(r, b + 40, "the ring is not warm enough")
        self.assertGreater(g, b, "the ring should read gold, not bronze")


class CheckModeTests(unittest.TestCase):
    def test_the_committed_assets_match_a_fresh_render(self):
        out = ROOT / "TimeToExplore" / "Assets" / "Resources" / "Icons"
        self.assertEqual(icons.check(str(out)), [])

    def test_a_stray_sprite_is_reported(self):
        with tempfile.TemporaryDirectory() as directory:
            stray = Path(directory) / "planet_pluto.png"
            stray.write_bytes(SPRITES[icons.RING_SPRITE])
            problems = icons.check(directory)
        self.assertTrue(any("unexpected" in problem for problem in problems), problems)


if __name__ == "__main__":
    unittest.main()
