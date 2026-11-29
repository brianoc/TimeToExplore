using System;
using System.Collections.Generic;
using NUnit.Framework;
using TimeToExplore.Core;
using TimeToExplore.Simulation;

namespace TimeToExplore.Tests.EditMode
{
    /// <summary>
    /// The typed refusal beside the human sentence. Every family the planner
    /// can return is pinned here twice: the <see cref="CoastRefusal"/> class a
    /// search branches on, and the exact <see cref="TrajectoryPlan.InfeasibleReason"/>
    /// the HUD and the flight report still show. The routes are the probes the
    /// route-options plan recorded, built at the catalogue epoch through the
    /// same parking-orbit departure the matrix uses.
    /// </summary>
    [Category("flight")]
    public class CoastRefusalTests
    {
        private SolarSystemModel _model;
        private GravityField _gravity;
        private TripPlanner _planner;

        [SetUp]
        public void SetUp()
        {
            _model = CatalogueFixture.LoadModel();
            _gravity = FlightFixture.FullField(_model);
            _planner = new TripPlanner(_model, _gravity)
            {
                ArrivalStyle = CaptureStyle.Conic
            };
        }

        /// <summary>The matrix's departure: Earth leaves from the Gateway
        /// station, every other body from the conic parking orbit a capture
        /// parks in, phased prograde to the body's own flight.</summary>
        private ShipState Departure(string bodyId)
        {
            if (bodyId == "earth") return FlightFixture.ShipAt(_model, "gateway");

            BodyRuntime body = _model.Get(bodyId);
            _model.ComputeState(body, _model.CurrentJulianDate,
                out Vector3d bodyPosition, out Vector3d bodyVelocity);
            double radius = ParkingOrbit.ConicRadiusM(body);
            double speed = TwoBody.CircularSpeedMps(body.Gm, radius);
            Vector3d planeVelocity = bodyVelocity
                - body.PoleEcliptic * Vector3d.Dot(bodyVelocity, body.PoleEcliptic);
            Vector3d tangent = planeVelocity.SqrMagnitude > 1.0
                ? planeVelocity.Normalized
                : body.EquatorY;
            Vector3d radial = Vector3d.Cross(tangent, body.PoleEcliptic).Normalized;
            return new ShipState(_model.CurrentJulianDate,
                bodyPosition + radial * radius,
                bodyVelocity + tangent * speed);
        }

        private TrajectoryPlan Probe(string fromId, string toId, double days,
            double levelG)
        {
            _planner.BurnLevelG = levelG;
            return _planner.PlanCoastAtDuration(Departure(fromId), toId,
                days * JulianDate.SecondsPerDay);
        }

        [Test]
        public void AShortWayGeometryRefusalCarriesItsClassAngleAndSentence()
        {
            TrajectoryPlan plan = Probe("mars", "earth", 54.0, 0.3);

            TestContext.WriteLine("reason: " + plan.InfeasibleReason);
            Assert.That(plan.IsFeasible, Is.False);
            Assert.That(plan.Refusal, Is.EqualTo(CoastRefusal.ShortWayGeometry));

            double angle = plan.RefusalInfo.TransferAngleRad
                ?? throw new AssertionException("the geometry refusal carries no angle");
            Assert.That(double.IsFinite(angle), Is.True);
            Assert.That(angle, Is.EqualTo(5.7 * Math.PI / 180.0).Within(0.001));
            Assert.That(plan.RefusalInfo.AvailableSeconds, Is.Null);
            Assert.That(plan.RefusalInfo.ClimbSeconds, Is.Null);

            string expected =
                "burn-coast-burn: coast: no prograde short-way Lambert transfer " +
                $"at this trip time (transfer angle {angle * 180.0 / Math.PI:F1} deg); " +
                "the coast needs a prograde transfer short of 180 deg";
            Assert.That(plan.InfeasibleReason, Is.EqualTo(expected));
        }

        [Test]
        public void ABrakeDirectionRefusalCarriesItsClassAndSentence()
        {
            TrajectoryPlan plan = Probe("mercury", "venus", 35.0, 1.0);

            TestContext.WriteLine("reason: " + plan.InfeasibleReason);
            Assert.That(plan.IsFeasible, Is.False);
            Assert.That(plan.Refusal, Is.EqualTo(CoastRefusal.BrakeDirection));
            Assert.That(plan.InfeasibleReason, Is.EqualTo(
                "burn-coast-burn: the coast arrives slower than the target's " +
                "frame, so the crossing needs an acceleration rather than a brake"));
            Assert.That(plan.RefusalInfo.TransferAngleRad, Is.Null);
        }

