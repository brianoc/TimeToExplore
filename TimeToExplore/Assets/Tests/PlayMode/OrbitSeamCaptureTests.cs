using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TimeToExplore.Core;
using TimeToExplore.Rendering;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TimeToExplore.Tests.PlayMode
{
    /// <summary>
    /// Evidence for the orbit clip. The camera sits 1,000 units inside Mars's
    /// orbit near its periapsis and looks at that vertex, which is where the
    /// sampled ellipse starts and ends. The visible arc is therefore split
    /// exactly at the sample seam and in the middle of the frame: before the
    /// fix one half of the arc was dropped, and after it the whole arc is
    /// drawn. Writes <c>orbit-seam.png</c> into <c>ORBIT_CAPTURE_DIR</c>. It
    /// carries only the <c>capture</c> category, so no gate starts it, though
    /// the file still maps to <c>playmode</c> for <c>--changed</c>. It needs a
    /// graphics device.
    /// </summary>
    [Category("capture")]
    public class OrbitSeamCaptureTests
    {
        private const int Width = 1600;
        private const int Height = 900;
        private const float FrameSeconds = 1f / 60f;

        [UnityTest]
        public IEnumerator TheVisibleOrbitArcCrossesItsSeam()
        {
            yield return null;

            SolarSystemBootstrap bootstrap =
                Object.FindAnyObjectByType<SolarSystemBootstrap>();
            Assert.That(bootstrap, Is.Not.Null);

            bootstrap.CancelFlight();
            bootstrap.DiscardPreview();
            bootstrap.SetFreeFlight(false);
            bootstrap.Clock.JulianDate = bootstrap.Model.Data.startJulianDate;
            bootstrap.Clock.Paused = true;
            bootstrap.DeltaTimeSeconds = () => FrameSeconds;
            bootstrap.ShowHud = false;
            bootstrap.ShowLabels = false;
            bootstrap.Renderer.ShowOrbits = true;
            bootstrap.Renderer.ShowMoonOrbits = false;
            bootstrap.ShipMarker.SetVisible(false);
            yield return null;

            BodyRuntime mars = bootstrap.Model.Get("mars");
            Assert.That(mars, Is.Not.Null);

            // Index 0 of the ellipse is its periapsis, and index N repeats it.
            // OrbitLine samples into 161 points; its sample count is private,
            // so the literal is repeated here.
            var buffer = new Vector3d[161];
            Assert.That(bootstrap.Model.SampleOrbitWorld(mars, 160, buffer), Is.True);

            Vector3d seamM = buffer[0] - bootstrap.ShipPositionM;
            float unitsPerMeter = bootstrap.Renderer.UnitsPerMeter;
            Vector3 seam = (seamM * unitsPerMeter).ToUnity();
            float distance = seam.magnitude;

            // 1,000 units inside the periapsis, looking along the radius.
            // The orbit crosses the camera plane about 20,000 units along
            // either way, so the whole on-screen arc is in front of the camera
            // and only the seam breaks it.
            Vector3 inward = -seam.normalized;
            Camera camera = bootstrap.ViewCamera;
            camera.transform.position = seam + inward * 1_000f;
            camera.transform.rotation = Quaternion.LookRotation(seam.normalized, Vector3.up);
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 20_000_000f;

            // Refresh after moving the camera: the clip and the widths are
            // computed from the pose they are drawn with. Then leave only
            // Mars's orbit on screen, because from inside the system every
            // other planet's ring stacks into the same edge-on band.
            bootstrap.Renderer.Refresh(bootstrap.ShipPositionM,
                bootstrap.Clock.JulianDate, 1_000f);
            foreach (OrbitLine orbit in
                Object.FindObjectsByType<OrbitLine>(FindObjectsSortMode.None))
            {
                LineRenderer line = orbit.GetComponent<LineRenderer>();
                if (line != null) line.enabled = orbit.name == mars.Name + " Orbit";
            }

            string dir = Environment.GetEnvironmentVariable("ORBIT_CAPTURE_DIR")
                         ?? Path.GetTempPath();
            Directory.CreateDirectory(dir);
            Capture(camera, Path.Combine(dir, "orbit-seam.png"));
            Debug.Log($"orbit seam capture written to {dir} (seam {distance:F0} units away)");
        }

        /// <summary>Render the live camera into a linear half-float target and
        /// encode the PNG by hand, matching <c>BodyFocusCaptureTests</c>.</summary>
        private static void Capture(Camera camera, string path)
        {
            RenderTexture previousTarget = camera.targetTexture;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBHalf,
                RenderTextureReadWrite.Linear);
            target.Create();
            Texture2D image = null;
            Texture2D png = null;
            try
            {
                camera.targetTexture = target;
                camera.Render();

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = target;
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
                    File.WriteAllBytes(path, png.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = previous;
                }
            }
            finally
            {
                camera.targetTexture = previousTarget;
                if (image != null) Object.Destroy(image);
                if (png != null) Object.Destroy(png);
                target.Release();
                Object.Destroy(target);
            }
        }
    }
}
