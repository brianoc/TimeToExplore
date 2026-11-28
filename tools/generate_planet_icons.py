#!/usr/bin/env python3
"""Generate the planet icon sprites for the HUD marker badges.

Each icon is a gold medallion: one shared metallic ring around a flat,
stylised drawing of its body. The ring is a single sprite shared by every
planet, so it cannot drift from one icon to the next; only the disc is unique.

The drawing lives here rather than in hand-kept SVG files because the shared
ring has to be identical by construction and the output has to be reproducible
under `tools/check.sh`. A composed SVG is emitted for inspection or for hand
editing in Inkscape with `--svg <dir>`; that export is a copy, not the master.

Usage:
    python3 tools/generate_planet_icons.py
    python3 tools/generate_planet_icons.py --check      # compare, write nothing
    python3 tools/generate_planet_icons.py --svg out/   # also write the SVGs
    python3 tools/generate_planet_icons.py --sheet out/icons.png

Requires cairosvg and Pillow. The sprites are 256 px squares; the HUD draws
them at 36 px, so the texture has room for a 4K canvas and mipmaps.

The committed PNGs are imported as Single sprites by the `.meta` files beside
them. Do not move or rename one without moving its meta, or the sprite loads
as a plain texture and the HUD logs a missing icon.
"""

from __future__ import annotations

import argparse
import io
import math
import os
import struct
import sys

import cairosvg
from PIL import Image

# --- Geometry ---------------------------------------------------------------

SIZE = 256
CENTRE = 128.0

# The ring's centre line and its drawn thickness. The outer edge sits at 118 px,
# which leaves 10 px of transparent margin so the sprite is not clipped in the
# mip chain or by bilinear sampling at small on-screen sizes.
RING_RADIUS = 112.0
RING_WIDTH = 10.0
RING_OUTLINE = 12.5

# The disc is the dark backing behind the planet art, and the art fills it.
DISC_RADIUS = 96.0
ART_RADIUS = 93.0

GOLD_BASE = "#c9a24a"
GOLD_LIGHT = "#fff2b8"
GOLD_DARK = "#8a5f18"
GOLD_EDGE = "#2a1c05"
RIM_HAIRLINE = "#d9b45a"

# The order the suite is presented in, and the id each file is named for. The
# ids match `solar_system.json`; `validate` fails if a catalogued star or
# planet has no design here.
ORDER = (
    "sun",
    "mercury",
    "venus",
    "earth",
    "mars",
    "jupiter",
    "saturn",
    "uranus",
    "neptune",
)

LABELS = {
    "sun": "Sun",
    "mercury": "Mercury",
    "venus": "Venus",
    "earth": "Earth",
    "mars": "Mars",
    "jupiter": "Jupiter",
    "saturn": "Saturn",
    "uranus": "Uranus",
    "neptune": "Neptune",
}

RING_SPRITE = "planet_ring"


def disc_sprite(body_id: str) -> str:
    """The resource file stem for one body's disc."""
    return f"planet_{body_id}"


# --- SVG helpers ------------------------------------------------------------


def _point(radius: float, degrees: float) -> tuple[float, float]:
    angle = math.radians(degrees)
    return CENTRE + radius * math.cos(angle), CENTRE + radius * math.sin(angle)


def arc_path(radius: float, start: float, end: float) -> str:
    """A circular arc as an SVG path, clockwise from `start` to `end` degrees."""
    x0, y0 = _point(radius, start)
    x1, y1 = _point(radius, end)
    large = 1 if abs(end - start) > 180.0 else 0
    return f"M {x0:.2f} {y0:.2f} A {radius} {radius} 0 {large} 1 {x1:.2f} {y1:.2f}"


def radial(gid: str, stops, cx: float = 0.38, cy: float = 0.32, r: float = 0.78) -> str:
    body = "".join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in stops)
    return f'<radialGradient id="{gid}" cx="{cx}" cy="{cy}" r="{r}">{body}</radialGradient>'


def svg_document(defs: str, content: str) -> str:
    return (
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{SIZE}" height="{SIZE}" '
        f'viewBox="0 0 {SIZE} {SIZE}">'
        f"<defs>{defs}</defs>{content}</svg>"
    )


# --- The shared ring --------------------------------------------------------