        [Test]
        public void AnApproachRefusalCarriesItsClassAndSentence()
        {
            TrajectoryPlan plan = Probe("earth", "saturn", 1200.0, 1.0);

            TestContext.WriteLine("reason: " + plan.InfeasibleReason);
            Assert.That(plan.IsFeasible, Is.False);
            Assert.That(plan.Refusal, Is.EqualTo(CoastRefusal.Approach));
            Assert.That(plan.InfeasibleReason, Is.EqualTo(
                "burn-coast-burn: the approach conic cannot reach the handover " +
                "ceiling from the brake's start"));
        }

        [Test]
        public void AThrustRefusalCarriesItsClassTimesAndSentence()
        {
            // The spiral departure is the second departure model beside the
            // ballistic one; this fixture pins the ballistic refusal, so it
            // switches the fallback off.
            _planner.UseSpiralDeparture = false;
            TrajectoryPlan plan = Probe("jupiter", "earth", 400.0, 1.0);

            TestContext.WriteLine("reason: " + plan.InfeasibleReason);
            Assert.That(plan.IsFeasible, Is.False);
            Assert.That(plan.Refusal, Is.EqualTo(CoastRefusal.Thrust));

            double? available = plan.RefusalInfo.AvailableSeconds;
            double? climb = plan.RefusalInfo.ClimbSeconds;
            Assert.That(available.HasValue, Is.True, "the refusal names its time");
            Assert.That(climb.HasValue, Is.True, "and the time the climb needed");
            Assert.That(available.Value, Is.EqualTo(399.91447 * JulianDate.SecondsPerDay)
                .Within(1.0));
            Assert.That(climb.Value, Is.LessThan(available.Value),
                "the climb is the bounded break and escape, not the whole trip");

            // Jupiter's conic parking orbit is inside the drive's gravity
            // ceiling: the break never falls below the 9.7 m/s² level, so the
            // refusal names a break inside the parking orbit rather than the
            // old 1,357-turn trip cap.
            string expected =
                "burn-coast-burn: coast: the departure break stays above the " +
                "9.700 m/s² drive after 0.5 of Jupiter's parking orbit " +
                "(0.07364 d)";
            Assert.That(plan.InfeasibleReason, Is.EqualTo(expected));
        }

        [Test]
        public void ATimeBudgetRefusalCarriesItsClassAndSentence()
        {
            TrajectoryPlan plan = Probe("mars", "gateway", 30.0, 0.3);

            TestContext.WriteLine("reason: " + plan.InfeasibleReason);
            Assert.That(plan.IsFeasible, Is.False);
            Assert.That(plan.Refusal, Is.EqualTo(CoastRefusal.TimeBudget));
            Assert.That(plan.InfeasibleReason, Is.EqualTo(
                "station: burn-coast-burn: the departure burn has no coast at " +
                "this trip time"));
        }

        [Test]
        public void AThrustRefusalCarriesItsClassAndSentence()
        {
            TrajectoryPlan built = Probe("earth", "mars", 90.0, 0.3);
            Assert.That(built.IsFeasible, Is.True, built.InfeasibleReason);

            // Hand the built arcs a weaker drive: this is the planner's own
            // over-drive path, the one Reported runs before a plan leaves.
            var overDrive = new TrajectoryPlan("mars", 1.0,
                new List<PlanArc>(built.Arcs), built.DepartureState, built.ArrivalState);
            overDrive.EnsureInfeasibleReason();

            TestContext.WriteLine("reason: " + overDrive.InfeasibleReason);
            Assert.That(overDrive.IsFeasible, Is.False);
            Assert.That(overDrive.Refusal, Is.EqualTo(CoastRefusal.Thrust));
            Assert.That(overDrive.InfeasibleReason, Is.EqualTo(
                $"the departure break needs {overDrive.PeakThrustMps2:F1} m/s², " +
                "above the 1.0 m/s² drive"));
        }

        [Test]
        public void AFeasiblePlanIsNoneAndTheMarsAnchorIsUnchanged()
        {
            TrajectoryPlan plan = Probe("earth", "mars", 90.0, 0.3);

            Assert.That(plan.IsFeasible, Is.True, plan.InfeasibleReason);
            Assert.That(plan.Refusal, Is.EqualTo(CoastRefusal.None));
            Assert.That(plan.RefusalInfo.TransferAngleRad, Is.Null);
            Assert.That(plan.RefusalInfo.AvailableSeconds, Is.Null);
            Assert.That(plan.RefusalInfo.ClimbSeconds, Is.Null);

            // The fixed-duration anchor the testing notes record: 38.5411 km/s.
            Assert.That(plan.DeltaVMps / 1000.0, Is.EqualTo(38.5411).Within(1e-3));
        }
    }
}
