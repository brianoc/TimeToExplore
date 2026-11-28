#if UNITY_EDITOR
using System;
using System.IO;
using TimeToExplore.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TimeToExplore.EditorTools
{
    /// <summary>
    /// Renders the ship-part preview to PNGs for review: one overview of the
    /// whole kit and one close-up of each part, written into
    /// <c>SHIP_PARTS_CAPTURE_DIR</c>. The look is a judgement, not an assertion,
    /// so this is an editor entry point rather than a test gate.
    ///
    /// Run it without <c>-nographics</c>; the command is in
    /// [Ship parts](/technical/ship-parts.md).
    /// </summary>
    public static class CaptureShipParts
    {
        private const int Width = 1600;
        private const int Height = 900;

        public static void Capture()
        {
            string outDir = Environment.GetEnvironmentVariable("SHIP_PARTS_CAPTURE_DIR")
                            ?? Path.Combine(Path.GetTempPath(), "ship-parts-capture");
            Directory.CreateDirectory(outDir);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject cameraObject = new GameObject("Ship Parts Capture Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.012f, 0.016f, 0.028f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 500f;
            camera.fieldOfView = 40f;
            camera.aspect = (float)Width / Height;
            camera.allowHDR = false;
            cameraObject.AddComponent<UniversalAdditionalCameraData>()
                .renderPostProcessing = false;

            GameObject previewObject = new GameObject("Ship Parts");
            ShipPartsPreview preview = previewObject.AddComponent<ShipPartsPreview>();
            preview.BuildOnAwake = false;
            preview.Build();

            RenderTexture target = null;
            try
            {
                target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBHalf,
                    RenderTextureReadWrite.Linear);
                target.Create();
                camera.targetTexture = target;

                Bounds overview = BoundsOf(preview.gameObject);
                Shoot(camera, target, outDir, "ship-parts-overview", overview, -22f, 14f);

                for (int i = 0; i < preview.Parts.Count; i++)
                {
                    // Hide the row while one part is on its own, so a neighbour
                    // does not intrude at the frame edge.
                    for (int other = 0; other < preview.Parts.Count; other++)
                        preview.Parts[other].SetActive(other == i);

                    GameObject part = preview.Parts[i];
                    string name = "ship-part-" + Slug(part.name);
                    float yaw = part.name == "Drive Cone" ? -40f
                        : part.name == "Cargo Crate" ? -55f
                        : -25f;
                    Shoot(camera, target, outDir, name, BoundsOf(part), yaw, 16f);
                }

                Debug.Log($"ship part captures written to {outDir}");
            }
            finally
            {
                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }

                UnityEngine.Object.DestroyImmediate(previewObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static void Shoot(Camera camera, RenderTexture target, string dir,
            string name, Bounds bounds, float yaw, float pitch)
        {
            // Aim from a three-quarter view and fit the bounds' projection into
            // the frame rather than its bounding sphere, which wastes the wide
            // aspect and shrinks a long part to a speck.
            Vector3 direction = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
            Vector3 up = Vector3.Cross(direction, right);
            float verticalHalf = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float horizontalHalf = verticalHalf * camera.aspect;

            // Solve the distance each corner needs so it fits both axes. A
            // corner nearer the camera subtends more, so depth matters: use the
            // offset along the view direction, not just the bounding radius.
            float distance = 0f;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 offset = new Vector3(
                    (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (corner & 4) == 0 ? bounds.min.z : bounds.max.z) - bounds.center;
                float depth = Vector3.Dot(offset, direction);
                distance = Mathf.Max(distance,
                    Mathf.Abs(Vector3.Dot(offset, right)) / horizontalHalf - depth);
                distance = Mathf.Max(distance,
                    Mathf.Abs(Vector3.Dot(offset, up)) / verticalHalf - depth);
            }

            distance *= 1.06f;
            camera.transform.position = bounds.center - direction * distance;
            camera.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            // Light from over the camera's shoulder, so the face in view is lit.
            Shader.SetGlobalVector("_SunPosition",
                camera.transform.position + new Vector3(6f, 10f, 0f));

            camera.Render();

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D image = null;
            Texture2D png = null;
            try
            {
                image = new Texture2D(Width, Height, TextureFormat.RGBAHalf, false, true);
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();

                Color[] pixels = image.GetPixels();
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (QualitySettings.activeColorSpace == ColorSpace.Linear)
                        pixels[i] = pixels[i].gamma;
                    pixels[i].a = 1f;
                }

                png = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                png.SetPixels(pixels);
                png.Apply();
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), png.EncodeToPNG());
                Debug.Log($"wrote {name}.png");
            }
            finally
            {
                RenderTexture.active = previous;
                if (image != null) UnityEngine.Object.DestroyImmediate(image);
                if (png != null) UnityEngine.Object.DestroyImmediate(png);
            }
        }

        private static Bounds BoundsOf(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                throw new InvalidOperationException($"{root.name} has no renderers");

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static string Slug(string name) =>
            name.ToLowerInvariant().Replace(' ', '-');
    }
}
#endif
