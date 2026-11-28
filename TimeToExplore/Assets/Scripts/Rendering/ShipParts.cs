using System.Collections.Generic;
using UnityEngine;

namespace TimeToExplore.Rendering
{
    /// <summary>
    /// Procedural meshes for the ship's modular parts: a triangle truss girder,
    /// a cargo crate, a spherical tank, and a drive cone with its housing. Every
    /// part is built in metres with its long axis along local +Z. The truss,
    /// crate, and tank are centred; the drive's origin is at the throat, so it
    /// spans −1.75 m to +3.0 m.
    ///
    /// The parts are deliberately cheap geometry: flat panels, cylinders, and
    /// one smooth sphere. They are the first pass at the ship-and-story direction
    /// (cheap triangle-girder truss, standard cargo, torch drive), not final art.
    /// </summary>
    public static class ShipParts
    {
        /// <summary>Truss length along +Z, in metres.</summary>
        public const float TrussLength = 4f;

        /// <summary>Radius of the triangle the three longerons sit on.</summary>
        public const float TrussSectionRadius = 0.45f;

        /// <summary>Number of bays between end rings.</summary>
        public const int TrussBays = 4;

        /// <summary>Radius of a longeron or brace, in metres.</summary>
        public const float TrussMemberRadius = 0.035f;

        /// <summary>Crate width along X, in metres.</summary>
        public const float CrateWidth = 2f;

        /// <summary>Crate height along Y, in metres.</summary>
        public const float CrateHeight = 2f;

        /// <summary>Crate length along Z, in metres.</summary>
        public const float CrateLength = 4f;

        /// <summary>Tank sphere radius, in metres.</summary>
        public const float TankRadius = 1.2f;

        /// <summary>Radius of the equatorial clamp band, as a multiple of the sphere.</summary>
        public const float TankBandRadius = 1.04f;

        /// <summary>Half-height of the equatorial clamp band, in metres.</summary>
        public const float TankBandHalfHeight = 0.055f;

        /// <summary>Drive extent along +Z, from the rear plate to the bell rim.</summary>
        public const float DriveLength = 4.75f;

        /// <summary>Radius of the drive housing shell, in metres.</summary>
        public const float DriveHousingRadius = 0.85f;

        /// <summary>Metres of surface that one tile of the hull texture covers.</summary>
        public const float TextureMetresPerTile = 2f;

        /// <summary>
        /// A triangular-section girder: three longerons, a ring of struts at
        /// every node, and one alternating diagonal per side per bay.
        /// </summary>
        public static Mesh BuildTrussGirder()
        {
            var builder = new Builder();
            float half = TrussLength * 0.5f;
            float nodeStep = TrussLength / TrussBays;

            Vector3 SectionPoint(int corner, float z)
            {
                float angle = Mathf.PI * 0.5f + corner * 2f * Mathf.PI / 3f;
                return new Vector3(
                    Mathf.Cos(angle) * TrussSectionRadius,
                    Mathf.Sin(angle) * TrussSectionRadius,
                    z);
            }

            // Three longerons from end to end, capped so the tube mouths are
            // closed where they are not buried in a node.
            for (int corner = 0; corner < 3; corner++)
            {
                builder.AddCylinder(SectionPoint(corner, -half),
                    SectionPoint(corner, half),
                    TrussMemberRadius, TrussMemberRadius, 8, true, true);
            }

            for (int bay = 0; bay <= TrussBays; bay++)
            {
                float z = -half + bay * nodeStep;

                // The end ring at each node: three struts joining the longerons.
                for (int corner = 0; corner < 3; corner++)
                {
                    int next = (corner + 1) % 3;
                    builder.AddBeam(SectionPoint(corner, z),
                        SectionPoint(next, z), TrussMemberRadius, 8);
                }

                if (bay == TrussBays) break;

                // One diagonal per side, alternating direction per bay so the
                // girder reads as braced rather than as a ladder.
                float nextZ = z + nodeStep;
                for (int corner = 0; corner < 3; corner++)
                {
                    int next = (corner + 1) % 3;
                    bool forward = (bay + corner) % 2 == 0;
                    Vector3 from = forward
                        ? SectionPoint(corner, z)
                        : SectionPoint(next, z);
                    Vector3 to = forward
                        ? SectionPoint(next, nextZ)
                        : SectionPoint(corner, nextZ);
                    builder.AddBeam(from, to, TrussMemberRadius, 8);
                }
            }

            return builder.Build("Ship Truss Girder");
        }

