---
type: Reference
title: Ship parts
description: The procedural mesh kit for the truss, cargo crate, tank, and drive, its UVs and generated textures, and the preview scene that shows them.
tags: [technical, rendering, ship, meshes, textures, preview]
status: draft
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T00:00:00Z }
---

# Ship parts

The first pass at the cheap ship's physical kit, matching the direction in
[Ship and story](/vision/ship-and-story.md): a triangle-girder truss, standard
cargo crates, spherical gas or liquid tanks, and a torch drive. The four parts
are built procedurally in C# — no imported model file — and laid out in a
preview scene for review.

This is **not the flight ship yet**. The flight session still draws the capsule
marker described in [Architecture](/technical/architecture.md); assembling the
kit into a hull is a separate step.

## The four parts

Every part is built in metres with its long axis along local **+Z** and flat or
smooth normals as the shape needs. The truss, crate, and tank are centred on
their origin; the drive's origin is at the throat, so it spans −1.75 m to
+3.0 m. The dimensions are public constants on `ShipParts`, so a later socket
can refer to them instead of copying numbers.

| Part | Builder | Size and notes |
|---|---|---|
| Truss girder | `BuildTrussGirder` | 4 m long with five nodes (1 m spacing), 0.45 m triangle radius, 4 bays. Three capped longerons, a strut ring per node, one diagonal per side per bay. |
| Cargo crate | `BuildCargoCrate` | 2 m × 2 m × 4 m. Inset panel box inside a twelve-edge frame, two rib bands, and doors with a seam, lock bar, and handles on the +Z end. |
| Spherical tank | `BuildSphericalTank` | 1.2 m radius, 28 × 18 sphere. Equatorial clamp band and a boss at each pole. |
| Drive | `BuildDriveHousing`, `BuildDriveBell` | 4.75 m from the rear plate to the bell rim. Capped housing with rib rings, four rails, and a throat; a double-walled bell with a quadratic curved contour and a flat rim. |

The mesh builder chooses triangle winding from an outward hint, so a part cannot
be built inside-out by accident. A test checks that every triangle's front face
agrees with its vertex normals.

## UVs and textures

Every mesh carries a UV set and tangents. The mapping is metric where the shape
allows it, with one tile per **2 m** (`ShipParts.TextureMetresPerTile`):

- Boxes project each face onto the tile, so plate seams stay a consistent size.
- Cylinders round U to a whole tile around the circumference when it is at
  least three-quarters of a tile, and keep the metric fraction on thin members
  such as truss beams; V runs along the axis in metres.
- The sphere rounds U to a whole tile around the equator and runs V from pole
  to pole.
- The bell is the exception: U wraps once and V runs 0 at the throat to 1 at the
  rim, so a band at a constant V runs around the cone.

`Assets/Resources/Shaders/BodyLit.shader` now samples `_MainTex` and a
tangent-space `_BumpMap`. A new `_UseTint` multiplies the map by `_Color`, so one
grey hull map serves the truss, crate, tank, and housing in their own paint.
Planets leave `_UseTint` at 0 and render as before.

The textures are generated, not painted. `tools/generate_ship_textures.py`
writes four 1024 × 1024 maps into `Assets/Resources/Ship`:

| Map | Contents |
|---|---|
| `hull_albedo` | Riveted plate grid with grime, light grey so it can be tinted. |
| `hull_normal` | Grooves along the plate seams and the rivet bumps. |
| `nozzle_albedo` | Eight dark bands at a constant V, with faint longitudinal seams. |
| `nozzle_normal` | The same bands raised as ridges. |

Each normal map is derived from a height field. `ShipTextureImporter` pins the
albedo to sRGB and the normal maps to linear `NormalMap`, repeat-wrapped with
mipmaps, so a re-import cannot silently decode the bump as colour.

## Preview scene

`Tools ▸ Time to Explore ▸ Create Ship Parts Scene` writes
`Assets/Scenes/ShipParts.unity`. The scene holds a camera, the lit material's key
light, and a `ShipPartsPreview` component that builds the kit in `Awake`. Press
Play to see the row and the slow turntable.

The components live in `Assets/Scripts/Rendering/`:

- `ShipParts.cs` — the mesh builders, dimensions, UVs, and tangents.
- `ShipPartsPreview.cs` — the layout, materials, texture binding, colours, and turntable.
- `Assets/Editor/ShipTextureImporter.cs` — the albedo and normal-map import rules.

The preview is an inspection tool only. It adds no ship behaviour and does not
touch the flight scene.

## Captures

The look is a judgement, so the review images are an editor entry point rather
than a test gate. It writes one overview and one close-up per part:

```bash
SHIP_PARTS_CAPTURE_DIR="$PWD/Screenshots/ship-parts" python3 tools/unity_guard.py \
    --log /tmp/ship-parts-capture.log -- "$UNITY_BIN" -batchmode \
    -projectPath "$PWD/.cache/test-project/TimeToExplore" \
    -executeMethod TimeToExplore.EditorTools.CaptureShipParts.Capture \
    -logFile /tmp/ship-parts-capture.log -quit
```

The render needs the graphics device, so the command deliberately omits
`-nographics`. The capture lights each shot from over the camera's shoulder and
reads through a linear half-float target, the same rule the other captures use.

## Tests

`ShipPartsTests` (EditMode, `presentation`) covers the crate's declared 2 × 2 ×
4 m bounds, the truss length and section, the tank's roundness and polar bosses,
the housing-to-bell join at the throat, finite vertices and unit normals on every
mesh, winding against the normals, UVs and tangents, the bell's wrap-around UV
layout, determinism, and the preview's four-part layout with no overlap. The
fast `check.sh` gate regenerates the four textures and compares them pixel for
pixel, and `tools/test_generate_ship_textures.py` covers the flat-normal case,
determinism, and that the nozzle bands run across V.

# What is not here yet

- **The hull.** The parts are not assembled, and the ship in flight is still the
  capsule marker.
- **Material detail.** The generated plates and bands are a first pass: no wear,
  decals, or per-part maps, and the tank and crate share the hull set.
- **Sockets.** There is no rule yet for how a crate sits on a truss or how a tank
  bolts to a frame; the preview simply puts them in a row.