def ring_svg() -> str:
    """The one gold ring every icon wears.

    A flat warm gold base, a dark outline that doubles as the inner and outer
    edge, a bright sheen on the upper left and a dim one lower right. Drawn as
    arcs rather than a gradient so the sheen stays in the same place on every
    icon and the metal does not rotate with the planet's spin.
    """
    content = (
        f'<g fill="none" stroke-linecap="round">'
        f'<circle cx="{CENTRE}" cy="{CENTRE}" r="{RING_RADIUS}" '
        f'stroke="{GOLD_EDGE}" stroke-width="{RING_OUTLINE}" opacity="0.9"/>'
        f'<circle cx="{CENTRE}" cy="{CENTRE}" r="{RING_RADIUS}" '
        f'stroke="{GOLD_BASE}" stroke-width="{RING_WIDTH}"/>'
        f'<path d="{arc_path(RING_RADIUS, 10, 105)}" '
        f'stroke="{GOLD_DARK}" stroke-width="4" opacity="0.55"/>'
        f"</g>"
        f'<path d="{arc_path(RING_RADIUS, 165, 300)}" fill="none" '
        f'stroke="{GOLD_LIGHT}" stroke-width="3.2" opacity="0.9" stroke-linecap="round"/>'
        f'<path d="{arc_path(RING_RADIUS, 20, 80)}" fill="none" '
        f'stroke="{GOLD_LIGHT}" stroke-width="2" opacity="0.35" stroke-linecap="round"/>'
    )
    return svg_document("", content)


# --- Per-body discs ---------------------------------------------------------


def disc(defs: str, art: str) -> str:
    """Wrap a body's art in the dark backing disc, the shade, and the hairline."""
    defs = (
        f'<clipPath id="disc"><circle cx="{CENTRE}" cy="{CENTRE}" r="{DISC_RADIUS}"/></clipPath>'
        f'<clipPath id="art"><circle cx="{CENTRE}" cy="{CENTRE}" r="{ART_RADIUS}"/></clipPath>'
        '<radialGradient id="shade" cx="0.36" cy="0.30" r="0.80">'
        '<stop offset="0.30" stop-color="#000000" stop-opacity="0"/>'
        '<stop offset="0.72" stop-color="#000000" stop-opacity="0.12"/>'
        '<stop offset="1" stop-color="#000000" stop-opacity="0.50"/>'
        "</radialGradient>" + defs
    )
    content = (
        f'<circle cx="{CENTRE}" cy="{CENTRE}" r="{DISC_RADIUS}" fill="#0a0d14"/>'
        f'<g clip-path="url(#art)">{art}</g>'
        f'<circle cx="{CENTRE}" cy="{CENTRE}" r="{ART_RADIUS}" fill="url(#shade)"/>'
        f'<circle cx="{CENTRE}" cy="{CENTRE}" r="{DISC_RADIUS - 0.6}" fill="none" '
        f'stroke="{RIM_HAIRLINE}" stroke-width="1.4" opacity="0.45"/>'
    )
    return svg_document(defs, content)


def _sphere(defs: str, art: str) -> str:
    return disc(defs, f'<circle cx="{CENTRE}" cy="{CENTRE}" r="{ART_RADIUS}" fill="url(#base)"/>' + art)


def sun_svg() -> str:
    defs = radial("base", [(0, "#fffbe0"), (0.55, "#ffd75e"), (0.86, "#ff9f1c"), (1, "#e2701a")])
    return _sphere(
        defs,
        f'<circle cx="{CENTRE}" cy="{CENTRE}" r="88" fill="url(#base)"/>'
        f'<circle cx="{CENTRE}" cy="{CENTRE}" r="88" fill="none" stroke="#fff3ad" '
        'stroke-width="3" opacity="0.55"/>',
    )


def mercury_svg() -> str:
    defs = radial("base", [(0, "#aba39c"), (0.6, "#8d857e"), (1, "#5f5851")])
    art = (
        '<circle cx="94" cy="88" r="19" fill="#6d655e" opacity="0.8"/>'
        '<circle cx="98" cy="92" r="15" fill="#847c74" opacity="0.45"/>'
        '<circle cx="164" cy="108" r="14" fill="#686059" opacity="0.75"/>'
        '<circle cx="110" cy="170" r="21" fill="#6a625b" opacity="0.7"/>'
        '<circle cx="175" cy="170" r="10" fill="#6f675f" opacity="0.7"/>'
        '<circle cx="58" cy="150" r="11" fill="#6f675f" opacity="0.55"/>'
    )
    return _sphere(defs, art)


