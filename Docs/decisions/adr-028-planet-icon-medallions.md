---
type: Decision Record
title: "ADR-028: planet medallions as generated PNG sprites"
description: Give the Sun and the eight planets a fixed-size gold medallion at every distance, draw the art as SVG in a Python generator, rasterise it to 256 px sprites, and share one ring sprite across every icon.
tags: [decision, hud, ui, icons, sprites, svg, art-pipeline]
status: accepted
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T13:10:00Z }
---

# Context

> **Superseded in part (2026-11-28):** the art and the authoring pipeline are
> superseded by [ADR-029](/decisions/adr-029-planet-icon-portraits.md). The
> planets are now lit spheres rendered from the game's own albedo maps, and the
> ring is procedural metal, both in numpy; `cairosvg` and the SVG drawings are
> gone. The placement is superseded too: the medallion is now **centred on the
> body**, so the planet sits inside the ring, and it only lifts clear of the
> limb once the drawn disc grows past the medallion. Everything else here
> still stands: the fixed 36 px, the selected scale, the one shared ring sprite
> with a per-body disc, the 256 px PNG format and its GUID-bearing metas, the
> fast gate, and the text-label fallback. The history below is kept as written.

The orrery shows a planet as a marker the minimum-apparent-size aid inflates to
4.5 px, plus a text label. At the wide framing that is the normal view, the
player can tell that a planet is somewhere but not which one it is without
reading. The ask was a small, recognisable badge above each far-off planet: a
metallic gold ring, the same and the same size for every body, around a simple
stylised drawing of that body.

Two format questions had to be settled before any art was drawn.

* **Can the icons ship as SVG?** Unity has no native SVG importer. The
  `com.unity.vectorgraphics` package is deprecated and tessellates at runtime;
  for a 36 px HUD element that is a package, a runtime cost, and no benefit.
* **Should Blender or a vector editor be part of the pipeline?** Blender is a 3D
  DCC and the wrong tool for flat 2D badges. A hand-kept set of vector files
  would also duplicate the shared ring nine times, which is exactly the thing
  the design says must not vary.

The project already has a pattern for this: `generate_skybox.py` and
`generate_bright_stars.py` draw committed assets from a script, and
`tools/check.sh` re-runs them and compares the output. The icons fit that
pattern better than a new app in the loop.

# Decision

1. **The Sun and the eight planets wear a medallion, always, at a fixed 36 px.**
   Moons, asteroids, and stations keep a text label only. The icon sits above
   the body's **drawn** disc, so it clears the planet on a close pass instead of
   covering it, and is clamped inside the viewport at a screen edge. The
   selected body's icon grows by 15%.
2. **One ring sprite, one disc sprite per body.** Each icon is two `Image`
   components. The ring is literally the same asset on every icon, so it cannot
   drift; the disc carries the body's art, a dark backing, and its own hairline,
   so it still reads if the ring is missing.
3. **The master is a Python drawing, not an SVG file.** `tools/generate_planet_icons.py`
   composes the ring and each disc as SVG and rasterises it with `cairosvg`.
   `--svg <dir>` exports the composed drawings for inspection or a vector
   editor, but the module is the source of truth. This keeps the ring shared by
   construction, the art diffable, and the output reproducible.
4. **Sprites are 256 px PNGs in `Resources/Icons/`, imported as Single sprites
   with mipmaps and no compression.** The texture has seven times the displayed
   resolution, so it stays sharp on a 4K canvas. The `.meta` files are emitted
   by the generator with a GUID derived from the file stem, so a re-run never
   breaks a reference.
5. **The fast gate verifies the sprites.** `--check` re-renders every icon and
   compares pixels with the committed PNG, and compares each meta GUID. A
   tooling test proves the ring band is pixel-identical on every icon.
6. **A missing sprite degrades, it does not fail.** The HUD warns once per body
   and falls back to the text label, so a new catalogue planet without art is
   still playable and still named.

# Consequences

**Positive**

* The planet a player is looking at is identifiable by shape and colour in the
  same glance as its position, without reading a label.
* There is exactly one ring drawing, so "the same ring on every planet" is a
  structural fact rather than a review rule.
* The art is a small, readable Python file: no binary source, no editor
  dependency, and changes show up as a normal diff plus a regenerated sprite.
* The gate catches a sprite that has drifted from its drawing before Unity is
  even started.

**Negative**

* The art lives in Python drawing primitives rather than in a vector editor, so
  a designer cannot iterate by dragging handles; they edit the generator or
  take the exported SVG and port the change back.
* `cairosvg` is one more dependency for the tooling, and it needs a system Cairo
  library. The committed sprites mean the game itself needs neither.
* 256 px uncompressed sprites cost about 260 KB each on the GPU. Ten of them is
  trivial for a prototype but is worth revisiting if the set grows to all 137
  bodies.
* A fixed-size icon on a very close pass sits above the planet's limb rather
  than on it, which is the intended behaviour but is a deliberate break from
  world-space annotation.

# Alternatives considered

**Ship SVG and a Unity vector package.** Rejected: deprecated importer, runtime
tessellation, and gradient support that does not match the art. The icons are
small enough that a PNG is the better texture.

**Draw the icons in Blender and render them out.** Rejected: a 3D DCC for flat
2D badges adds an application, a render step, and a source file per icon for a
worse pipeline than forty lines of Python. Blender stays the ship's tool.

**One composed sprite per planet, ring baked in.** Rejected: nine copies of the
ring can drift, and the design explicitly wants one ring. Two images per icon
cost one extra draw call and guarantee the identity.

**A single sprite plus a tint or shader pattern.** Rejected: the bodies differ by
more than hue — bands, a polar cap, a ring — and a tint cannot carry that at
36 px.

**Draw at 128 px.** Rejected: on a scaled 4K canvas the icon is 68 px, so 128
leaves too little headroom for the mip chain. 256 is still a small texture.

**Let the icon grow with the body.** Rejected: the icon is an annotation, not
part of the planet. Growing it would cover the planet exactly when the real
sphere is most worth looking at.

# Revisit when

* the icon set grows beyond the planets (moons or stations), which changes both
  the clutter question and the texture budget,
* the HUD moves to a resolution-independent or signed-distance rendering path,
* or an icon needs art that the Python primitives cannot express, at which
  point exporting the SVG and adopting a vector editor becomes worth its cost.