        /// <summary>
        /// A 2 m × 2 m × 4 m cargo crate: an inset panel box inside a twelve-edge
        /// frame, with two rib bands so the faces read as cargo rather than as a
        /// featureless cube.
        /// </summary>
        public static Mesh BuildCargoCrate()
        {
            var builder = new Builder();
            const float frame = 0.12f;
            const float panelInset = frame * 0.5f;
            float hx = CrateWidth * 0.5f;
            float hy = CrateHeight * 0.5f;
            float hz = CrateLength * 0.5f;

            builder.AddBox(Vector3.zero, new Vector3(
                CrateWidth - frame, CrateHeight - frame, CrateLength - frame));

            // Twelve frame edges: four along each axis.
            float ex = hx - panelInset;
            float ey = hy - panelInset;
            float ez = hz - panelInset;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    builder.AddBox(new Vector3(sx * ex, sy * ey, 0f),
                        new Vector3(frame, frame, CrateLength));
                }
            }

            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    builder.AddBox(new Vector3(0f, sy * ey, sz * ez),
                        new Vector3(CrateWidth, frame, frame));
                }
            }

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    builder.AddBox(new Vector3(sx * ex, 0f, sz * ez),
                        new Vector3(frame, CrateHeight, frame));
                }
            }

            // Two rib bands around the middle of the crate.
            const float rib = 0.09f;
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float z = sz * 0.7f;
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    builder.AddBox(new Vector3(0f, sy * ey, z),
                        new Vector3(CrateWidth, rib, rib));
                }

                for (int sx = -1; sx <= 1; sx += 2)
                {
                    builder.AddBox(new Vector3(sx * ex, 0f, z),
                        new Vector3(rib, CrateHeight, rib));
                }
            }

            // Doors on the +Z end: two inset leaves with a centre seam and a
            // lock bar, so the crate reads as cargo from its handling end.
            float doorZ = hz - 0.045f;
            const float leafWidth = 0.80f;
            const float leafHeight = 1.70f;
            const float leafThickness = 0.06f;
            builder.AddBox(new Vector3(-0.44f, 0f, doorZ),
                new Vector3(leafWidth, leafHeight, leafThickness));
            builder.AddBox(new Vector3(0.44f, 0f, doorZ),
                new Vector3(leafWidth, leafHeight, leafThickness));
            builder.AddBox(new Vector3(0f, 0f, doorZ + 0.01f),
                new Vector3(0.05f, leafHeight, leafThickness));
            foreach (float x in new[] { -0.20f, 0.20f })
            {
                builder.AddBox(new Vector3(x, 0.30f, doorZ + 0.02f),
                    new Vector3(0.10f, 0.05f, 0.04f));
            }

            return builder.Build("Ship Cargo Crate");
        }

        /// <summary>
        /// A spherical pressure tank with an equatorial band and a boss at each
        /// pole, for carrying gas or liquid. The collars stick out along +Z and
        /// -Z, so the bounds along Z are slightly longer than the diameter.
        /// </summary>
        public static Mesh BuildSphericalTank()
        {
            var builder = new Builder();
            const float segments = 28f;
            const float rings = 18f;

            builder.AddSphere(Vector3.zero, TankRadius, (int)segments, (int)rings);

            // Equatorial clamp band.
            builder.AddCylinder(
                new Vector3(0f, 0f, -TankBandHalfHeight),
                new Vector3(0f, 0f, TankBandHalfHeight),
                TankRadius * TankBandRadius, TankRadius * TankBandRadius,
                (int)segments, true, true);

            // Polar bosses.
            builder.AddCylinder(
                new Vector3(0f, 0f, TankRadius * 0.88f),
                new Vector3(0f, 0f, TankRadius * 1.10f),
                TankRadius * 0.30f, TankRadius * 0.30f, 16, true, true);
            builder.AddCylinder(
                new Vector3(0f, 0f, -TankRadius * 0.88f),
                new Vector3(0f, 0f, -TankRadius * 1.10f),
                TankRadius * 0.30f, TankRadius * 0.30f, 16, true, true);

            return builder.Build("Ship Spherical Tank");
        }

        /// <summary>
        /// The drive's housing: a capped cylinder with rib rings, four external
        /// rails, a rear plate, and the throat that feeds the bell.
        /// </summary>
        public static Mesh BuildDriveHousing()
        {
            var builder = new Builder();
            const int sides = 24;
            const float back = -1.6f;
            const float front = 0.55f;

            builder.AddCylinder(new Vector3(0f, 0f, back),
                new Vector3(0f, 0f, front),
                DriveHousingRadius, DriveHousingRadius, sides, true, true);

            // Rear plate.
            builder.AddCylinder(new Vector3(0f, 0f, -1.75f),
                new Vector3(0f, 0f, back),
                0.62f, 0.62f, sides, true, true);

            // Three raised rib rings.
            for (int i = 0; i < 3; i++)
            {
                float z = -1.25f + i * 0.65f;
                builder.AddCylinder(new Vector3(0f, 0f, z - 0.07f),
                    new Vector3(0f, 0f, z + 0.07f),
                    0.92f, 0.92f, sides, true, true);
            }

            // Four longitudinal rails on the outside of the housing.
            for (int i = 0; i < 4; i++)
            {
                float angle = Mathf.PI * 0.25f + i * Mathf.PI * 0.5f;
                var offset = new Vector3(
                    Mathf.Cos(angle) * 0.90f, Mathf.Sin(angle) * 0.90f, 0f);
                builder.AddBeam(offset + new Vector3(0f, 0f, -1.5f),
                    offset + new Vector3(0f, 0f, 0.4f), 0.035f, 8);
            }

            // Throat from the housing face into the bell.
            builder.AddCylinder(new Vector3(0f, 0f, front),
                new Vector3(0f, 0f, 0.90f),
                0.52f, 0.36f, sides, false, false);

            return builder.Build("Ship Drive Housing");
        }

        /// <summary>
        /// Normalised bell expansion at <paramref name="t"/>: 0 at the throat and
        /// 1 at the exit. The quadratic contour expands quickly off the throat
        /// and flattens toward the rim, which is the shape of a rocket bell
        /// rather than a straight cone.
        /// </summary>
        public static float BellExpansion(float t)
        {
            t = Mathf.Clamp01(t);
            float remaining = 1f - t;
            return 1f - remaining * remaining;
        }

        /// <summary>
        /// The drive bell: a double-walled bell with a curved contour, open at
        /// the exit, with a flat rim joining the outer and inner walls.
        /// </summary>
        public static Mesh BuildDriveBell()
        {
            var builder = new Builder();
            const int sides = 24;
            const int stations = 16;
            const float throat = 0.90f;
            const float rim = 3.0f;
            const float outerThroat = 0.42f;
            const float outerRim = 1.12f;
            const float innerThroat = 0.36f;
            const float innerRim = 1.04f;

            float RadiusAt(float start, float end, float t) =>
                Mathf.Lerp(start, end, BellExpansion(t));

            // d(radius)/d(z) for the quadratic contour, used to tilt the
            // surface normal with the wall.
            float SlopeAt(float start, float end, float t) =>
                2f * (end - start) * (1f - Mathf.Clamp01(t)) / (rim - throat);

            Vector3 Point(float radius, float z, int side)
            {
                float angle = 2f * Mathf.PI * side / sides;
                return new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z);
            }

            Vector3 Radial(int side)
            {
                float angle = 2f * Mathf.PI * side / sides;
                return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            }

            for (int station = 0; station < stations; station++)
            {
                float t0 = (float)station / stations;
                float t1 = (float)(station + 1) / stations;
                float z0 = Mathf.Lerp(throat, rim, t0);
                float z1 = Mathf.Lerp(throat, rim, t1);
                float outer0 = RadiusAt(outerThroat, outerRim, t0);
                float outer1 = RadiusAt(outerThroat, outerRim, t1);
                float inner0 = RadiusAt(innerThroat, innerRim, t0);
                float inner1 = RadiusAt(innerThroat, innerRim, t1);
                float outerSlope0 = SlopeAt(outerThroat, outerRim, t0);
                float outerSlope1 = SlopeAt(outerThroat, outerRim, t1);
                float innerSlope0 = SlopeAt(innerThroat, innerRim, t0);
                float innerSlope1 = SlopeAt(innerThroat, innerRim, t1);

                for (int side = 0; side < sides; side++)
                {
                    int next = (side + 1) % sides;
                    Vector3 radial0 = Radial(side);
                    Vector3 radial1 = Radial(next);
                    Vector3 outerN00 =
                        (radial0 - Vector3.forward * outerSlope0).normalized;
                    Vector3 outerN10 =
                        (radial1 - Vector3.forward * outerSlope0).normalized;
                    Vector3 outerN11 =
                        (radial1 - Vector3.forward * outerSlope1).normalized;
                    Vector3 outerN01 =
                        (radial0 - Vector3.forward * outerSlope1).normalized;
                    Vector3 innerN00 =
                        -(radial0 - Vector3.forward * innerSlope0).normalized;
                    Vector3 innerN01 =
                        -(radial0 - Vector3.forward * innerSlope1).normalized;
                    Vector3 innerN11 =
                        -(radial1 - Vector3.forward * innerSlope1).normalized;
                    Vector3 innerN10 =
                        -(radial1 - Vector3.forward * innerSlope0).normalized;
                    float u0 = (float)side / sides;
                    float u1 = (float)(side + 1) / sides;

                    builder.AddSmoothQuad(
                        Point(outer0, z0, side), Point(outer0, z0, next),
                        Point(outer1, z1, next), Point(outer1, z1, side),
                        outerN00, outerN10, outerN11, outerN01,
                        radial0 + radial1,
                        new Vector2(u0, t0), new Vector2(u1, t0),
                        new Vector2(u1, t1), new Vector2(u0, t1));

                    builder.AddSmoothQuad(
                        Point(inner0, z0, side), Point(inner1, z1, side),
                        Point(inner1, z1, next), Point(inner0, z0, next),
                        innerN00, innerN01, innerN11, innerN10,
                        -(radial0 + radial1),
                        new Vector2(u0, t0), new Vector2(u0, t1),
                        new Vector2(u1, t1), new Vector2(u1, t0));
                }
            }

            // Flat rim at the exit, facing +Z.
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                float u0 = (float)side / sides;
                float u1 = (float)(side + 1) / sides;
                builder.AddQuad(
                    Point(outerRim, rim, side), Point(outerRim, rim, next),
                    Point(innerRim, rim, next), Point(innerRim, rim, side),
                    Vector3.forward,
                    new Vector2(u0, 1f), new Vector2(u1, 1f),
                    new Vector2(u1, 1f), new Vector2(u0, 1f));
            }

            return builder.Build("Ship Drive Bell");
        }

        /// <summary>
        /// Accumulates a mesh with per-vertex normals and UVs. Triangle winding
        /// is chosen from an outward hint, so a caller cannot accidentally build
        /// a mesh that the back-face culling hides. Tangents are generated at
        /// the end so the lit shader can sample a normal map.
        /// </summary>
        private sealed class Builder
        {
            private readonly List<Vector3> _positions = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _triangles = new List<int>();

            public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward,
                Vector2 uvA, Vector2 uvB, Vector2 uvC)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-14f) return;
                if (Vector3.Dot(normal, outward) < 0f)
                {
                    (b, c) = (c, b);
                    (uvB, uvC) = (uvC, uvB);
                    normal = Vector3.Cross(b - a, c - a);
                }

                normal.Normalize();
                Emit(a, normal, uvA);
                Emit(b, normal, uvB);
                Emit(c, normal, uvC);
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                Vector3 outward, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
            {
                AddTriangle(a, b, c, outward, uvA, uvB, uvC);
                AddTriangle(a, c, d, outward, uvA, uvC, uvD);
            }

            public void AddSmoothTriangle(Vector3 a, Vector3 b, Vector3 c,
                Vector3 na, Vector3 nb, Vector3 nc, Vector3 outward,
                Vector2 uvA, Vector2 uvB, Vector2 uvC)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
                {
                    (b, c) = (c, b);
                    (nb, nc) = (nc, nb);
                    (uvB, uvC) = (uvC, uvB);
                }

                Emit(a, na.normalized, uvA);
                Emit(b, nb.normalized, uvB);
                Emit(c, nc.normalized, uvC);
            }

            public void AddSmoothQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector3 outward,
                Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
            {
                AddSmoothTriangle(a, b, c, na, nb, nc, outward, uvA, uvB, uvC);
                AddSmoothTriangle(a, c, d, na, nc, nd, outward, uvA, uvC, uvD);
            }

            public void AddBox(Vector3 centre, Vector3 size)
            {
                Vector3 h = size * 0.5f;
                Vector3 p000 = centre + new Vector3(-h.x, -h.y, -h.z);
                Vector3 p100 = centre + new Vector3(h.x, -h.y, -h.z);
                Vector3 p010 = centre + new Vector3(-h.x, h.y, -h.z);
                Vector3 p110 = centre + new Vector3(h.x, h.y, -h.z);
                Vector3 p001 = centre + new Vector3(-h.x, -h.y, h.z);
                Vector3 p101 = centre + new Vector3(h.x, -h.y, h.z);
                Vector3 p011 = centre + new Vector3(-h.x, h.y, h.z);
                Vector3 p111 = centre + new Vector3(h.x, h.y, h.z);

                Vector2 Planar(Vector3 p, Vector3 uAxis, Vector3 vAxis) =>
                    new Vector2(Vector3.Dot(p, uAxis), Vector3.Dot(p, vAxis))
                    / TextureMetresPerTile;

                AddQuad(p001, p101, p111, p011, Vector3.forward,
                    Planar(p001, Vector3.right, Vector3.up),
                    Planar(p101, Vector3.right, Vector3.up),
                    Planar(p111, Vector3.right, Vector3.up),
                    Planar(p011, Vector3.right, Vector3.up));
                AddQuad(p100, p000, p010, p110, Vector3.back,
                    Planar(p100, Vector3.right, Vector3.up),
                    Planar(p000, Vector3.right, Vector3.up),
                    Planar(p010, Vector3.right, Vector3.up),
                    Planar(p110, Vector3.right, Vector3.up));
                AddQuad(p101, p100, p110, p111, Vector3.right,
                    Planar(p101, Vector3.forward, Vector3.up),
                    Planar(p100, Vector3.forward, Vector3.up),
                    Planar(p110, Vector3.forward, Vector3.up),
                    Planar(p111, Vector3.forward, Vector3.up));
                AddQuad(p000, p001, p011, p010, Vector3.left,
                    Planar(p000, Vector3.forward, Vector3.up),
                    Planar(p001, Vector3.forward, Vector3.up),
                    Planar(p011, Vector3.forward, Vector3.up),
                    Planar(p010, Vector3.forward, Vector3.up));
                AddQuad(p011, p111, p110, p010, Vector3.up,
                    Planar(p011, Vector3.right, Vector3.forward),
                    Planar(p111, Vector3.right, Vector3.forward),
                    Planar(p110, Vector3.right, Vector3.forward),
                    Planar(p010, Vector3.right, Vector3.forward));
                AddQuad(p000, p100, p101, p001, Vector3.down,
                    Planar(p000, Vector3.right, Vector3.forward),
                    Planar(p100, Vector3.right, Vector3.forward),
                    Planar(p101, Vector3.right, Vector3.forward),
                    Planar(p001, Vector3.right, Vector3.forward));
            }

            public void AddBeam(Vector3 start, Vector3 end, float radius, int sides) =>
                AddCylinder(start, end, radius, radius, sides, false, false);

            public void AddCylinder(Vector3 start, Vector3 end,
                float radiusStart, float radiusEnd, int sides,
                bool capStart, bool capEnd)
            {
                Vector3 axis = end - start;
                float length = axis.magnitude;
                if (length < 1e-6f) return;
                Vector3 direction = axis / length;

                Vector3 reference = Mathf.Abs(direction.y) > 0.9f
                    ? Vector3.right
                    : Vector3.up;
                Vector3 u = Vector3.Cross(reference, direction).normalized;
                Vector3 v = Vector3.Cross(direction, u);

                Vector3 Offset(int side, float angle)
                {
                    return u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                }

                float circumference = 2f * Mathf.PI * (radiusStart + radiusEnd) * 0.5f;
                float tiles = circumference / TextureMetresPerTile;
                float uScale = tiles >= 0.75f ? Mathf.Round(tiles) : tiles;
                float vScale = length / TextureMetresPerTile;
                float taper = (radiusEnd - radiusStart) / length;

                Vector2 CapUv(Vector3 offset) => new Vector2(
                    0.5f + Vector3.Dot(offset, u) / TextureMetresPerTile,
                    0.5f + Vector3.Dot(offset, v) / TextureMetresPerTile);

                for (int side = 0; side < sides; side++)
                {
                    float a0 = 2f * Mathf.PI * side / sides;
                    float a1 = 2f * Mathf.PI * (side + 1) / sides;
                    Vector3 o0 = Offset(side, a0);
                    Vector3 o1 = Offset(side, a1);

                    Vector3 p00 = start + o0 * radiusStart;
                    Vector3 p01 = start + o1 * radiusStart;
                    Vector3 p10 = end + o0 * radiusEnd;
                    Vector3 p11 = end + o1 * radiusEnd;

                    Vector3 midRadial = o0 + o1;
                    Vector3 n0 = (o0 - direction * taper).normalized;
                    Vector3 n1 = (o1 - direction * taper).normalized;
                    float u0 = uScale * side / sides;
                    float u1 = uScale * (side + 1) / sides;
                    AddSmoothQuad(p00, p01, p11, p10,
                        n0, n1, n1, n0, midRadial,
                        new Vector2(u0, 0f), new Vector2(u1, 0f),
                        new Vector2(u1, vScale), new Vector2(u0, vScale));
                }

                if (capStart)
                {
                    for (int side = 0; side < sides; side++)
                    {
                        float a0 = 2f * Mathf.PI * side / sides;
                        float a1 = 2f * Mathf.PI * (side + 1) / sides;
                        Vector3 o0 = Offset(side, a0) * radiusStart;
                        Vector3 o1 = Offset(side, a1) * radiusStart;
                        AddTriangle(start + o0, start + o1, start, -direction,
                            CapUv(o0), CapUv(o1), new Vector2(0.5f, 0.5f));
                    }
                }

                if (capEnd)
                {
                    for (int side = 0; side < sides; side++)
                    {
                        float a0 = 2f * Mathf.PI * side / sides;
                        float a1 = 2f * Mathf.PI * (side + 1) / sides;
                        Vector3 o0 = Offset(side, a0) * radiusEnd;
                        Vector3 o1 = Offset(side, a1) * radiusEnd;
                        AddTriangle(end + o0, end + o1, end, direction,
                            CapUv(o0), CapUv(o1), new Vector2(0.5f, 0.5f));
                    }
                }
            }

            public void AddSphere(Vector3 centre, float radius, int segments, int rings)
            {
                float tiles = 2f * Mathf.PI * radius / TextureMetresPerTile;
                float uScale = tiles >= 0.75f ? Mathf.Round(tiles) : tiles;
                float vScale = Mathf.PI * radius / TextureMetresPerTile;

                for (int ring = 0; ring < rings; ring++)
                {
                    float theta0 = Mathf.PI * ring / rings;
                    float theta1 = Mathf.PI * (ring + 1) / rings;
                    float y0 = Mathf.Cos(theta0) * radius;
                    float y1 = Mathf.Cos(theta1) * radius;
                    float r0 = Mathf.Sin(theta0) * radius;
                    float r1 = Mathf.Sin(theta1) * radius;
                    float v0 = vScale * (1f - (float)ring / rings);
                    float v1 = vScale * (1f - (float)(ring + 1) / rings);

                    Vector3 Point(int side, float r, float y)
                    {
                        float angle = 2f * Mathf.PI * side / segments;
                        return centre + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
                    }

                    for (int side = 0; side < segments; side++)
                    {
                        int next = (side + 1) % segments;
                        Vector3 p00 = Point(side, r0, y0);
                        Vector3 p01 = Point(next, r0, y0);
                        Vector3 p10 = Point(side, r1, y1);
                        Vector3 p11 = Point(next, r1, y1);
                        Vector3 n00 = (p00 - centre) / radius;
                        Vector3 n01 = (p01 - centre) / radius;
                        Vector3 n10 = (p10 - centre) / radius;
                        Vector3 n11 = (p11 - centre) / radius;
                        float u0 = uScale * side / segments;
                        float u1 = uScale * (side + 1) / segments;

                        if (ring == 0)
                        {
                            AddSmoothTriangle(p00, p11, p10, n00, n11, n10,
                                Vector3.up,
                                new Vector2(u0, v0), new Vector2(u1, v1),
                                new Vector2(u0, v1));
                        }
                        else if (ring == rings - 1)
                        {
                            AddSmoothTriangle(p00, p01, p10, n00, n01, n10,
                                Vector3.down,
                                new Vector2(u0, v0), new Vector2(u1, v0),
                                new Vector2(u0, v1));
                        }
                        else
                        {
                            AddSmoothQuad(p00, p01, p11, p10,
                                n00, n01, n11, n10,
                                (p00 + p01 + p10 + p11) * 0.25f - centre,
                                new Vector2(u0, v0), new Vector2(u1, v0),
                                new Vector2(u1, v1), new Vector2(u0, v1));
                        }
                    }
                }
            }

            private void Emit(Vector3 position, Vector3 normal, Vector2 uv)
            {
                _triangles.Add(_positions.Count);
                _positions.Add(position);
                _normals.Add(normal);
                _uvs.Add(uv);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_positions);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }
    }
}
