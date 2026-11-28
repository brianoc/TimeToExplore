---
type: Architecture
title: Planet icons
description: The brass medallion each planet wears on the HUD, the shared ring and per-body portrait, and how the portraits are rendered from the game's own albedo maps and stylised into 256 px sprites.
tags: [technical, ui, hud, icons, art, sprites, pipeline, albedo]
status: active
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T14:10:00Z }
---

# What they are

The Sun and the eight planets wear a brass medallion above their marker: a
polished metal ring around a small portrait of the body. The icon is HUD
decoration on top of the orrery, not a replacement for the planet. The real
sphere is still drawn underneath, and pressing `F` still frames it.

The medallion is **36 reference pixels** at every distance, so it never grows
with the body. **It is centred on the body**, so the planet sits inside the ring
the way the reference drawing showed. Once the body's **drawn** disc — the one
the minimum-apparent-size aid inflates — grows past the medallion, the icon
slides up to clear the limb, because a badge parked on a close planet hides the
thing it marks. The changeover is a smoothstep between a disc 0.8 and 1.6 times
the medallion, so it moves rather than pops. The name and distance sit to the
right of the icon, centred on it. The selected body's icon grows by **15%**.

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
| Disc | `Icons/planet_<id>` | Dark well, the body's portrait, limb shading, a gold hairline, and Saturn's ring |
| Ring | `Icons/planet_ring` | The polished brass torus, transparent elsewhere |

The disc carries its own dark well and hairline, so it still reads as a
medallion if the ring fails to load.

# The portrait

A portrait is a **lit sphere rendered from the game's own albedo map** — the
same 2048 × 1024 JPEG the body samples at arrival
([Planet appearance](/technical/planet-appearance.md)). The generator projects
it onto a sphere at four times the sprite size, samples it bilinearly with
longitude wrap, and shades it with the same `ambient + (1 − ambient)·N·L` form
as `TimeToExplore/BodyLit`, with a limb falloff and a thin atmosphere rim in
the catalogue's own atmosphere colour.

Each body shows a chosen face, so the icon is recognisable rather than merely
accurate:

| Body | Face and grade |
|---|---|
| Sun | Its own light: white-gold core to deep orange limb, no sphere map |
| Mercury | Heavily cratered hemisphere, lifted 12% for legibility |
| Venus | Cream cloud deck, desaturated so it does not read as brown |
| Earth | Africa and Europe, the Atlantic at the limb, a blue haze rim |
| Mars | Valles Marineris across the disc, rust atmosphere |
| Jupiter | The red spot near the middle, bands curving to both limbs |
| Saturn | A globe at half the others' size, darkened and warmed to set off a pale ring plane |
| Uranus | Pale cyan, saturation lifted to separate it from Neptune |
| Neptune | Deep blue with the darker band and a bright hood |

The grade is applied **after** the lighting, not instead of it: a saturation
lift, a 6% contrast lift, and a 14-level posterise blended half-and-half. That
flattens the map's noise into readable bands at 36 px without turning the
planet into a cartoon. Colour, silhouette, and one strong feature are what
survive; Saturn's ring is the clearest example, so its globe is drawn smaller
than the others to give the ring room.

# Saturn's ring plane

Saturn's ring is not a hoop drawn round the globe. It is a **flat sheet of
concentric bands**, because a round cross-section reads as a wire tube at HUD
size, and the bands with their gaps are what make the planet Saturn:

| Band | Share of the ring's width | Read |
|---|---|---|
| C ring | inner 22% | Faint grey veil; the globe shows through it |
| B ring | 22–50% | The dense, icy bright band |
| Cassini division | 50–74% | A true gap, so the backing shows through |
| A ring | 74–97% | A second bright band, with a thin Encke gap near its edge |

The plane is opened about 20° to the line of sight — the sine of that angle is
the ellipse's flatten — and its major axis is rotated 16° in the image. The
ring's near half lies across the globe and its far half disappears behind the
limb; only the ansae, the parts outside the globe's silhouette, show on the
far side. A band's **density** does double duty: it is brightness where the
ring lies over the dark well, and transparency where it crosses the globe,
which is why the C ring lets the planet show through and the B ring hides it.

