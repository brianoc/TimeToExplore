using System.Collections;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using TimeToExplore.Core;
using TimeToExplore.Simulation;
using TimeToExplore.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace TimeToExplore.Tests.PlayMode
{
    /// <summary>
    /// Evidence for the route list, not a gate. It opens Mars's details panel
    /// through the real HUD, plots the route, and writes
    /// <c>Screenshots/route-list.png</c> (or the directory in
    /// <c>ROUTE_LIST_CAPTURE_DIR</c>) showing the fastest, cheapest, powered,
    /// sprint, and next-window rows with the fastest one selected.
    ///
    /// It carries only the <c>capture</c> category so the headless
    /// <c>tools/check.sh</c> run never starts it. Run it by hand without
    /// <c>-nographics</c>:
    /// <code>
    /// Unity -batchmode -projectPath &lt;test project&gt; -runTests \
    ///   -testPlatform PlayMode -testCategory capture -testFilter RouteListCaptureTests \
    ///   -testResults ...
    /// </code>
    /// </summary>
    [Category("capture")]
    public class RouteListCaptureTests
    {
        private const int Width = 1600;
        private const int Height = 900;

        [UnityTest]
        public IEnumerator MarsDetailsShowsTheRouteList()
        {
            yield return null;

            SolarSystemBootstrap bootstrap =
                Object.FindAnyObjectByType<SolarSystemBootstrap>();
            Assert.That(bootstrap, Is.Not.Null,
                "RuntimeInitializeOnLoad must create the bootstrap in a bare play session");

            var hud = bootstrap.GetComponent<SolarSystemHud>();
            Assert.That(hud, Is.Not.Null, "the bootstrap must add the HUD");

            bootstrap.CancelFlight();
            bootstrap.DiscardPreview();
            bootstrap.ShowHud = true;
            bootstrap.ShowLabels = true;
            bootstrap.Clock.JulianDate = bootstrap.Model.Data.startJulianDate;
            bootstrap.Clock.Paused = true;
            bootstrap.SetScaleIndex(0);
            bootstrap.ResetToGateway();
            yield return null;

            BodyRuntime mars = bootstrap.Model.Get("mars");
            bootstrap.Select(mars);
            hud.OpenDetails();
            yield return null;
            yield return null;

            Button route = ButtonNamed(hud, "RouteButton");
            Assert.That(route.interactable, Is.True);
            route.onClick.Invoke();

            yield return WaitFor(
                () => bootstrap.Flight.HasPreview && bootstrap.Trajectory.IsShowing,
                "the HUD's frame pump must publish the plotted preview");
            yield return WaitFor(() => !bootstrap.Rig.IsFramingRoute,
                "plotting must ease the camera to the whole route");
            yield return null;
            yield return null;

            Assert.That(hud.RouteListVisible, Is.True, "the panel shows the route list");
            Assert.That(hud.RouteRowCount, Is.EqualTo(5),
                "fastest, cheapest, powered, sprint, and next window");
            Assert.That(hud.RouteRowSelected(0), Is.True,
                "the fastest row is selected after a plot");
            Assert.That(SliderNamed(hud, "TimeSlider").gameObject.activeInHierarchy,
                Is.True, "the trip-time control sits below the list");

            string directory = OutputDirectory();
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "route-list.png");
            Debug.Log($"Route list capture: writing {path}");

            yield return CaptureThroughCamera(bootstrap.ViewCamera, hud, path);
            Assert.That(File.Exists(path), Is.True, "the capture must write " + path);
        }

        /// <summary>The repository's ignored <c>Screenshots/</c> folder. The
        /// test project symlinks Assets to the real checkout, so the link
        /// target names the project folder and its parent is the repository.
        /// An explicit directory wins when one is set.</summary>
        private static string OutputDirectory()
        {
            string configured = System.Environment.GetEnvironmentVariable(
                "ROUTE_LIST_CAPTURE_DIR");
            if (!string.IsNullOrEmpty(configured)) return Path.GetFullPath(configured);

            var assets = new DirectoryInfo(Application.dataPath);
            DirectoryInfo resolved = assets.Exists
                ? assets.ResolveLinkTarget(true) as DirectoryInfo
                : null;
            string assetsPath = resolved != null ? resolved.FullName : assets.FullName;
            DirectoryInfo project = Directory.GetParent(assetsPath);
            DirectoryInfo root = project?.Parent;
            return Path.Combine(root?.FullName ?? Path.GetFullPath("."), "Screenshots");
        }

        /// <summary>Render the live HUD canvas with the game camera into a
        /// texture. Batch mode has no backbuffer, so this is the path the
        /// existing captures use.</summary>
        private static IEnumerator CaptureThroughCamera(Camera camera, SolarSystemHud hud,
            string path)
        {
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

        private static IEnumerator WaitFor(System.Func<bool> condition, string message,
            float timeoutSeconds = 120f)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                if (watch.Elapsed.TotalSeconds > timeoutSeconds)
                    Assert.Fail(message);
                yield return null;
            }
        }

        private static Button ButtonNamed(SolarSystemHud hud, string name)
        {
            foreach (Button button in hud.GetComponentsInChildren<Button>(true))
            {
                if (button.gameObject.name == name) return button;
            }

            Assert.Fail("no HUD button named " + name);
            return null;
        }

        private static Slider SliderNamed(SolarSystemHud hud, string name)
        {
            foreach (Slider slider in hud.GetComponentsInChildren<Slider>(true))
            {
                if (slider.gameObject.name == name) return slider;
            }

            Assert.Fail("no HUD slider named " + name);
            return null;
        }
    }
}