def venus_svg() -> str:
    defs = radial("base", [(0, "#f8ecc4"), (0.6, "#dec78d"), (1, "#a98a4e")])
    art = (
        '<g fill="none" stroke="#fff6d4" stroke-linecap="round" opacity="0.62">'
        '<path d="M 16 92 Q 74 68 128 92 T 240 86" stroke-width="10"/>'
        '<path d="M 14 138 Q 72 116 128 140 T 242 132" stroke-width="9"/>'
        '<path d="M 20 182 Q 78 162 130 184 T 238 176" stroke-width="7"/>'
        "</g>"
    )
    return _sphere(defs, art)


def earth_svg() -> str:
    defs = radial("base", [(0, "#4b93d6"), (0.55, "#2f6fb0"), (1, "#173f6b")])
    art = (
        '<path d="M 44 84 Q 70 62 88 84 Q 96 104 80 118 Q 92 138 74 156 Q 58 168 50 146 '
        'Q 36 116 44 84 Z" fill="#4f9c5a"/>'
        '<path d="M 132 60 Q 160 50 176 68 Q 188 84 172 96 Q 158 104 148 92 Q 132 78 132 60 Z" '
        'fill="#5aa864"/>'
        '<path d="M 146 112 Q 178 100 194 122 Q 204 146 186 168 Q 170 188 152 172 '
        'Q 136 150 140 130 Z" fill="#4a9155"/>'
        '<path d="M 96 186 Q 118 176 132 188 Q 120 202 100 198 Z" fill="#4f9c5a"/>'
        '<path d="M 64 58 Q 96 44 124 56 Q 90 64 66 76 Z" fill="#eaf3fb" opacity="0.5"/>'
        '<path d="M 150 146 Q 182 138 202 152 Q 180 162 152 158 Z" fill="#eaf3fb" opacity="0.35"/>'
    )
    return _sphere(defs, art)


def mars_svg() -> str:
    defs = radial("base", [(0, "#dd7c4c"), (0.55, "#c0552c"), (1, "#7c3117")])
    art = (
        '<path d="M 84 96 Q 122 88 140 116 Q 154 140 136 166 Q 118 188 96 172 '
        'Q 78 150 84 120 Z" fill="#8f3a1c" opacity="0.6"/>'
        '<path d="M 158 84 Q 186 92 182 116 Q 176 136 156 130 Q 144 110 158 84 Z" '
        'fill="#8f3a1c" opacity="0.45"/>'
        '<ellipse cx="128" cy="18" rx="66" ry="30" fill="#f4ece4" opacity="0.88"/>'
    )
    return _sphere(defs, art)


def jupiter_svg() -> str:
    defs = radial("base", [(0, "#f2e2c6"), (0.55, "#ddc198"), (1, "#a9855a")])
    art = (
        '<rect x="20" y="46" width="216" height="15" fill="#c39a63"/>'
        '<rect x="20" y="72" width="216" height="10" fill="#ecd9b6"/>'
        '<rect x="20" y="90" width="216" height="17" fill="#b5804b"/>'
        '<rect x="20" y="118" width="216" height="12" fill="#f4e7cd"/>'
        '<rect x="20" y="138" width="216" height="17" fill="#c69b64"/>'
        '<rect x="20" y="166" width="216" height="13" fill="#a87544" opacity="0.85"/>'
        '<rect x="20" y="188" width="216" height="12" fill="#ecd9b6" opacity="0.8"/>'
        '<ellipse cx="158" cy="140" rx="27" ry="15" fill="#b34b34"/>'
        '<ellipse cx="158" cy="140" rx="27" ry="15" fill="none" stroke="#d98a6a" '
        'stroke-width="2" opacity="0.65"/>'
    )
    return _sphere(defs, art)


def saturn_svg() -> str:
    """A smaller globe with the ring passing behind and in front of it."""
    defs = radial("base", [(0, "#f7e8c2"), (0.55, "#e0c894"), (1, "#a98a55")])
    ring_defs = (
        '<ellipse cx="128" cy="128" rx="90" ry="20" fill="none" stroke="#2a2116" '
        'stroke-width="12" opacity="0.5"/>'
        '<ellipse cx="128" cy="128" rx="90" ry="20" fill="none" stroke="#dcc089" stroke-width="8"/>'
        '<ellipse cx="128" cy="128" rx="90" ry="20" fill="none" stroke="#fff0c8" '
        'stroke-width="2.4" opacity="0.6"/>'
    )
    art = (
        f'<g transform="rotate(-16 128 128)">{ring_defs}</g>'
        f'<circle cx="{CENTRE}" cy="{CENTRE}" r="76" fill="url(#base)"/>'
        '<g transform="rotate(-16 128 128)">'
        '<clipPath id="nearhalf"><rect x="0" y="128" width="256" height="128"/></clipPath>'
        f'<g clip-path="url(#nearhalf)">{ring_defs}</g>'
        "</g>"
    )
    return disc(defs, art)


