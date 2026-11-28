using System.Collections.Generic;
using UnityEngine;

namespace TimeToExplore.Rendering
{
    /// <summary>
    /// Lays the four ship parts out in a row so they can be looked at without
    /// assembling a ship: the truss girder, the cargo crate, the spherical tank,
    /// and the drive housing with its bell. Each part is a child mesh built at
    /// runtime from <see cref="ShipParts"/>.
    ///
    /// The preview is an inspection tool. It is not part of the flight scene and
    /// changes no ship behaviour: the flight still draws its capsule marker.
    /// </summary>
    public class ShipPartsPreview : MonoBehaviour
    {
        /// <summary>Where the preview's key light sits, in metres, for the lit shader.</summary>
        public static readonly Vector3 SunPosition = new Vector3(14f, 22f, 30f);

        /// <summary>Ambient used by the preview materials, brighter than the game's.</summary>
        public const float Ambient = 0.22f;

        /// <summary>Steel of the truss and general structure.</summary>
        public static readonly Color TrussColour = new Color(0.66f, 0.69f, 0.74f);

        /// <summary>Painted cargo crate.</summary>
        public static readonly Color CrateColour = new Color(0.74f, 0.48f, 0.18f);

        /// <summary>Pale pressure-tank metal.</summary>
        public static readonly Color TankColour = new Color(0.70f, 0.78f, 0.84f);

        /// <summary>Dark drive housing.</summary>
        public static readonly Color HousingColour = new Color(0.40f, 0.42f, 0.46f);

        /// <summary>Heat-stained bell.</summary>
        public static readonly Color BellColour = new Color(0.58f, 0.38f, 0.24f);

        /// <summary>Resource path of the hull albedo map.</summary>
        public const string HullAlbedoResource = "Ship/hull_albedo";

        /// <summary>Resource path of the hull normal map.</summary>
        public const string HullNormalResource = "Ship/hull_normal";

        /// <summary>Resource path of the nozzle albedo map.</summary>
        public const string NozzleAlbedoResource = "Ship/nozzle_albedo";

        /// <summary>Resource path of the nozzle normal map.</summary>
        public const string NozzleNormalResource = "Ship/nozzle_normal";

        /// <summary>Slow spin around Y, in degrees per second. Zero holds still.</summary>
        public float TurntableDegreesPerSecond;

        /// <summary>Build the parts as soon as the component starts, in Play Mode.</summary>
        public bool BuildOnAwake = true;

        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Material> _materials = new List<Material>();
        private readonly List<GameObject> _parts = new List<GameObject>();
        private Transform _kit;

        /// <summary>The four part roots, in layout order.</summary>
        public IReadOnlyList<GameObject> Parts => _parts;

        /// <summary>The generated meshes, for tests and cleanup.</summary>
        public IReadOnlyList<Mesh> Meshes => _meshes;

        /// <summary>The generated materials, for tests and cleanup.</summary>
        public IReadOnlyList<Material> Materials => _materials;

        private void Awake()
        {
            if (BuildOnAwake) Build();
        }

        private void Start()
        {
            Shader.SetGlobalVector("_SunPosition", SunPosition);
        }

        private void Update()
        {
            if (_kit != null && TurntableDegreesPerSecond != 0f)
                _kit.Rotate(0f, TurntableDegreesPerSecond * Time.deltaTime, 0f, Space.Self);
        }

