#!/usr/bin/env python3
"""Generate the planet icon sprites for the HUD marker badges.

Each icon is a polished brass ring around a small, stylised portrait of its
body. The portrait is not hand-drawn: it is a lit sphere rendered from the same
2048x1024 albedo map the game uses at close range, then flattened with a gentle
posterise, a saturation lift, and a soft limb. So an icon looks like the planet
the player can fly to, not a cartoon of it.

The ring is one shared sprite, so it cannot drift from icon to icon. It is a
procedural metal: a conic sheen from two reflections, a round torus
cross-section, and machined bevels at both edges.

Usage:
    python3 tools/generate_planet_icons.py
    python3 tools/generate_planet_icons.py --check      # compare, write nothing
    python3 tools/generate_planet_icons.py --sheet out/icons.png

Requires numpy and Pillow, both already in the tools virtualenv. The sprites
are 256 px squares; the HUD draws them at 36 px, so the texture has room for a
4K canvas and mipmaps.

The committed PNGs are imported as Single sprites by the `.meta` files beside
them. Do not move or rename one without moving its meta, or the sprite loads as
a plain texture and the HUD logs a missing icon.
"""

from __future__ import annotations

import argparse
import hashlib
import io
import json
import os
import struct
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

# --- Geometry ---------------------------------------------------------------

SIZE = 256
CENTRE = 128.0

# Supersampling. The ring is thin and the limb is soft, so the sprite is drawn
# at 4x and box-filtered down; that is what keeps the brass edges clean.
SUPERSAMPLE = 4

RING_RADIUS = 112.5
RING_WIDTH = 9.5

DISC_RADIUS = 96.0
ART_RADIUS = 93.0

# The order the suite is presented in. The ids match `solar_system.json`;
# `test_generate_planet_icons` fails if a catalogued star or planet has no
# design here.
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

# The maps live with the game's other body textures; the icon reuses them
# rather than carrying a second copy of the art.
MAP_DIRECTORY = os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
    "TimeToExplore",
    "Assets",
    "Resources",
    "Planets",
)


class Design:
    """One body's portrait: which face of the map to show, and how to grade it.

    ``longitude`` and ``latitude`` pick the hemisphere, so an icon shows a
    recognisable feature — Earth's Africa, Mars's Valles Marineris, Jupiter's
    red spot — instead of an arbitrary slice.
    """

    def __init__(self, albedo: str, longitude: float, latitude: float,
                 tilt: float = 0.0, atmosphere=None, saturation: float = 1.1,
                 brightness: float = 1.0, globe_radius: float = ART_RADIUS):
        self.albedo = albedo
        self.longitude = longitude
        self.latitude = latitude
        self.tilt = tilt
        self.atmosphere = atmosphere
        self.saturation = saturation
        self.brightness = brightness
        self.globe_radius = globe_radius


DESIGNS = {
    "mercury": Design("mercury_albedo.jpg", 20, -8, 0, None, 1.05, 1.12),
    "venus": Design("venus_albedo.jpg", 40, 0, 4, (0.98, 0.90, 0.66), 0.70, 1.32),
    "earth": Design("earth_albedo.jpg", 10, 12, 15, (0.35, 0.56, 1.0), 1.18, 1.02),
    "mars": Design("mars_albedo.jpg", 300, 8, 12, (0.85, 0.52, 0.34), 1.10, 1.04),
    "jupiter": Design("jupiter_albedo.jpg", 310, -20, 0, (0.90, 0.82, 0.68), 1.15, 1.05),
    "saturn": Design("saturn_albedo.jpg", 120, 5, 0, (0.90, 0.84, 0.70), 1.25, 0.94,
                     globe_radius=46.0),
    "uranus": Design("uranus_albedo.jpg", 90, 0, 0, (0.55, 0.85, 0.90), 1.35, 1.02),
    "neptune": Design("neptune_albedo.jpg", 90, -5, 0, (0.40, 0.60, 1.00), 1.35, 1.06),
}