def uranus_svg() -> str:
    defs = radial("base", [(0, "#d9f6f7"), (0.5, "#8fd3da"), (1, "#4d98a5")])
    art = (
        '<rect x="20" y="76" width="216" height="10" fill="#c2eef2" opacity="0.65"/>'
        '<rect x="20" y="112" width="216" height="7" fill="#6fb9c4" opacity="0.6"/>'
        '<rect x="20" y="146" width="216" height="10" fill="#b6e8ee" opacity="0.5"/>'
        '<rect x="20" y="180" width="216" height="8" fill="#6fb9c4" opacity="0.45"/>'
    )
    return _sphere(defs, art)


def neptune_svg() -> str:
    defs = radial("base", [(0, "#4b7ce8"), (0.5, "#2c56c9"), (1, "#14296b")])
    art = (
        '<rect x="20" y="78" width="216" height="9" fill="#5b8bef" opacity="0.5"/>'
        '<rect x="20" y="114" width="216" height="7" fill="#1c3c96" opacity="0.65"/>'
        '<rect x="20" y="150" width="216" height="9" fill="#4d7be2" opacity="0.45"/>'
        '<rect x="20" y="184" width="216" height="8" fill="#1c3c96" opacity="0.5"/>'
        '<ellipse cx="102" cy="138" rx="24" ry="13" fill="#152f7a"/>'
    )
    return _sphere(defs, art)


DESIGNS = {
    "sun": sun_svg,
    "mercury": mercury_svg,
    "venus": venus_svg,
    "earth": earth_svg,
    "mars": mars_svg,
    "jupiter": jupiter_svg,
    "saturn": saturn_svg,
    "uranus": uranus_svg,
    "neptune": neptune_svg,
}


# --- Rendering --------------------------------------------------------------


def render(svg: str) -> bytes:
    """Rasterise one SVG to PNG bytes at the sprite size."""
    return cairosvg.svg2png(
        bytestring=svg.encode("utf-8"), output_width=SIZE, output_height=SIZE
    )


def sprites() -> dict[str, bytes]:
    """Every sprite, keyed by its resource file stem."""
    images = {RING_SPRITE: render(ring_svg())}
    for body_id in ORDER:
        images[disc_sprite(body_id)] = render(DESIGNS[body_id]())
    return images


# --- Unity import settings --------------------------------------------------

META_NAMESPACE = "timetoexplore/planet-icons/"

SPRITE_META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 256
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 256
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def meta_guid(stem: str) -> str:
    """A stable Unity GUID for a generated asset, so re-running keeps references."""
    import hashlib

    return hashlib.md5((META_NAMESPACE + stem).encode("utf-8")).hexdigest()


def _pixels(data: bytes) -> bytes:
    with Image.open(io.BytesIO(data)) as image:
        return image.convert("RGBA").tobytes()


def _png_size(data: bytes) -> tuple[int, int]:
    if data[:8] != b"\x89PNG\r\n\x1a\n" or data[12:16] != b"IHDR":
        raise ValueError("not a PNG")
    return struct.unpack(">II", data[16:24])


def check(out_dir: str) -> list[str]:
    """Compare a fresh render with the committed sprites; return the problems."""
    problems: list[str] = []
    expected = sprites()

    for stem, data in expected.items():
        path = os.path.join(out_dir, stem + ".png")
        if not os.path.exists(path):
            problems.append(f"missing {path}")
            continue
        with open(path, "rb") as handle:
            committed = handle.read()
        if _png_size(committed) != (SIZE, SIZE):
            problems.append(f"{path}: {_png_size(committed)} is not {SIZE}x{SIZE}")
            continue
        if _pixels(committed) != _pixels(data):
            problems.append(f"{path}: pixels differ from a fresh render")

    for name in sorted(os.listdir(out_dir)) if os.path.isdir(out_dir) else []:
        stem, extension = os.path.splitext(name)
        if extension == ".png" and stem.startswith("planet_") and stem not in expected:
            problems.append(f"unexpected sprite {os.path.join(out_dir, name)}")

    for stem in expected:
        meta = os.path.join(out_dir, stem + ".png.meta")
        try:
            with open(meta, encoding="utf-8") as handle:
                text = handle.read()
        except OSError:
            problems.append(f"missing {meta}")
            continue
        if f"guid: {meta_guid(stem)}" not in text:
            problems.append(f"{meta}: GUID is not the one the generator emits")

    return problems


