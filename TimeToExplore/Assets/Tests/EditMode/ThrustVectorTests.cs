using NUnit.Framework;
using TimeToExplore.Core;
using TimeToExplore.Rendering;
using TimeToExplore.Simulation;
using UnityEngine;

namespace TimeToExplore.Tests.EditMode
{
    /// <summary>The thrust vector at the ship: direction, visibility, and size.</summary>
    [Category("presentation")]
    public class ThrustVectorTests
    {
        private GameObject _shipObject;
        private ShipView _ship;
        private GameObject _cameraObject;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _shipObject = new GameObject("Ship View");
            _ship = _shipObject.AddComponent<ShipView>();
            _ship.Initialise();

            _cameraObject = new GameObject("Test Camera");
            _camera = _cameraObject.AddComponent<Camera>();
            _camera.fieldOfView = 60f;
            _cameraObject.transform.position = new Vector3(0f, 0f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_cameraObject);
            Object.DestroyImmediate(_shipObject);
        }

        [Test]
        public void TheFlightViewKeepsTheMarkerFramedWhenTheChasePullsBack()
        {
            _cameraObject.transform.position = new Vector3(0f, 0f, 5f);
            var velocity = new Vector3d(1.0, 0.0, 0.0);

            _ship.SetFlightView(true);
            _ship.Refresh(_camera, ThrustCommand.None, velocity, 0.0);
            Assert.That(_ship.CurrentMarkerPixels,
                Is.EqualTo(ShipView.CloseMarkerPixels),
                "the chase keeps its subject even when pulled back");

            _ship.SetFlightView(false);
            _ship.Refresh(_camera, ThrustCommand.None, velocity, 0.0);
            Assert.That(_ship.CurrentMarkerPixels, Is.EqualTo(ShipView.MarkerPixels),
                "the ordinary orrery view returns to the small marker");
        }

        [Test]
        public void TheMarkerPointsAlongTheDirectionOfTravel()
        {
            var velocity = new Vector3d(1.0, 2.0, -3.0).Normalized;
            _ship.Refresh(_camera, ThrustCommand.None, velocity, 0.0);

            Assert.That(Vector3.Dot(_ship.MarkerDirection, velocity.ToUnity()),
                Is.GreaterThan(0.999f),
                "the capsule's long axis follows the ship, not the screen");
        }

        [Test]
        public void TheMarkerGrowsWhenTheCameraIsClose()
        {
            Assert.That(ShipView.MarkerPixelsAt(1f), Is.EqualTo(ShipView.MarkerPixels));
            Assert.That(ShipView.MarkerPixelsAt(ShipView.CloseMarkerDistanceUnits),
                Is.EqualTo(ShipView.MarkerPixels));
            Assert.That(ShipView.MarkerPixelsAt(
                    TimeToExplore.Player.OrbitCamera.MinDistanceUnits),
                Is.EqualTo(ShipView.CloseMarkerPixels));
            Assert.That(ShipView.MarkerPixelsAt(0.02f),
                Is.InRange(40f, 52f), "a close zoom makes the ship the subject");
        }

        [Test]
        public void TheArrowPointsAlongTheThrustNotTheVelocity()
        {
            // Ecliptic north is Unity +Y; ecliptic +Y is Unity -Z.
            var thrust = new Vector3d(0.0, 0.0, 1.0);
            var velocity = new Vector3d(0.0, 1.0, 0.0);

            _ship.Refresh(_camera, new ThrustCommand(thrust), velocity, 1.0);

            Assert.That(_ship.ThrustArrowVisible, Is.True);
            Assert.That(Vector3.Dot(_ship.ThrustArrowDirection, thrust.Normalized.ToUnity()),
                Is.GreaterThan(0.999f), "the arrow follows the commanded acceleration");
            Assert.That(Vector3.Dot(_ship.ThrustArrowDirection, velocity.Normalized.ToUnity()),
                Is.LessThan(0.01f), "a retrograde thrust must not follow the velocity");
        }

        [Test]
        public void TheArrowHidesWhenTheDriveIsOff()
        {
            _ship.Refresh(_camera, ThrustCommand.None, new Vector3d(0.0, 1.0, 0.0), 0.0);

            Assert.That(_ship.ThrustArrowVisible, Is.False);
        }

        [Test]
        public void AThrustBelowTheThresholdDoesNotDrawTheArrow()
        {
            var tiny = new Vector3d(ShipView.MinimumThrustMps2 * 0.9, 0.0, 0.0);

            _ship.Refresh(_camera, new ThrustCommand(tiny), Vector3d.Zero, 1.0);

            Assert.That(_ship.ThrustArrowVisible, Is.False);
        }

