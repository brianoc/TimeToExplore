---
type: Architecture
title: Planet icons
description: The gold medallion each planet wears on the HUD, the shared ring and per-body disc, and why the art is drawn in Python and rasterised to PNG sprites rather than shipped as SVG.
tags: [technical, ui, hud, icons, art, sprites, pipeline]
status: active
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T13:05:00Z }
---

# What they are

The Sun and the eight planets wear a gold medallion above their marker: a
metallic ring around a flat, stylised drawing of the body. The icon is HUD
decoration on top of the orrery, not a replacement for the planet. The real
sphere is still drawn underneath, and pressing `F` still frames it.

The medallion is **36 reference pixels** at every distance, so it never grows
with the body. It sits above the body's **drawn** disc — the one the
minimum-apparent-size aid inflates — with 8 px of clear space, so a close pass
lifts the icon clear of the planet instead of burying it. The name and distance
sit to the right of the icon, centred on it. The selected body's icon grows by
**15%**. A body near a screen edge has its icon clamped inside the viewport.

The rule is [BodyIcons](/technical/selection-and-camera.md#drawing-rules):
the **star and planets** carry an icon; **moons, asteroids, and stations** keep
a text label only. Small bodies are numerous and their names are what the
player reads; a planet is a destination and the medallion is what makes it
findable in a wide field.

# One ring, nine discs

Each icon is two `Image` components: a **disc** at the bottom and the **shared
ring** on top. That is not a convenience — it is the rule that the ring is
identical on every planet, because there is exactly one ring sprite. Nine
copies of one drawing would drift the first time somebody nudged a highlight.

| Layer | Sprite | Content |
|---|---|---|
| Disc | `Icons/planet_<id>` | Dark backing, the body's art, sphere shading, a thin gold hairline |
| Ring | `Icons/planet_ring` | The metallic gold torus, transparent elsewhere |

The disc carries its own dark backing and hairline, so it still reads as a
medallion if the ring fails to load.

# The suite

| Body | Drawing |
|---|---|
| Sun | White-gold core to deep orange limb |
| Mercury | Grey, darker craters |
| Venus | Cream, pale cloud bands |
| Earth | Blue ocean, green continents, thin white cloud |
| Mars | Rust, dark regions, a white polar cap |
| Jupiter | Cream and tan bands, the red spot |
| Saturn | A smaller globe with the ring passing behind and in front |
| Uranus | Pale cyan, faint bands |
| Neptune | Deep blue, darker bands, a dark spot |

The art is deliberately flat and simple. At 36 px, curvature, texture, and
detail disappear; colour, silhouette, and one strong feature survive. Saturn's
ring is the clearest example: the planet is drawn smaller than the others so
the ring has room to read.

# Why PNG, not SVG

Unity has no native SVG importer. The old
`com.unity.vectorgraphics` package is deprecated and will not reliably
tessellate the gradients these icons use, and it would add a runtime
tessellation cost for a 36 px HUD element. A PNG sprite is cheaper, sharper at
this size, and needs nothing in the build.

SVG is still the right **authoring** shape — the art is circles, arcs, paths,
and gradients — so the generator composes the drawing as SVG and rasterises it.
The Python module is the master; an SVG is an export you can open and inspect,
not a file the game reads.

```bash
python3 tools/generate_planet_icons.py                    # write the sprites
python3 tools/generate_planet_icons.py --check            # verify, write nothing
python3 tools/generate_planet_icons.py --svg out/         # also export the SVGs
python3 tools/generate_planet_icons.py --sheet out/sheet.png
```

`--check` re-renders every sprite in memory and compares pixels with the
committed PNG, and compares each `.meta` GUID with the one the generator emits.
`tools/check.sh` runs it in the fast gates, so a sprite that drifts from the
drawing fails the build before Unity starts. The tooling test
`test_generate_planet_icons.py` separately proves the ring band is
pixel-identical on every icon.

It needs `cairosvg` and Pillow. The shared `.venv` has both:
`uv pip install --python .venv/bin/python cairosvg`.

# Sprites and import settings

The sprites are **256 × 256** — about seven times the displayed size, so they
are still sharp on a 4K canvas and the mip chain has something to work with.
They live at `Assets/Resources/Icons/` and load by name:

```csharp
Resources.Load<Sprite>("Icons/planet_ring");
Resources.Load<Sprite>("Icons/planet_" + body.Id);
```

The `.meta` files are emitted by the generator with a **stable GUID** derived
from the file stem, so re-running never breaks a reference. They import as
Single sprites, mip-mapped, uncompressed, FullRect, alpha is transparency. Keep
the meta beside its PNG; a sprite imported as a plain texture loads as `null`
and the HUD falls back to the text label with one warning per body.

The texture is sRGB. The HUD needs no conversion: `UI/Default` converts the
vertex colour in a linear project, exactly as it does for the rest of the
palette ([ADR-021](/decisions/adr-021-linear-colour-space.md)).

# Adding or changing a body

1. Add a function to `DESIGNS` in `tools/generate_planet_icons.py`, add its id
   to `ORDER` and `LABELS`, and give it a line in the table above.
2. Run the generator without `--check` to write the sprite and its meta.
3. Run the tooling tests and `tools/check.sh --fast`.
4. `BodyIconsTests` fails if a catalogued star or planet has no sprite, so the
   suite cannot drift from the catalogue silently.

An icon only appears for a body the label rule already agrees to draw, so a
body behind the camera or off screen costs nothing.

# What this is not

The icons are screen-space uGUI, like every other HUD element. They are not
world-space canvases and they do not scale with the field of view, the orbit
distance, or a RenderTexture viewport. They also do not change picking: a click
still goes through the marker hit test in
[Selection and camera focus](/technical/selection-and-camera.md).
