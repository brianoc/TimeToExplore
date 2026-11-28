---
type: Decision Record
title: "ADR-029: planet portraits rendered from the real albedo maps"
description: Replace the flat vector planets with lit spheres rendered from the same albedo maps the game samples, grade them with a gentle posterise, and give the ring a procedural brass shader with a conic sheen.
tags: [decision, hud, ui, icons, art-pipeline, textures, brass]
status: accepted
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T14:05:00Z }
---

# Context

[ADR-028](/decisions/adr-028-planet-icon-medallions.md) shipped the first set:
vector planets — a blue disc with green blobs for Earth, bands for Jupiter, a
tilted ellipse for Saturn. They read at 36 px, but they read as symbols of
planets rather than as the planets the game already draws well. The project
owns nine 2048×1024 albedo maps (Solar System Scope, CC BY 4.0) that
`BodyLit` samples at close range, so the honest source for an icon is the same
art the player flies up to.

The first pass's other choice — authoring as SVG and rasterising with
`cairosvg` — was made for flat vector shapes. It is the wrong tool for a
lit sphere: the portrait has to be shaded per pixel, not drawn as paths.

# Decision

1. **A portrait is a lit sphere rendered from the game's own albedo map.**
   `tools/generate_planet_icons.py` loads the same JPEG the body uses at
   arrival, projects it onto a sphere at 4× the sprite size, and shades it with
   the same `ambient + (1 − ambient)·N·L` form as `BodyLit`. The maps are
   sampled bilinearly with longitude wrap, so the limb does not alias.
2. **Each body shows a chosen face.** Earth shows Africa, Mars Valles
   Marineris, Jupiter the red spot. The longitude, latitude, and tilt are
   per-body parameters, not a random slice, so the icon is recognisable rather
   than merely accurate.
3. **Stylise after lighting, not instead of it.** A saturation lift, a 6%
   contrast lift, and a 14-level posterise blended half-and-half flatten the
   map's noise into readable bands at 36 px without turning the planet into a
   cartoon. A thin atmosphere rim uses the catalogue's own atmosphere colour.
4. **The ring is procedural metal, not a gradient stroke.** A conic sheen from
   a broad warm reflection and a hard specular, modulated by a round torus
   cross-section, plus machined bevels at both rims and a soft shadow. It reads
   as polished brass from any angle because the highlight is tied to the
   geometry, not to a linear gradient across a square.
5. **`cairosvg` leaves the toolchain.** The renderer is numpy and Pillow, which
   the tooling virtualenv already had. The fast gate no longer needs Cairo, and
   the art is one coherent procedural pipeline instead of paths over raster.
6. **Saturn's ring is a flat sheet of bands, drawn in the same pass.** It is
   computed in the tilted ring plane and clipped to the dark well, with the far
   half hidden behind the globe and the near half in front. Its radius carries
   a density profile — C ring, B ring, Cassini division, A ring — and that
   density is brightness over the dark well and transparency over the globe. A
   shaded round cross-section, the first attempt, reads as a wire hoop at 36 px;
   the bands with their gaps are what the eye recognises as Saturn. The globe
   is drawn at half the other icons' size so the ring has room.
7. **The sprites are still two layers.** One shared ring, one disc per body,
   both 256 px PNGs, both mip-mapped and uncompressed. Everything in ADR-028
   about sprite format, GUIDs, the fast gate, and the text-label fallback
   stands.

# Consequences

**Positive**

* An icon looks like the planet in the game, because it is drawn from the same
  map with the same lighting model. The portrait inherits future map
  improvements for free.
* The ring can be inspected and tuned as maths — angle, cross-section, bevels —
  rather than as a stack of SVG paths.
* One dependency fewer on the gate, and the whole icon is reproducible in a few
  seconds.
* The shared-ring guarantee is now enforced by a test that composites every
  icon and compares the ring band pixel for pixel.

**Negative**

* The icon is a derived work of the CC BY 4.0 maps, so the attribution note has
  to say so. It does.
* Portraits are only as good as the map: Venus is a near-featureless cloud
  deck, and Uranus and Neptune are smooth balls at this scale. Their identity
  rests on colour and the banding that survives the grade.
* The generator depends on the game's texture folder layout. Moving the maps
  breaks the icons, and the tooling test is what catches it.
* Posterising is a taste call; too much of it turns the limb into contour
  rings.

# Alternatives considered

**Screenshot each planet in the running game and filter it.** The literal
reading of the request. Rejected for three reasons: the capture needs the
scene, the camera, and a graphics device, so it cannot run in the fast gate;
the result would silently drift whenever the scene or the lighting changed;
and a captured planet is half in shadow, which is wrong for a medallion. The
albedo render reproduces what the game shows without those costs.

**Render the spheres in Blender.** Rejected: an application, a scene, and a
source file per icon, for an image numpy can produce in a second and the gate
can re-derive.

**Keep the vector planets and simply add the brass ring.** Cheapest, and the
first pass. Rejected because the planet art was the part the person asking
wanted improved, and the maps were already sitting in the project.

**Use a strong toon filter (hard posterise, ink outline).** Rejected: at 36 px
an ink outline eats the limb, and hard banding turns Jupiter into stripes of
flat colour. The half-strength posterise keeps the texture's character.

# Revisit when

* rings and scattering land in the game, and the icons should follow the
  rendered look rather than the albedo map,
* the portrait needs geometry an albedo map cannot show (Saturn's ring already
  does),
* or the icon set grows to moons and asteroids, where a per-body face and tilt
  would need more parameterisation than one function can hold.
