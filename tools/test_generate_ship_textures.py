#!/usr/bin/env python3
"""Tests for tools/generate_ship_textures.py.

Run with: python3 -m unittest discover -s tools -p 'test_*.py'
"""

import unittest

import numpy as np

import generate_ship_textures as gen


class ShipTextureTests(unittest.TestCase):
    def test_a_flat_height_field_is_a_flat_normal(self):
        normal = gen.height_to_normal(np.full((8, 8), 0.5), 3.0)
        self.assertTrue(
            np.allclose(normal, np.array([0.5, 0.5, 1.0])),
            "no slope means the encoded normal points straight out",
        )

    def test_render_is_deterministic(self):
        first = gen.render(64)
        second = gen.render(64)
        self.assertEqual(set(first), set(second))
        for name in first:
            self.assertEqual(first[name].tobytes(), second[name].tobytes())

    def test_the_nozzle_bands_run_across_the_v_axis(self):
        images = gen.render(64)
        values = np.asarray(images["nozzle_albedo"], dtype=np.float64)
        across_rows = float(values.std(axis=1).mean())
        down_columns = float(values.std(axis=0).mean())
        self.assertGreater(
            down_columns,
            across_rows * 3,
            "bands at a constant V vary down the image, not across it",
        )


if __name__ == "__main__":
    unittest.main()