# The Sun is not a lit sphere: it is its own light.
SUN_CORE = (1.00, 0.98, 0.86)
SUN_MID = (1.00, 0.84, 0.37)
SUN_EDGE = (1.00, 0.62, 0.11)
SUN_RIM = (0.89, 0.44, 0.10)

LIGHT = np.array([-0.42, 0.30, 0.86], dtype=np.float64)
LIGHT /= np.linalg.norm(LIGHT)

AMBIENT = 0.26
POSTERISE_LEVELS = 14


def disc_sprite(body_id: str) -> str:
    """The resource file stem for one body's disc."""
    return f"planet_{body_id}"


# --- Small helpers ----------------------------------------------------------


def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def mix(a, b, t):
    return a * (1.0 - t) + b * t


def sample_bilinear(tex: np.ndarray, u: np.ndarray, v: np.ndarray) -> np.ndarray:
    """Sample an equirectangular map, wrapping in longitude and clamping in latitude."""
    height, width = tex.shape[:2]
    x = u * width - 0.5
    y = np.clip(v, 0.0, 1.0) * (height - 1)
    x0 = np.floor(x).astype(np.int64)
    y0 = np.floor(y).astype(np.int64)
    fx = (x - x0)[..., None]
    fy = (y - y0)[..., None]
    x0 %= width
    x1 = (x0 + 1) % width
    y0 = np.clip(y0, 0, height - 1)
    y1 = np.clip(y0 + 1, 0, height - 1)
    top = mix(tex[y0, x0], tex[y0, x1], fx)
    bottom = mix(tex[y1, x0], tex[y1, x1], fx)
    return mix(top, bottom, fy)


