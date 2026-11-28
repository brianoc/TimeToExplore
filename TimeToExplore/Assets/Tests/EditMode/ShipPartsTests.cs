using System.Collections.Generic;
using NUnit.Framework;
using TimeToExplore.Rendering;
using UnityEngine;

namespace TimeToExplore.Tests.EditMode
{
    /// <summary>The procedural ship-part kit: dimensions, normals, and layout.</summary>
    [Category("presentation")]
    public class ShipPartsTests
    {
        private static Mesh[] AllMeshes() => new[]
        {
            ShipParts.BuildTrussGirder(),
            ShipParts.BuildCargoCrate(),
            ShipParts.BuildSphericalTank(),
            ShipParts.BuildDriveHousing(),
            ShipParts.BuildDriveBell()
        };

        [Test]
        public void TheCrateKeepsItsDeclaredTwoByTwoByFourMetres()
        {
            Mesh crate = ShipParts.BuildCargoCrate();
            try
            {
                Vector3 size = crate.bounds.size;
                Assert.That(size.x, Is.EqualTo(ShipParts.CrateWidth).Within(1e-3f));
                Assert.That(size.y, Is.EqualTo(ShipParts.CrateHeight).Within(1e-3f));
                Assert.That(size.z, Is.EqualTo(ShipParts.CrateLength).Within(1e-3f));
            }
            finally
            {
                Object.DestroyImmediate(crate);
            }
        }

        [Test]
        public void TheTrussRunsFourMetresAndStaysWithinItsSection()
        {
            Mesh truss = ShipParts.BuildTrussGirder();
            try
            {
                Vector3 size = truss.bounds.size;
                Assert.That(size.z,
                    Is.EqualTo(ShipParts.TrussLength + 2f * ShipParts.TrussMemberRadius)
                        .Within(1e-3f),
                    "the girder spans four metres between nodes, plus the brace radius");
                float section = 2f * (ShipParts.TrussSectionRadius + ShipParts.TrussMemberRadius);
                Assert.That(size.x, Is.LessThanOrEqualTo(section + 1e-3f));
                Assert.That(size.y, Is.LessThanOrEqualTo(section + 1e-3f));
                Assert.That(size.x, Is.GreaterThan(0.5f), "the girder is not a thread");
            }
            finally
            {
                Object.DestroyImmediate(truss);
            }
        }

        [Test]
        public void TheTankIsRoundWithBossesAtEachPole()
        {
            Mesh tank = ShipParts.BuildSphericalTank();
            try
            {
                Vector3 size = tank.bounds.size;
                Assert.That(size.x,
                    Is.EqualTo(2f * ShipParts.TankRadius * ShipParts.TankBandRadius)
                        .Within(1e-3f),
                    "the equatorial band is the widest part across X");
                Assert.That(size.y, Is.EqualTo(size.x).Within(1e-3f),
                    "a sphere is round across X and Y");
                Assert.That(size.z, Is.EqualTo(2f * ShipParts.TankRadius * 1.10f).Within(1e-3f),
                    "the polar bosses extend past the sphere along Z");
            }
            finally
            {
                Object.DestroyImmediate(tank);
            }
        }

        [Test]
        public void TheBellContourCurvesOutwardFromAStraightCone()
        {
            Assert.That(ShipParts.BellExpansion(0f), Is.EqualTo(0f).Within(1e-6f),
                "no expansion at the throat");
            Assert.That(ShipParts.BellExpansion(1f), Is.EqualTo(1f).Within(1e-6f),
                "the exit reaches the rim radius");

            float previous = 0f;
            for (int step = 1; step <= 9; step++)
            {
                float t = step / 10f;
                float expansion = ShipParts.BellExpansion(t);
                Assert.That(expansion, Is.GreaterThan(t),
                    $"the contour bulges outside the straight line at t={t:F1}");
                Assert.That(expansion, Is.GreaterThan(previous),
                    "the bell keeps expanding toward the exit");
                previous = expansion;
            }
        }