        /// <summary>
        /// Clear anything already built and lay out a fresh kit. Safe to call in
        /// Edit Mode, where the scene builder and the capture use it.
        /// </summary>
        public void Build()
        {
            Clear();

            var kit = new GameObject("Ship Part Kit");
            kit.transform.SetParent(transform, false);
            _kit = kit.transform;

            Shader shader = Shader.Find(RenderingShaders.BodyLit);
            if (shader == null)
                throw new System.InvalidOperationException(
                    $"shader not found: {RenderingShaders.BodyLit}");

            Material truss = Owned(CreateMaterial(shader, "Ship Truss", TrussColour,
                Resources.Load<Texture2D>(HullAlbedoResource),
                Resources.Load<Texture2D>(HullNormalResource)));
            Material crate = Owned(CreateMaterial(shader, "Ship Crate", CrateColour,
                Resources.Load<Texture2D>(HullAlbedoResource),
                Resources.Load<Texture2D>(HullNormalResource)));
            Material tank = Owned(CreateMaterial(shader, "Ship Tank", TankColour,
                Resources.Load<Texture2D>(HullAlbedoResource),
                Resources.Load<Texture2D>(HullNormalResource)));
            Material housing = Owned(CreateMaterial(shader, "Ship Drive Housing",
                HousingColour,
                Resources.Load<Texture2D>(HullAlbedoResource),
                Resources.Load<Texture2D>(HullNormalResource)));
            Material bell = Owned(CreateMaterial(shader, "Ship Drive Bell", BellColour,
                Resources.Load<Texture2D>(NozzleAlbedoResource),
                Resources.Load<Texture2D>(NozzleNormalResource)));

            AddPart(kit.transform, "Truss Girder", ShipParts.BuildTrussGirder(), truss,
                new Vector3(-8f, 0f, 0f));
            AddPart(kit.transform, "Cargo Crate", ShipParts.BuildCargoCrate(), crate,
                new Vector3(-3.2f, 0f, 0f));
            AddPart(kit.transform, "Spherical Tank", ShipParts.BuildSphericalTank(), tank,
                new Vector3(1.2f, 0f, 0f));
            AddDrive(kit.transform, housing, bell, new Vector3(6.6f, 0f, 0f));
        }

        private static Material CreateMaterial(Shader shader, string name, Color colour,
            Texture2D albedo, Texture2D normal)
        {
            if (albedo == null || normal == null)
            {
                throw new System.InvalidOperationException(
                    $"Ship textures missing for {name}: albedo={(albedo != null)}, "
                    + $"normal={(normal != null)}. Run tools/generate_ship_textures.py.");
            }

            var material = new Material(shader) { name = name };
            material.SetColor("_Color", colour);
            material.SetFloat("_Ambient", Ambient);
            material.SetFloat("_HasAlbedo", 1f);
            material.SetTexture("_MainTex", albedo);
            material.SetFloat("_UseTint", 1f);
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_HasBump", 1f);
            material.SetFloat("_BumpScale", 1f);
            return material;
        }

        private void AddPart(Transform parent, string name, Mesh mesh, Material material,
            Vector3 position)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            _meshes.Add(mesh);
            _parts.Add(part);
        }

        private void AddDrive(Transform parent, Material housing, Material bell, Vector3 position)
        {
            var part = new GameObject("Drive Cone");
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            _parts.Add(part);

            AddMesh(part.transform, "Housing", ShipParts.BuildDriveHousing(), housing);
            AddMesh(part.transform, "Bell", ShipParts.BuildDriveBell(), bell);
        }

        private void AddMesh(Transform parent, string name, Mesh mesh, Material material)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _meshes.Add(mesh);
        }

        /// <summary>Destroy every generated object, mesh, and material.</summary>
        public void Clear()
        {
            foreach (GameObject part in _parts)
                DestroyObject(part);
            _parts.Clear();

            foreach (Mesh mesh in _meshes)
                if (mesh != null) DestroyObject(mesh);
            _meshes.Clear();

            foreach (Material material in _materials)
                if (material != null) DestroyObject(material);
            _materials.Clear();

            if (_kit != null)
            {
                DestroyObject(_kit.gameObject);
                _kit = null;
            }
        }

        private void OnDestroy() => Clear();

        private static void DestroyObject(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private Material Owned(Material material)
        {
            _materials.Add(material);
            return material;
        }
    }
}