def contact_sheet(images: dict[str, bytes]) -> Image.Image:
    """A preview: full size on two rows, then 48 px and 24 px for legibility."""
    columns = 5
    cell = SIZE + 16
    sheet = Image.new("RGBA", (columns * cell + 16, 2 * (cell + 22) + 120), (8, 12, 20, 255))
    for index, body_id in enumerate(ORDER):
        with Image.open(io.BytesIO(images[disc_sprite(body_id)])) as disc_image:
            icon = disc_image.convert("RGBA")
        with Image.open(io.BytesIO(images[RING_SPRITE])) as ring_image:
            icon.alpha_composite(ring_image.convert("RGBA"))
        x = 16 + (index % columns) * cell
        y = 16 + (index // columns) * (cell + 22)
        sheet.alpha_composite(icon, (x, y))

    from PIL import ImageDraw, ImageFont

    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("/System/Library/Fonts/Helvetica.ttc", 18)
    except OSError:
        font = ImageFont.load_default()

    for index, body_id in enumerate(ORDER):
        x = 16 + (index % columns) * cell
        y = 16 + (index // columns) * (cell + 22)
        draw.text((x + 4, y + SIZE + 2), LABELS[body_id], font=font, fill=(214, 204, 180, 255))

    small = Image.new("RGBA", (16 + len(ORDER) * 96, 96), (8, 12, 20, 255))
    for index, body_id in enumerate(ORDER):
        with Image.open(io.BytesIO(images[disc_sprite(body_id)])) as disc_image:
            icon = disc_image.convert("RGBA")
        with Image.open(io.BytesIO(images[RING_SPRITE])) as ring_image:
            icon.alpha_composite(ring_image.convert("RGBA"))
        x = 16 + index * 96
        small.alpha_composite(icon.resize((48, 48), Image.LANCZOS), (x, 8))
        small.alpha_composite(icon.resize((24, 24), Image.LANCZOS), (x + 58, 20))

    sheet.alpha_composite(small, (0, sheet.height - 96))
    return sheet


def catalogue_ids(path: str) -> list[str]:
    """The star and planet ids in a catalogue, in file order."""
    import json

    with open(path, encoding="utf-8") as handle:
        data = json.load(handle)
    return [b["id"] for b in data["bodies"] if b.get("kind") in ("star", "planet")]


def main(argv=None) -> int:
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument(
        "--out",
        default=os.path.join(root, "TimeToExplore", "Assets", "Resources", "Icons"),
        help="output directory for the PNG sprites",
    )
    parser.add_argument("--check", action="store_true", help="compare and report, write nothing")
    parser.add_argument("--svg", metavar="DIR", help="also write the composed SVGs here")
    parser.add_argument("--sheet", metavar="PNG", help="write a preview contact sheet")
    args = parser.parse_args(argv)

    images = sprites()

    if args.check:
        problems = check(args.out)
        if problems:
            for problem in problems:
                print(problem, file=sys.stderr)
            return 1
        print(f"{len(images)} sprites match the committed copies in {args.out}")
        return 0

    if args.svg:
        os.makedirs(args.svg, exist_ok=True)
        documents = {RING_SPRITE: ring_svg()}
        for body_id in ORDER:
            documents[disc_sprite(body_id)] = DESIGNS[body_id]()
        for stem, document in documents.items():
            with open(os.path.join(args.svg, stem + ".svg"), "w", encoding="utf-8") as handle:
                handle.write(document)

    os.makedirs(args.out, exist_ok=True)
    for stem, data in images.items():
        with open(os.path.join(args.out, stem + ".png"), "wb") as handle:
            handle.write(data)
        with open(os.path.join(args.out, stem + ".png.meta"), "w", encoding="utf-8") as handle:
            handle.write(SPRITE_META.format(guid=meta_guid(stem)))

    folder_meta_path = os.path.join(os.path.dirname(os.path.abspath(args.out)),
                                    os.path.basename(os.path.abspath(args.out)) + ".meta")
    with open(folder_meta_path, "w", encoding="utf-8") as handle:
        handle.write(FOLDER_META.format(guid=meta_guid("folder")))

    if args.sheet:
        contact_sheet(images).save(args.sheet)

    print(f"wrote {len(images)} sprites to {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