        [Test]
        public void TheDriveHousingAndBellMeetAtTheThroat()
        {
            Mesh housing = ShipParts.BuildDriveHousing();
            Mesh bell = ShipParts.BuildDriveBell();
            try
            {
                Assert.That(housing.bounds.min.z, Is.EqualTo(-1.75f).Within(1e-3f),
                    "the rear plate is the back of the drive");
                Assert.That(housing.bounds.max.z, Is.EqualTo(0.90f).Within(1e-3f),
                    "the housing ends at the bell's throat");
                Assert.That(bell.bounds.max.z, Is.EqualTo(3f).Within(1e-3f),
                    "the bell rim is the front of the drive");
                Assert.That(housing.bounds.max.z - housing.bounds.min.z
                            + bell.bounds.max.z - bell.bounds.min.z,
                    Is.LessThan(ShipParts.DriveLength + 1e-3f),
                    "the two meshes together stay inside the declared drive extent");
            }
            finally
            {
                Object.DestroyImmediate(housing);
                Object.DestroyImmediate(bell);
            }
        }

        [Test]
        public void EveryPartHasFiniteVerticesAndUnitNormals()
        {
            foreach (Mesh mesh in AllMeshes())
            {
                try
                {
                    Assert.That(mesh.vertexCount, Is.GreaterThan(0), $"{mesh.name} is empty");
                    Assert.That(mesh.triangles.Length, Is.GreaterThan(0), $"{mesh.name} has no faces");

                    Vector3[] vertices = mesh.vertices;
                    Vector3[] normals = mesh.normals;
                    int[] triangles = mesh.triangles;
                    Assert.That(normals.Length, Is.EqualTo(vertices.Length));

                    foreach (Vector3 vertex in vertices)
                    {
                        Assert.That(float.IsFinite(vertex.x)
                                    && float.IsFinite(vertex.y)
                                    && float.IsFinite(vertex.z), $"{mesh.name} has a bad vertex");
                    }

                    foreach (Vector3 normal in normals)
                    {
                        Assert.That(normal.magnitude, Is.EqualTo(1f).Within(1e-3f),
                            $"{mesh.name} has a bad normal");
                    }

                    foreach (int index in triangles)
                    {
                        Assert.That(index, Is.InRange(0, vertices.Length - 1),
                            $"{mesh.name} indexes outside its vertices");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(mesh);
                }
            }
        }

        [Test]
        public void EveryPartHasUvsAndTangents()
        {
            foreach (Mesh mesh in AllMeshes())
            {
                try
                {
                    Vector3[] vertices = mesh.vertices;
                    Vector2[] uvs = mesh.uv;
                    Vector4[] tangents = mesh.tangents;
                    Assert.That(uvs.Length, Is.EqualTo(vertices.Length), $"{mesh.name} UV count");
                    Assert.That(tangents.Length, Is.EqualTo(vertices.Length),
                        $"{mesh.name} tangent count");

                    float minU = float.MaxValue, maxU = float.MinValue;
                    float minV = float.MaxValue, maxV = float.MinValue;
                    foreach (Vector2 uv in uvs)
                    {
                        Assert.That(float.IsFinite(uv.x) && float.IsFinite(uv.y),
                            $"{mesh.name} has a bad UV");
                        minU = Mathf.Min(minU, uv.x);
                        maxU = Mathf.Max(maxU, uv.x);
                        minV = Mathf.Min(minV, uv.y);
                        maxV = Mathf.Max(maxV, uv.y);
                    }

                    Assert.That(maxU - minU, Is.GreaterThan(1e-3f),
                        $"{mesh.name} never varies U");
                    Assert.That(maxV - minV, Is.GreaterThan(1e-3f),
                        $"{mesh.name} never varies V");

                    foreach (Vector4 tangent in tangents)
                    {
                        Assert.That(float.IsFinite(tangent.x) && float.IsFinite(tangent.y)
                                    && float.IsFinite(tangent.z) && float.IsFinite(tangent.w),
                            $"{mesh.name} has a bad tangent");
                        Assert.That(new Vector3(tangent.x, tangent.y, tangent.z).magnitude,
                            Is.EqualTo(1f).Within(1e-3f),
                            $"{mesh.name} has a tangent that is not unit length");
                        Assert.That(Mathf.Abs(tangent.w), Is.EqualTo(1f).Within(1e-3f),
                            $"{mesh.name} has a tangent with a bad handedness");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(mesh);
                }
            }
        }

        [Test]
        public void TheBellUvRunsAroundTheConeAndAlongItsLength()
        {
            Mesh bell = ShipParts.BuildDriveBell();
            try
            {
                Vector3[] vertices = bell.vertices;
                Vector2[] uvs = bell.uv;
                float minU = float.MaxValue, maxU = float.MinValue;
                float minV = float.MaxValue, maxV = float.MinValue;
                for (int i = 0; i < vertices.Length; i++)
                {
                    minU = Mathf.Min(minU, uvs[i].x);
                    maxU = Mathf.Max(maxU, uvs[i].x);
                    minV = Mathf.Min(minV, uvs[i].y);
                    maxV = Mathf.Max(maxV, uvs[i].y);

                    if (vertices[i].z < 1.05f)
                        Assert.That(uvs[i].y, Is.LessThan(0.1f),
                            "the throat samples the start of the band texture");
                    if (vertices[i].z > 2.9f)
                        Assert.That(uvs[i].y, Is.GreaterThan(0.9f),
                            "the rim samples the end of the band texture");
                }

                Assert.That(minU, Is.EqualTo(0f).Within(1e-3f));
                Assert.That(maxU, Is.EqualTo(1f).Within(1e-3f));
                Assert.That(minV, Is.EqualTo(0f).Within(1e-3f));
                Assert.That(maxV, Is.EqualTo(1f).Within(1e-3f));
            }
            finally
            {
                Object.DestroyImmediate(bell);
            }
        }

        [Test]
        public void TheBellSharesNormalsAcrossItsStations()
        {
            Mesh bell = ShipParts.BuildDriveBell();
            try
            {
                Vector3[] vertices = bell.vertices;
                Vector3[] normals = bell.normals;
                int pairs = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    // The rim is a hard edge, where coincident vertices are
                    // allowed to carry different normals.
                    if (vertices[i].z >= 2.999f) continue;

                    for (int j = i + 1; j < vertices.Length; j++)
                    {
                        if ((vertices[i] - vertices[j]).sqrMagnitude > 1e-8f) continue;
                        pairs++;
                        Assert.That(Vector3.Dot(normals[i], normals[j]),
                            Is.GreaterThan(0.9999f),
                            $"bell vertices {i} and {j} share a position but not a normal");
                    }
                }

                Assert.That(pairs, Is.GreaterThan(0),
                    "the bell has coincident vertices to compare");
            }
            finally
            {
                Object.DestroyImmediate(bell);
            }
        }

        [Test]
        public void TheThroatTiltsItsNormalsWithTheTaper()
        {
            Mesh housing = ShipParts.BuildDriveHousing();
            try
            {
                Vector3[] vertices = housing.vertices;
                Vector3[] normals = housing.normals;
                int checkedVertices = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 vertex = vertices[i];
                    if (vertex.z < 0.55f - 1e-3f || vertex.z > 0.9f + 1e-3f) continue;

                    float radial = new Vector2(vertex.x, vertex.y).magnitude;
                    float expected = Mathf.Lerp(0.52f, 0.36f,
                        (vertex.z - 0.55f) / 0.35f);
                    if (Mathf.Abs(radial - expected) > 0.01f) continue;

                    checkedVertices++;
                    Assert.That(normals[i].z, Is.GreaterThan(0.2f),
                        "the narrowing throat turns its normals toward the bell");
                }

                Assert.That(checkedVertices, Is.GreaterThan(0),
                    "the throat has side vertices to check");
            }
            finally
            {
                Object.DestroyImmediate(housing);
            }
        }