def gradient_disc(size: int, radius: float, stops) -> np.ndarray:
    """A filled circle with a radial colour ramp, as float RGB over a mask."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float64)
    rr = np.hypot(xx + 0.5 - size / 2.0, yy + 0.5 - size / 2.0) / radius
    rgb = np.zeros((size, size, 3), dtype=np.float64)
    for i in range(len(stops) - 1):
        a, ca = stops[i]
        b, cb = stops[i + 1]
        band = (rr >= a) & (rr < b)
        t = np.clip((rr[band] - a) / (b - a), 0, 1)[:, None]
        rgb[band] = np.array(ca) * (1 - t) + np.array(cb) * t
    rgb[rr >= 1.0] = np.array(stops[-1][1])
    return rgb


# --- The portrait -----------------------------------------------------------


def render_globe(design: Design, size: int, radius: float):
    """Render one lit sphere and return RGB plus the inside-the-disc mask."""
    tex = np.asarray(
        Image.open(os.path.join(MAP_DIRECTORY, design.albedo)).convert("RGB"),
        dtype=np.float64) / 255.0

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float64)
    px = (xx + 0.5 - size / 2.0) / radius
    py = (size / 2.0 - yy - 0.5) / radius
    r2 = px * px + py * py
    inside = r2 <= 1.0
    nz = np.sqrt(np.clip(1.0 - r2, 0.0, 1.0))
    n = np.stack([px, py, nz], axis=-1)

    lam = np.radians(design.longitude)
    phi = np.radians(design.latitude)
    tilt = np.radians(design.tilt)
    ry = np.array([[np.cos(lam), 0, np.sin(lam)], [0, 1, 0],
                   [-np.sin(lam), 0, np.cos(lam)]])
    rx = np.array([[1, 0, 0], [0, np.cos(phi), -np.sin(phi)],
                   [0, np.sin(phi), np.cos(phi)]])
    rz = np.array([[np.cos(tilt), -np.sin(tilt), 0],
                   [np.sin(tilt), np.cos(tilt), 0], [0, 0, 1]])
    p = n @ (rz @ rx @ ry).T

    lat = np.arcsin(np.clip(p[..., 1], -1, 1))
    lon = np.arctan2(p[..., 0], p[..., 2])
    u = (lon / (2 * np.pi) + 0.5) % 1.0
    v = 0.5 - lat / np.pi
    albedo = sample_bilinear(tex, u, v)

    ndl = np.clip(n @ LIGHT, 0, 1)
    shade = (AMBIENT + (1.0 - AMBIENT) * ndl) * (0.84 + 0.16 * nz)
    rgb = albedo * shade[..., None]

    if design.atmosphere is not None:
        rim = np.clip((np.sqrt(np.clip(r2, 0, 1)) - 0.80) / 0.20, 0, 1) ** 2
        sun = np.clip(ndl * 1.5, 0, 1)
        rgb = rgb + np.array(design.atmosphere) * (rim * sun)[..., None] * 0.55

    rgb = np.clip(rgb * design.brightness, 0, 1)

    # Grade: saturation, a gentle posterise for the stylised read, and a
    # contrast lift that keeps the limb from going muddy.
    grey = rgb.mean(axis=-1, keepdims=True)
    rgb = np.clip(grey + (rgb - grey) * design.saturation, 0, 1)
    rgb = np.clip((rgb - 0.5) * 1.06 + 0.5, 0, 1)
    q = np.round(rgb * POSTERISE_LEVELS) / POSTERISE_LEVELS
    rgb = np.clip(0.5 * rgb + 0.5 * q, 0, 1)

    return rgb, inside, r2 * (radius / (size / 2.0)) ** 2


def render_sun(size: int) -> np.ndarray:
    radius = 90.0 / CENTRE * (size / 2.0)
    return gradient_disc(size, radius, [
        (0.00, SUN_CORE),
        (0.55, SUN_MID),
        (0.85, SUN_EDGE),
        (1.00, SUN_RIM),
    ])


# --- The ring ---------------------------------------------------------------


def brass_colour(theta: np.ndarray) -> np.ndarray:
    """Polished brass as a function of the angle round the ring.

    Two reflections: a broad warm one from the upper left and a hot specular
    from almost straight above it, with a dim bounce low on the right. The
    result is bright yellow-white at the highlight and a deep, saturated
    bronze opposite, which is what tells the eye it is metal.
    """
    wide = np.clip(np.cos(theta - np.radians(220)), 0, None) ** 2.0
    hot = np.clip(np.cos(theta - np.radians(255)), 0, None) ** 26
    bounce = np.clip(np.cos(theta - np.radians(60)), 0, None) ** 6
    body = 0.52 + 0.52 * wide + 0.26 * bounce
    rgb = np.stack([body * 0.88, body * 0.70, body * 0.32], axis=-1)
    rgb = rgb + hot[..., None] * np.array([0.55, 0.50, 0.30])
    return np.clip(rgb, 0, 1)


def render_ring(size: int) -> np.ndarray:
    """The shared brass torus as premultiplied RGBA at the supersampled size."""
    scale = size / SIZE
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float64)
    dx = (xx + 0.5 - size / 2.0) / scale
    dy = (yy + 0.5 - size / 2.0) / scale
    r = np.hypot(dx, dy)
    theta = np.arctan2(dy, dx)

    inner = RING_RADIUS - RING_WIDTH / 2.0
    outer = RING_RADIUS + RING_WIDTH / 2.0
    t = np.clip((r - inner) / (outer - inner), 0.0, 1.0)

    # A round torus cross-section: the middle of the band faces the viewer, so
    # it carries the reflection; the edges turn away and darken.
    height = np.sin(np.pi * t)
    albedo = brass_colour(theta)
    lit = 0.66 + 0.34 * height
    # A narrow specular line where the rounded surface faces the light.
    spec = np.exp(-((t - 0.30) / 0.09) ** 2) * (0.30 + 0.35 * np.clip(
        np.cos(theta - np.radians(245)), 0, 1) ** 8)
    rgb = np.clip(albedo * lit[..., None] + spec[..., None] * np.array([1.0, 0.95, 0.78]),
                  0, 1)

    # Machined edges: a dark line at each rim, and a catch just inside them.
    edge = 0.55 + 0.45 * smoothstep(0.0, 0.05, t) * smoothstep(1.0, 0.95, t)
    rgb *= edge[..., None]
    rim_catch = (np.exp(-((t - 0.07) / 0.03) ** 2) +
                 np.exp(-((t - 0.93) / 0.03) ** 2) * 0.6)
    rgb = np.clip(rgb + rim_catch[..., None] * albedo * 0.35, 0, 1)

    alpha = (smoothstep(inner - 0.9, inner + 0.2, r) * smoothstep(outer + 0.9, outer - 0.2, r))

    # A soft shadow just outside the torus grounds it on the dark backing
    # without drawing a hard outline.
    shadow = 0.30 * np.exp(-((r - outer - 1.2) / 2.2) ** 2) * (r > outer)
    shadow = np.where(r > outer, shadow, 0.0)
    rgba = np.dstack([rgb * alpha[..., None], alpha + shadow])
    return rgba


# --- Composition ------------------------------------------------------------


def render_disc(body_id: str, size: int) -> np.ndarray:
    """Backing, portrait, shade, and hairline: everything inside the ring."""
    scale = size / SIZE
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float64)
    dx = (xx + 0.5 - size / 2.0) / scale
    dy = (yy + 0.5 - size / 2.0) / scale
    r = np.hypot(dx, dy)
    alpha_disc = smoothstep(DISC_RADIUS + 0.6, DISC_RADIUS - 0.6, r)

    # The backing: a shallow well so the planet sits in shadow.
    backing = gradient_disc(size, DISC_RADIUS * scale, [
        (0.00, (0.078, 0.102, 0.141)),
        (0.75, (0.035, 0.045, 0.063)),
        (1.00, (0.016, 0.020, 0.031)),
    ])
    rgb = backing

    if body_id == "sun":
        globe = render_sun(size)
        mask = r <= 90.0
        rgb = np.where(mask[..., None], globe, rgb)
    else:
        design = DESIGNS[body_id]
        radius = design.globe_radius / CENTRE * (size / 2.0)
        globe, inside, _ = render_globe(design, size, radius)
        mask = inside & (r <= design.globe_radius + 0.6)
        rgb = np.where(mask[..., None], globe, rgb)

    # Shade the limb of the disc itself, then lay Saturn's ring on top of the
    # shade so the ring is not dimmed as if it were part of the globe.
    limb = smoothstep(ART_RADIUS * 0.55, ART_RADIUS, r)
    rgb = rgb * (1.0 - 0.22 * limb)[..., None]

    if body_id == "saturn":
        rgb = render_saturn_ring(rgb, dx, dy)

    hairline = np.exp(-((r - (DISC_RADIUS - 1.4)) / 0.9) ** 2) * 0.55
    rgb = np.clip(rgb + hairline[..., None] * np.array([0.85, 0.70, 0.35]), 0, 1)

    rgba = np.dstack([rgb * alpha_disc[..., None], alpha_disc])
    return rgba


# Saturn's ring plane. The globe is drawn small so the ring has room: its
# outer edge stops short of the disc's hairline, and its inner edge sits a
# little outside the globe, as the real C ring's inner edge does.
SATURN_RING_INNER = 52.0
SATURN_RING_OUTER = 90.0
# The plane is opened about 20 degrees to the line of sight; that is the angle
# whose sine flattens the circle into an ellipse. The tilt is a separate
# rotation of the major axis in the image.
SATURN_RING_OPENING = np.radians(20.0)
SATURN_RING_FLATTEN = np.sin(SATURN_RING_OPENING)
SATURN_RING_TILT = np.radians(-16.0)


def ring_slab(u: np.ndarray, low: float, high: float, feather: float = 0.015):
    """A soft-edged slab of the ring plane between two normalised radii."""
    return smoothstep(low - feather, low + feather, u) * smoothstep(
        high + feather, high - feather, u)


def saturn_ring_density(u: np.ndarray) -> np.ndarray:
    """How thick the ring is at a normalised radius `u`.

    `u` runs from 0 at the inner edge to 1 at the outer. The profile is the
    three rings a 36 px icon can carry: a faint C ring, the wide bright B
    ring, the Cassini division, and the A ring with the thin Encke gap near
    its outer edge. The gaps go to zero, so a downsample keeps a dip instead
    of blurring the bands into one pale plate.
    """
    c = 0.34 * ring_slab(u, 0.00, 0.22)
    b = 1.00 * ring_slab(u, 0.22, 0.50)
    a = 0.94 * ring_slab(u, 0.74, 0.97)
    a = a * (1.0 - 0.75 * ring_slab(u, 0.855, 0.885, 0.006))
    return np.clip(c + b + a, 0.0, 1.0)


def render_saturn_ring(rgb: np.ndarray, dx: np.ndarray, dy: np.ndarray) -> np.ndarray:
    """Saturn's rings as a flat sheet of concentric bands.

    The plane is foreshortened into an ellipse; the far half passes behind the
    globe, so only the part beyond the limb shows, and the near half lies
    across the globe. The bands are a radial density profile, not a shaded
    cross-section: a rounded tube reads as a wire hoop at HUD size, while a
    flat sheet cut by the Cassini division reads as a ring system.
    """
    cos_t = np.cos(SATURN_RING_TILT)
    sin_t = np.sin(SATURN_RING_TILT)
    px = dx * cos_t + dy * sin_t
    py = -dx * sin_t + dy * cos_t

    e = np.hypot(px, py / SATURN_RING_FLATTEN) / SATURN_RING_OUTER
    inner = SATURN_RING_INNER / SATURN_RING_OUTER
    u = np.clip((e - inner) / (1.0 - inner), 0.0, 1.0)
    annulus = smoothstep(inner - 0.01, inner + 0.002, e) * smoothstep(
        1.0, 1.0 - 0.02, e)
    density = saturn_ring_density(u) * annulus

    # The C ring is grey and dim, the B ring icy and bright, the A ring a
    # little duller. Fine ringlets give the sprite texture; at 36 px they
    # average out.
    tone = 0.55 + 0.45 * ring_slab(u, 0.20, 1.0)
    tone = tone * (1.0 - 0.05 * ring_slab(u, 0.66, 1.0))
    ringlets = 1.0 + 0.05 * np.sin(u * 44.0)
    ice = np.array([0.94, 0.92, 0.84])
    colour = ice * (tone * ringlets)[..., None]

    # The far half is a touch dimmer, which separates the two sides without
    # pretending the ring changes colour.
    near = py >= 0
    colour = colour * np.where(near, 1.0, 0.86)[..., None]

    # The ring is part of the disc sprite, so it must stay inside the dark well
    # and must never reach the shared ring's band.
    inside_disc = smoothstep(DISC_RADIUS + 0.5, DISC_RADIUS - 2.0, np.hypot(dx, dy))
    in_globe = np.hypot(dx, dy) <= DESIGNS["saturn"].globe_radius
    hidden = np.where(near, 0.0, 1.0) * in_globe

    # Density is both brightness over the dark backing and transparency over
    # the globe, so the thin C ring lets the planet show through.
    alpha = (density * inside_disc * (1.0 - hidden))[..., None]
    return rgb * (1.0 - alpha) + colour * alpha


def _downsample(rgba: np.ndarray) -> np.ndarray:
    """Box-filter the supersampled icon, in premultiplied alpha.

    Resampling straight alpha bleeds the colour of transparent texels into the
    edge; premultiplying first keeps the rim clean. The result is stored
    straight again, with transparent texels blacked out so a mip level cannot
    pick up colour that nothing draws.
    """
    alpha = np.clip(rgba[..., 3:4], 0.0, 1.0)
    premultiplied = np.dstack([np.clip(rgba[..., :3], 0, 1) * alpha, alpha])
    image = Image.fromarray((premultiplied * 255).astype(np.uint8), "RGBA")
    small = np.asarray(image.resize((SIZE, SIZE), Image.LANCZOS)).astype(np.float64) / 255.0
    out_alpha = np.clip(small[..., 3:4], 0.0, 1.0)
    # Below about one part in 255 the unpremultiply is unstable, and the
    # texel is invisible anyway; store it black.
    visible = out_alpha > 2.0 / 255.0
    rgb = np.where(visible, small[..., :3] / np.maximum(out_alpha, 1e-6), 0.0)
    return (np.dstack([np.clip(rgb, 0, 1), out_alpha]) * 255).astype(np.uint8)


def render_disc_icon(body_id: str) -> np.ndarray:
    """The disc sprite on its own: the ring is a separate, shared asset."""
    return _downsample(render_disc(body_id, SIZE * SUPERSAMPLE))


def render_ring_icon() -> np.ndarray:
    return _downsample(render_ring(SIZE * SUPERSAMPLE))


def sprite_png(rgba: np.ndarray) -> bytes:
    buffer = io.BytesIO()
    Image.fromarray(rgba, "RGBA").save(buffer, format="PNG", optimize=True)
    return buffer.getvalue()


def sprites() -> dict[str, bytes]:
    """Every sprite, keyed by its resource file stem."""
    images = {RING_SPRITE: sprite_png(render_ring_icon())}
    for body_id in ORDER:
        images[disc_sprite(body_id)] = sprite_png(render_disc_icon(body_id))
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
    return hashlib.md5((META_NAMESPACE + stem).encode("utf-8")).hexdigest()


def write_meta(path: str, guid: str, template: str, marker: str) -> bool:
    """Write a meta file unless a sound one with the right GUID is already there.

    Unity rewrites these files on import and adds tables and importer fields
    the template does not carry, so an existing correct meta is left exactly as
    Unity left it. A meta is only kept when it carries the right GUID *and* the
    marker this template always writes: a truncated or wrong-importer file that
    happens to still hold the GUID is repaired instead of trusted.
    """
    try:
        with open(path, encoding="utf-8") as handle:
            text = handle.read()
            if f"guid: {guid}" in text and marker in text:
                return False
    except FileNotFoundError:
        pass
    with open(path, "w", encoding="utf-8") as handle:
        handle.write(template.format(guid=guid))
    return True


# --- Verification and output ------------------------------------------------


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
    with open(path, encoding="utf-8") as handle:
        data = json.load(handle)
    return [b["id"] for b in data["bodies"] if b.get("kind") in ("star", "planet")]


def main(argv=None) -> int:
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument(
        "--out",
        default=os.path.join(root, "TimeToExplore", "Assets", "Resources", "Icons"),
        help="output directory for the PNG sprites",
    )
    parser.add_argument("--check", action="store_true",
                        help="compare and report, write nothing")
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

    os.makedirs(args.out, exist_ok=True)
    for stem, data in images.items():
        with open(os.path.join(args.out, stem + ".png"), "wb") as handle:
            handle.write(data)
        write_meta(os.path.join(args.out, stem + ".png.meta"), meta_guid(stem),
                   SPRITE_META, "TextureImporter:")

    folder_meta_path = os.path.join(os.path.dirname(os.path.abspath(args.out)),
                                    os.path.basename(os.path.abspath(args.out)) + ".meta")
    write_meta(folder_meta_path, meta_guid("folder"), FOLDER_META, "folderAsset: yes")

    if args.sheet:
        contact_sheet(images).save(args.sheet)

    print(f"wrote {len(images)} sprites to {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