        [Test]
        public void AThrustWithNoThrottleDoesNotDrawTheArrow()
        {
            var thrust = new ThrustCommand(new Vector3d(1.0, 0.0, 0.0));

            _ship.Refresh(_camera, thrust, Vector3d.Zero, 0.0);

            Assert.That(_ship.ThrustArrowVisible, Is.False,
                "a command with no drive share draws nothing");
            Assert.That(_ship.ThrustArrowFraction, Is.Zero);

            _ship.Refresh(_camera, thrust, Vector3d.Zero, double.NaN);
            Assert.That(_ship.ThrustArrowVisible, Is.False,
                "a malformed drive share draws nothing");
            Assert.That(_ship.ThrustArrowFraction, Is.Zero);
        }

        [Test]
        public void TheArrowKeepsAFixedApparentLengthAtFullThrottle()
        {
            var thrust = new ThrustCommand(new Vector3d(1.0, 0.0, 0.0));

            _cameraObject.transform.position = new Vector3(0f, 0f, 5f);
            _ship.Refresh(_camera, thrust, Vector3d.Zero, 1.0);
            float near = _ship.ThrustArrowLength;

            _cameraObject.transform.position = new Vector3(0f, 0f, 10f);
            _ship.Refresh(_camera, thrust, Vector3d.Zero, 1.0);
            float far = _ship.ThrustArrowLength;

            Assert.That(near, Is.GreaterThan(0f));
            Assert.That(far, Is.EqualTo(near * 2f).Within(near * 1e-3f),
                "twice the camera distance is twice the world length for the same pixels");
        }

        [Test]
        public void TheArrowLengthFollowsTheThrottle()
        {
            var thrust = new ThrustCommand(new Vector3d(1.0, 0.0, 0.0));

            _ship.Refresh(_camera, thrust, Vector3d.Zero, 1.0);
            float full = _ship.ThrustArrowLength;

            _ship.Refresh(_camera, thrust, Vector3d.Zero, 0.3);
            Assert.That(_ship.ThrustArrowFraction, Is.EqualTo(0.3f).Within(1e-5f));
            Assert.That(_ship.ThrustArrowLength, Is.EqualTo(full * 0.3f).Within(full * 1e-3f),
                "a 30% departure break draws a 30% arrow");

            _ship.Refresh(_camera, thrust, Vector3d.Zero, 0.75);
            Assert.That(_ship.ThrustArrowLength, Is.EqualTo(full * 0.75f).Within(full * 1e-3f),
                "the arrow is a fraction of the command, not a fixed length");
        }

        [Test]
        public void TheCoastTrimShrinksTheArrowBelowAPixel()
        {
            // A Mars coast's third-body trim measures about 0.01 m/s² on a
            // 9.7 m/s² drive. The arrow stays active above the threshold, but
            // the throttle-scaled length is a fraction of a pixel.
            const double trimMps2 = 0.01;
            const double driveMps2 = 9.7;
            var thrust = new ThrustCommand(new Vector3d(trimMps2, 0.0, 0.0));

            _ship.Refresh(_camera, thrust, Vector3d.Zero, trimMps2 / driveMps2);

            Assert.That(_ship.ThrustArrowVisible, Is.True);
            Assert.That(_ship.ThrustArrowFraction, Is.LessThan(0.002f));
            float viewportHeight = _camera.pixelHeight > 0 ? _camera.pixelHeight : Screen.height;
            float pixels = LineWidth.PixelsAt(_ship.ThrustArrowLength, 5f,
                _camera.fieldOfView, Mathf.Max(1f, viewportHeight));
            Assert.That(pixels, Is.LessThan(0.2f),
                "the coast trim no longer draws a full-length arrow");
        }

        [Test]
        public void APartialArrowStartsAtTheCapsuleEdge()
        {
            var thrust = new ThrustCommand(new Vector3d(1.0, 0.0, 0.0));
            _ship.SetFlightView(true);
            _cameraObject.transform.position = new Vector3(0f, 0f, 0.02f);

            _ship.Refresh(_camera, thrust, Vector3d.Zero, 0.3);

            float length = _ship.ThrustArrowLength;
            Assert.That(_ship.ThrustArrowStandoff, Is.GreaterThan(
                    length * ShipView.ArrowStandoffFraction),
                "a short arrow starts at the capsule's edge, not inside it");

            Assert.That(_ship.ThrustArrowStandoff,
                Is.EqualTo(_ship.MarkerScaleUnits).Within(_ship.MarkerScaleUnits * 1e-3f),
                "the tail sits on the marker's own half-height");
        }

        [Test]
        public void TheArrowReturnsWhenTheShipIsVisibleAgain()
        {
            var thrust = new ThrustCommand(new Vector3d(1.0, 0.0, 0.0));
            _ship.Refresh(_camera, thrust, Vector3d.Zero, 1.0);
            Assert.That(_ship.ThrustArrowVisible, Is.True);

            _ship.SetVisible(false);
            Assert.That(_ship.ThrustArrowVisible, Is.False);

            _ship.SetVisible(true);
            Assert.That(_ship.ThrustArrowVisible, Is.True,
                "the arrow comes back with the marker");
        }
    }
}