        [Test]
        public void TheSphereWrapsAWholeNumberOfTilesAround()
        {
            Mesh tank = ShipParts.BuildSphericalTank();
            try
            {
                Vector3[] vertices = tank.vertices;
                Vector2[] uvs = tank.uv;
                float minU = float.MaxValue, maxU = float.MinValue;
                int sphereVertices = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (Mathf.Abs(vertices[i].magnitude - ShipParts.TankRadius) > 1e-3f)
                        continue;

                    sphereVertices++;
                    minU = Mathf.Min(minU, uvs[i].x);
                    maxU = Mathf.Max(maxU, uvs[i].x);
                }

                Assert.That(sphereVertices, Is.GreaterThan(0),
                    "the sphere has vertices to check");
                float span = maxU - minU;
                Assert.That(span, Is.GreaterThan(1f));
                Assert.That(Mathf.Abs(span - Mathf.Round(span)), Is.LessThan(1e-3f),
                    "a fractional wrap would narrow the last plate at the seam");
            }
            finally
            {
                Object.DestroyImmediate(tank);
            }
        }

        [Test]
        public void FatCylindersRoundTheirWrapAndThinMembersStayMetric()
        {
            Mesh housing = ShipParts.BuildDriveHousing();
            Mesh truss = ShipParts.BuildTrussGirder();
            try
            {
                float housingSpan = UvSpan(housing);
                Assert.That(housingSpan, Is.GreaterThan(1f));
                Assert.That(Mathf.Abs(housingSpan - Mathf.Round(housingSpan)),
                    Is.LessThan(1e-3f),
                    "the 0.85 m housing wall wraps a whole number of tiles");

                float trussSpan = UvSpan(truss);
                Assert.That(trussSpan, Is.GreaterThan(0f));
                Assert.That(trussSpan, Is.LessThan(0.75f),
                    "a 7 cm longeron keeps the metric fraction, not a whole tile");
            }
            finally
            {
                Object.DestroyImmediate(housing);
                Object.DestroyImmediate(truss);
            }
        }