The band order and rough shares follow the real rings; the frame compresses
them. At true scale Saturn's A ring reaches 2.27 planet radii, which will not
fit inside a 96 px disc with a readable globe. The globe is drawn at **46 px**
and the ring from 52 to 90 px, so the ring is a little narrower than life and
the planet much smaller than the other icons'. The ring stops short of the
disc's hairline and never reaches the shared brass band.

# The brass ring

The ring is procedural metal, not a gradient stroke. For each pixel it
computes the angle round the circle and the position across the band, then:

* a broad warm reflection and a hard specular, both tied to the angle, so the
  highlight stays where the geometry puts it;
* a round torus cross-section, so the middle of the band carries the
  reflection and the edges turn away and darken;
* a narrow specular line where the rounded surface faces the light;
* machined bevels — a dark rim and a bright catch at both edges;
* a soft shadow just outside the torus, which grounds it on the backing.

The highlight is yellow-white and the opposite side is a deep saturated
bronze. That contrast, rather than any single colour, is what tells the eye it
is polished metal.

# Why PNG, and why not SVG

Unity has no native SVG importer. The old `com.unity.vectorgraphics` package is
deprecated and will not reliably tessellate, and it would add a runtime
tessellation cost for a 36 px HUD element. A PNG sprite is cheaper, sharper at
this size, and needs nothing in the build.

The art is no longer vector at all. A lit sphere is a per-pixel computation,
so the first pass's SVG drawings were replaced by a numpy renderer
([ADR-029](/decisions/adr-029-planet-icon-portraits.md)). The Python module is
the master; there is no intermediate vector file.

```bash
python3 tools/generate_planet_icons.py                    # write the sprites
python3 tools/generate_planet_icons.py --check            # verify, write nothing
python3 tools/generate_planet_icons.py --sheet out/sheet.png
```

`--check` re-renders every sprite in memory and compares pixels with the
committed PNG, and compares each `.meta` GUID with the one the generator emits.
`tools/check.sh` runs it in the fast gates, so a sprite that drifts from the
drawing fails the build before Unity starts. The tooling test
`test_generate_planet_icons.py` separately proves the ring band is
pixel-identical on every icon, and that every catalogued planet has a design.

It needs **numpy and Pillow only**, both already in the shared `.venv`. There
is no Cairo dependency and no SVG step.

# Sprites and import settings

The sprites are **256 × 256** — about seven times the displayed size, so they
are still sharp on a 4K canvas and the mip chain has something to work with.
They live at `Assets/Resources/Icons/` and load by name:

```csharp
Resources.Load<Sprite>("Icons/planet_ring");
Resources.Load<Sprite>("Icons/planet_" + body.Id);
```

The `.meta` files are emitted by the generator with a **stable GUID** derived
from the file stem, so re-running never breaks a reference. An existing meta
with the right GUID and importer block is left exactly as Unity wrote it: Unity
adds sprite tables and importer fields the generator's template does not carry,
and rewriting the file on every run threw them away. Only a missing file, one
with the wrong GUID, or one without its importer block is replaced. They
import as Single sprites, mip-mapped, uncompressed, FullRect, alpha is
transparency. Keep the meta beside its PNG; a sprite imported as a plain
texture loads as `null` and the HUD falls back to the text label with one
warning per body.

The icon is supersampled 4× and filtered down in **premultiplied alpha**, then
stored straight with transparent texels blacked out, so the brass edge and the
limb stay clean in the mip chain instead of picking up a halo.

The texture is sRGB. The HUD needs no conversion: `UI/Default` converts the
vertex colour in a linear project, exactly as it does for the rest of the
palette ([ADR-021](/decisions/adr-021-linear-colour-space.md)).

The portraits are a **derivative work** of the CC BY 4.0 albedo maps, and
`Assets/Resources/Planets/ATTRIBUTION.md` says so.

# Adding or changing a body

1. Add a `Design` to `DESIGNS` in `tools/generate_planet_icons.py`, add its id
   to `ORDER` and `LABELS`, and give it a line in the portrait table above.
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
