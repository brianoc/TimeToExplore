using System.Collections;
using System.IO;
using NUnit.Framework;
using TimeToExplore.Core;
using TimeToExplore.Player;
using TimeToExplore.UI;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TimeToExplore.Tests.PlayMode
{
    /// <summary>
    /// Evidence for the planet medallions: stand above the ecliptic, look down
    /// on the inner system, and write the composited HUD into
    /// <c>ICON_CAPTURE_DIR</c>. It carries only the <c>capture</c> category, so
    /// no gate starts it, and it needs a graphics device: run it without
    /// <c>-nographics</c>.
    /// </summary>
    [Category("capture")]
    public class PlanetIconCaptureTests
    {
        private const int Width = 1600;
        private const int Height = 900;

        /// <summary>One astronomical unit in metres.</summary>
        private const double AstronomicalUnitM = 1.495978707e11;

        /// <summary>How far above the ecliptic the ship stands: the frame then
        /// holds Mercury out to Mars with room for their labels.</summary>
        private const double StandoffAu = 3.2;

        /// <summary>A short camera offset, so the view is a map from above
        /// rather than an orbit around a point behind the ship.</summary>
        private const float CameraOffsetUnits = 0.01f;

        [UnityTest]
        public IEnumerator TheInnerPlanetsWearTheirMedallions()
        {
            yield return null;

            SolarSystemBootstrap bootstrap =
                Object.FindFirstObjectByType<SolarSystemBootstrap>();
            Assert.That(bootstrap, Is.Not.Null);

            var hud = bootstrap.GetComponent<SolarSystemHud>();
            Assert.That(hud, Is.Not.Null, "the bootstrap must add the HUD");

            bootstrap.CancelFlight();
            bootstrap.DiscardPreview();
            bootstrap.SetFreeFlight(false);
            bootstrap.ResetToGateway();
            bootstrap.Clock.Paused = true;

            // Stand the ship above the ecliptic, so a near-top-down view
            // spreads the inner planets across the frame instead of stacking
            // them on top of each other near the Sun.
            bootstrap.Flight.Teleport(
                new Vector3d(0.0, 0.0, StandoffAu * AstronomicalUnitM),
                bootstrap.Clock.JulianDate);
            bootstrap.ShowHud = true;
            bootstrap.ShowLabels = true;

            // Batch mode reports a 640x480 screen, and the HUD's projected
            // markers use Screen.width and Screen.height. Match the capture
            // target so the labels and icons land where the player sees them.
            Screen.SetResolution(Width, Height, false);
            yield return null;
            yield return null;
            Debug.Log($"planet icons capture: screen {Screen.width}x{Screen.height}");

            // Aim at the Sun from the ship and pull back, so the frame holds the
            // Sun and the four inner planets. The ship stays at Gateway, which
            // is the state a player actually starts in.
            Vector3d toSun = bootstrap.Model.Sun.PositionM - bootstrap.ShipPositionM;
            bootstrap.Rig.Orbit.AimAlong(toSun);
            bootstrap.Rig.Orbit.SnapDistance(CameraOffsetUnits);
            bootstrap.ViewCamera.aspect = (float)Width / Height;

            for (int frame = 0; frame < 8; frame++) yield return null;

            string dir = System.Environment.GetEnvironmentVariable("ICON_CAPTURE_DIR")
                         ?? Path.GetTempPath();
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "planet-icons.png");

            Debug.Log($"planet icons capture: {bootstrap.Rig.Orbit.DistanceUnits:F0} units, " +
                      $"yaw {bootstrap.Rig.Orbit.YawDegrees:F1}°, " +
                      $"pitch {bootstrap.Rig.Orbit.PitchDegrees:F1}°");
            yield return Capture(bootstrap.ViewCamera, hud, path);
            Assert.That(File.Exists(path), Is.True, "the capture must write " + path);
            Debug.Log("planet icons capture written to " + path);
        }

        /// <summary>
        /// Saturn's ring plane is the icon's whole identity, and the inner
        /// capture never reaches it. Stand a few AU out and look at it, so the
        /// medallion is shown at the size the player sees it.
        /// </summary>
        [UnityTest]
        public IEnumerator SaturnWearsItsRingedMedallion()
        {
            yield return null;

            SolarSystemBootstrap bootstrap =
                Object.FindFirstObjectByType<SolarSystemBootstrap>();
            Assert.That(bootstrap, Is.Not.Null);

            var hud = bootstrap.GetComponent<SolarSystemHud>();
            Assert.That(hud, Is.Not.Null, "the bootstrap must add the HUD");

            bootstrap.CancelFlight();
            bootstrap.DiscardPreview();
            bootstrap.SetFreeFlight(false);
            bootstrap.ResetToGateway();
            bootstrap.Clock.Paused = true;

            BodyRuntime saturn = bootstrap.Model.Get("saturn");
            bootstrap.Flight.Teleport(
                saturn.PositionM + new Vector3d(0.0, 0.0, 3.0 * AstronomicalUnitM),
                bootstrap.Clock.JulianDate);
            bootstrap.ShowHud = true;
            bootstrap.ShowLabels = true;

            Screen.SetResolution(Width, Height, false);
            yield return null;
            yield return null;

            bootstrap.Rig.Orbit.AimAlong(saturn.PositionM - bootstrap.ShipPositionM);
            bootstrap.Rig.Orbit.SnapDistance(CameraOffsetUnits);
            bootstrap.ViewCamera.aspect = (float)Width / Height;

            for (int frame = 0; frame < 8; frame++) yield return null;

            string dir = System.Environment.GetEnvironmentVariable("ICON_CAPTURE_DIR")
                         ?? Path.GetTempPath();
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "planet-icons-saturn.png");

            // Without the sprite the HUD silently draws a text label, and the
            // capture would still be written and still pass.
            Assert.That(Resources.Load<Sprite>("Icons/planet_saturn"), Is.Not.Null,
                "the Saturn disc sprite must import");

            yield return Capture(bootstrap.ViewCamera, hud, path);
            Assert.That(File.Exists(path), Is.True, "the capture must write " + path);
            Debug.Log("Saturn icon capture written to " + path);
        }

        /// <summary>
        /// Screenshot first; under <c>-batchmode</c> the screen capture writes
        /// nothing, so fall back to drawing the live HUD canvas through the view
        /// camera into a texture.
        /// </summary>
        private static IEnumerator Capture(Camera camera, SolarSystemHud hud, string path)
        {
            // A previous run's file would look like success and skip the
            // fallback, so clear the target first.
            if (File.Exists(path)) File.Delete(path);

            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return null;

            if (File.Exists(path)) yield break;

            Debug.Log("Planet icon capture: screen capture wrote nothing; " +
                      "rendering the canvas through the view camera");

            Canvas canvas = hud.GetComponentInChildren<Canvas>(true);
            RenderMode renderMode = canvas.renderMode;
            Camera canvasCamera = canvas.worldCamera;
            float planeDistance = canvas.planeDistance;
            RenderTexture previousTarget = camera.targetTexture;

            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            target.Create();
            Texture2D image = null;
            try
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 10f;
                camera.targetTexture = target;

                yield return null;
                yield return null;

                Debug.Log($"planet icons capture: camera {camera.pixelWidth}x{camera.pixelHeight}, " +
                          $"screen {Screen.width}x{Screen.height}, canvas {canvas.scaleFactor:F3}");

                RenderTexture.active = target;
                image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = previousTarget;
                canvas.renderMode = renderMode;
                canvas.worldCamera = canvasCamera;
                canvas.planeDistance = planeDistance;
                if (image != null) Object.Destroy(image);
                target.Release();
                Object.Destroy(target);
            }
        }
    }
}