        private static float UvSpan(Mesh mesh)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (Vector2 uv in mesh.uv)
            {
                min = Mathf.Min(min, uv.x);
                max = Mathf.Max(max, uv.x);
            }

            return max - min;
        }

        [Test]
        public void TheTrussCapsTheEndsOfItsLongerons()
        {
            Mesh truss = ShipParts.BuildTrussGirder();
            try
            {
                Vector3[] vertices = truss.vertices;
                for (int corner = 0; corner < 3; corner++)
                {
                    float angle = Mathf.PI * 0.5f + corner * 2f * Mathf.PI / 3f;
                    var section = new Vector3(
                        Mathf.Cos(angle) * ShipParts.TrussSectionRadius,
                        Mathf.Sin(angle) * ShipParts.TrussSectionRadius,
                        0f);

                    foreach (float z in new[]
                             {
                                 -ShipParts.TrussLength * 0.5f,
                                 ShipParts.TrussLength * 0.5f
                             })
                    {
                        Vector3 cap = section + new Vector3(0f, 0f, z);
                        bool found = false;
                        foreach (Vector3 vertex in vertices)
                        {
                            if ((vertex - cap).sqrMagnitude < 1e-8f)
                            {
                                found = true;
                                break;
                            }
                        }

                        Assert.That(found, Is.True,
                            $"longeron {corner} is open at z={z}");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(truss);
            }
        }

        [Test]
        public void EveryTriangleWindsItsFrontFaceAlongItsNormals()
        {
            foreach (Mesh mesh in AllMeshes())
            {
                try
                {
                    Vector3[] vertices = mesh.vertices;
                    Vector3[] normals = mesh.normals;
                    int[] triangles = mesh.triangles;
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        Vector3 a = vertices[triangles[i]];
                        Vector3 b = vertices[triangles[i + 1]];
                        Vector3 c = vertices[triangles[i + 2]];
                        Vector3 face = Vector3.Cross(b - a, c - a);
                        if (face.sqrMagnitude < 1e-12f) continue;

                        Vector3 normal = (normals[triangles[i]]
                                          + normals[triangles[i + 1]]
                                          + normals[triangles[i + 2]]) / 3f;
                        float agreement = Vector3.Dot(face.normalized, normal.normalized);
                        Assert.That(agreement, Is.GreaterThan(0f),
                            $"{mesh.name} triangle {i / 3} winds the wrong way "
                            + $"(dot {agreement:F4}, a {a}, b {b}, c {c})");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(mesh);
                }
            }
        }

        [Test]
        public void BuildingEveryPartTwiceGivesTheSameGeometry()
        {
            System.Func<Mesh>[] builders =
            {
                ShipParts.BuildTrussGirder,
                ShipParts.BuildCargoCrate,
                ShipParts.BuildSphericalTank,
                ShipParts.BuildDriveHousing,
                ShipParts.BuildDriveBell
            };

            foreach (System.Func<Mesh> build in builders)
            {
                Mesh first = build();
                Mesh second = build();
                try
                {
                    Assert.That(second.vertexCount, Is.EqualTo(first.vertexCount),
                        $"{first.name} vertex count");
                    Assert.That(second.vertices, Is.EqualTo(first.vertices),
                        $"{first.name} vertices");
                    Assert.That(second.normals, Is.EqualTo(first.normals),
                        $"{first.name} normals");
                    Assert.That(second.uv, Is.EqualTo(first.uv),
                        $"{first.name} UVs");
                    Assert.That(second.tangents, Is.EqualTo(first.tangents),
                        $"{first.name} tangents");
                    Assert.That(second.triangles, Is.EqualTo(first.triangles),
                        $"{first.name} triangles");
                    Assert.That(second.bounds.size, Is.EqualTo(first.bounds.size),
                        $"{first.name} bounds");
                }
                finally
                {
                    Object.DestroyImmediate(first);
                    Object.DestroyImmediate(second);
                }
            }
        }

        [Test]
        public void ThePreviewLaysOutFourSeparateParts()
        {
            var previewObject = new GameObject("Ship Parts Preview");
            try
            {
                ShipPartsPreview preview = previewObject.AddComponent<ShipPartsPreview>();
                preview.BuildOnAwake = false;
                preview.Build();

                Assert.That(preview.Parts.Count, Is.EqualTo(4),
                    "truss, crate, tank, and drive");
                Assert.That(preview.Meshes.Count, Is.EqualTo(5),
                    "the drive has a housing mesh and a bell mesh");

                foreach (Material material in preview.Materials)
                {
                    Assert.That(material.GetTexture("_MainTex"), Is.Not.Null,
                        $"{material.name} has no albedo map");
                    Assert.That(material.GetTexture("_BumpMap"), Is.Not.Null,
                        $"{material.name} has no normal map");
                    Assert.That(material.GetFloat("_HasAlbedo"), Is.EqualTo(1f),
                        $"{material.name} does not sample its albedo map");
                    Assert.That(material.GetFloat("_HasBump"), Is.EqualTo(1f),
                        $"{material.name} does not sample its normal map");
                    Assert.That(material.GetFloat("_UseTint"), Is.EqualTo(1f),
                        $"{material.name} does not tint the shared hull map");
                }

                var bounds = new List<Bounds>();
                for (int i = 0; i < preview.Parts.Count; i++)
                {
                    GameObject part = preview.Parts[i];
                    Renderer[] renderers = part.GetComponentsInChildren<Renderer>();
                    Assert.That(renderers.Length, Is.GreaterThan(0), $"{part.name} has no renderer");

                    Bounds partBounds = renderers[0].bounds;
                    for (int r = 1; r < renderers.Length; r++)
                        partBounds.Encapsulate(renderers[r].bounds);
                    bounds.Add(partBounds);

                    if (i > 0)
                    {
                        Assert.That(part.transform.position.x,
                            Is.GreaterThan(preview.Parts[i - 1].transform.position.x),
                            "the parts are laid out left to right");
                        Assert.That(partBounds.min.x,
                            Is.GreaterThan(bounds[i - 1].max.x),
                            $"{part.name} overlaps the part to its left");
                    }
                }

                preview.Clear();
                Assert.That(preview.Parts, Is.Empty);
                Assert.That(preview.Meshes, Is.Empty);
                Assert.That(preview.Materials, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(previewObject);
            }
        }
    }
}
