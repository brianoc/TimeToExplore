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


class SaturnTests(unittest.TestCase):
    """Saturn's ring plane is what identifies the icon, so it gets the
    strictest checks in the suite."""

    def bilinear(self, image: np.ndarray, x: float, y: float) -> float:
        x0, y0 = int(np.floor(x)), int(np.floor(y))
        fx, fy = x - x0, y - y0
        x1 = min(x0 + 1, image.shape[1] - 1)
        y1 = min(y0 + 1, image.shape[0] - 1)
        return float(image[y0, x0] * (1 - fx) * (1 - fy)
                     + image[y0, x1] * fx * (1 - fy)
                     + image[y1, x0] * (1 - fx) * fy
                     + image[y1, x1] * fx * fy)

    def ring_profile(self, size: int, centre: float) -> np.ndarray:
        """Luminance across the ring's near major axis, one sample per percent.

        The near half lies at a positive `py`, which is down and to the left of
        the centre for the generator's tilt.
        """
        image = Image.open(io.BytesIO(SPRITES[icons.disc_sprite("saturn")]))
        # BOX, not LANCZOS: the HUD samples a box-built mip chain, so the test
        # should measure the blur the player actually sees.
        small = np.asarray(image.convert("RGB").resize((size, size), Image.BOX),
                           dtype=np.float32).mean(axis=-1) / 255.0
        scale = size / icons.SIZE
        tilt = icons.SATURN_RING_TILT
        width = icons.SATURN_RING_OUTER - icons.SATURN_RING_INNER
        profile = []
        for u in np.arange(0.0, 1.001, 0.01):
            radius = (icons.SATURN_RING_INNER + u * width) * scale
            profile.append(self.bilinear(small,
                                         centre - radius * np.cos(tilt),
                                         centre - radius * np.sin(tilt)))
        return np.array(profile)

    def test_the_profile_is_three_rings_with_gaps(self):
        # The B ring is dense, the Cassini division nearly empty, the A ring
        # still a band. A tube has one density at every radius; this has three.
        u = np.array([0.10, 0.40, 0.62, 0.80])
        density = icons.saturn_ring_density(u)

        self.assertGreater(density[1], 0.9, "the B ring should be the dense one")
        self.assertLess(density[2], 0.1, "the Cassini division should be near empty")
        self.assertGreater(density[3], 0.5, "the A ring should still be a band")

    def bands(self, size: int, centre: float):
        profile = self.ring_profile(size, centre)
        band = lambda low, high: profile[int(low * 100):int(high * 100)]
        return band(0.28, 0.46).max(), band(0.54, 0.70).min(), band(0.76, 0.95).max()

    def test_the_bands_survive_the_hud_size(self):
        # The icon is drawn at 36 px on the reference canvas, and the medallion
        # lands on a fractional pixel, so the division has to survive the
        # downsample at every phase, not just exist in the 256 px sprite.
        for phase in (0.0, 0.25, 0.5, 0.75):
            b, gap, a = self.bands(36, 18.0 + phase)

            self.assertGreater(b, 0.6, f"the B ring is too dim at phase {phase}")
            self.assertGreater(a, 0.40, f"the A ring is too dim at phase {phase}")
            self.assertLess(gap, 0.85 * min(a, b),
                            f"no visible division at 36 px, phase {phase}: "
                            f"B {b:.2f}, gap {gap:.2f}, A {a:.2f}")

    def test_the_cassini_division_is_nearly_empty_in_the_sprite(self):
        # At the sprite size the gap is a true zero, which is what gives the
        # downsample something to average down.
        _, gap, _ = self.bands(icons.SIZE, icons.CENTRE)
        self.assertLess(gap, 0.15, "the Cassini division should be nearly empty")

    def test_the_ring_is_painted_inside_the_disc(self):
        # A glow, a shadow, or an over-wide band would show up as paint beyond
        # the disc's radius, where the hairline and the dark well live.
        size = icons.SIZE
        yy, xx = np.mgrid[0:size, 0:size].astype(np.float64)
        dx = xx + 0.5 - size / 2.0
        dy = yy + 0.5 - size / 2.0
        blank = np.zeros((size, size, 3))

        painted = icons.render_saturn_ring(blank, dx, dy)
        changed = np.abs(painted).max(axis=-1) > 1e-3
        radius = np.hypot(dx, dy)

        self.assertTrue(changed.any(), "the ring painted nothing")
        self.assertLessEqual(float(radius[changed].max()), icons.DISC_RADIUS - 2.0,
                             "the ring reached the disc's hairline")

    def test_the_globe_leaves_room_for_the_ring(self):
        # A design invariant, not a renderer check: the globe is drawn at
        # `globe_radius`, so this is the drawn size.
        design = icons.DESIGNS["saturn"]
        self.assertLessEqual(design.globe_radius, icons.SATURN_RING_INNER - 4.0,
                             "the globe would swallow the ring's inner edge")
        self.assertLess(design.globe_radius, icons.DESIGNS["jupiter"].globe_radius,
                        "Saturn's globe should be drawn smaller for the ring")


class MetaTests(unittest.TestCase):
    def test_an_existing_meta_is_left_as_unity_wrote_it(self):
        # Unity adds tables and importer fields the generator's template does
        # not carry; rewriting the file on every run throws them away.
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "planet_x.png.meta")
            guid = icons.meta_guid("planet_x")
            edited = icons.SPRITE_META.format(guid=guid) + "  unityAdded: 1\n"
            Path(path).write_text(edited, encoding="utf-8")

            self.assertFalse(icons.write_meta(path, guid, icons.SPRITE_META,
                                              "TextureImporter:"))
            self.assertEqual(Path(path).read_text(encoding="utf-8"), edited)

    def test_a_meta_with_the_wrong_guid_is_rewritten(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "planet_x.png.meta")
            Path(path).write_text("guid: deadbeef\n", encoding="utf-8")
            guid = icons.meta_guid("planet_x")

            self.assertTrue(icons.write_meta(path, guid, icons.SPRITE_META,
                                             "TextureImporter:"))
            self.assertIn(f"guid: {guid}",
                          Path(path).read_text(encoding="utf-8"))

    def test_a_meta_without_its_importer_block_is_repaired(self):
        # The right GUID on a file truncated to its first lines is not a sound
        # sprite meta, and the fast gate only compares the GUID.
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "planet_x.png.meta")
            guid = icons.meta_guid("planet_x")
            Path(path).write_text(f"fileFormatVersion: 2\nguid: {guid}\n",
                                  encoding="utf-8")

            self.assertTrue(icons.write_meta(path, guid, icons.SPRITE_META,
                                             "TextureImporter:"))
            self.assertIn("TextureImporter:",
                          Path(path).read_text(encoding="utf-8"))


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
