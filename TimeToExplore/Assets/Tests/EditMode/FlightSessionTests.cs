using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using NUnit.Framework;
using TimeToExplore.Core;
using TimeToExplore.Simulation;
using TimeToExplore.UI;

namespace TimeToExplore.Tests.EditMode
{
    /// <summary>
    /// The scene's flight loop, verified without a scene: place the ship, plan,
    /// advance by dates, arrive, and hold the orbit. These are the milestone-2
    /// acceptance tests behind the Go To button.
    /// </summary>
    [Category("deep")]
    public class FlightSessionTests
    {
        private SolarSystemModel _model;
        private GravityField _gravity;
        private TripPlanner _planner;
        private FlightSession _session;
        private double _epoch;

        [SetUp]
        public void SetUp()
        {
            _model = CatalogueFixture.LoadModel();
            _gravity = FlightFixture.FullField(_model);
            _planner = new TripPlanner(_model, _gravity);
            _session = new FlightSession(_model, _gravity, _planner);
            _epoch = _model.CurrentJulianDate;
            _session.PlaceAt("gateway", _epoch);
        }

        [TearDown]
        public void TearDown()
        {
            // A retime test starts the worker; every test ends without a thread.
            _session?.Dispose();
        }

        [Test]
        public void ShipStartsAtGatewayInTheGatewayState()
        {
            _model.ComputeState(_model.Get("gateway"), _epoch,
                out Vector3d position, out Vector3d velocity);

            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
            Assert.That(_session.State.JulianDate, Is.EqualTo(_epoch));
            Assert.That(Vector3d.Distance(_session.State.PositionM, position), Is.LessThan(1e-6));
            Assert.That((_session.State.VelocityMps - velocity).Magnitude, Is.LessThan(1e-9));
        }

        [Test]
        public void BeginFliesTheMarsFullBlastMinimumAndStartsFlying()
        {
            TrajectoryPlan plan = _session.Begin("mars", _epoch);

            TestContext.WriteLine($"mars begin: {plan.FlightTimeDays:F5} d, " +
                                  $"{plan.DeltaVMps / 1000.0:F0} km/s, " +
                                  $"{plan.PropellantKg / 1000.0:F1} t, " +
                                  $"peak {plan.PeakThrustMps2:F2} m/s²");

            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying));
            Assert.That(plan.IsFeasible, Is.True);
            Assert.That(plan.TargetId, Is.EqualTo("mars"));
            Assert.That(plan.Arcs.Count, Is.EqualTo(7),
                "the full-blast crossing is break, escape, departure burn, brake, and the capture chain");
            Assert.That(plan.FlightTimeDays, Is.EqualTo(6.66965).Within(0.001),
                "Begin flies the preview's full-blast minimum");
            Assert.That(plan.DeltaVMps / 1000.0, Is.EqualTo(1538.1).Within(2.0));
            Assert.That(plan.PropellantKg / 1000.0, Is.EqualTo(166.3).Within(0.5),
                "the crossing's delta-v implies 166.3 t of propellant");
            Assert.That(plan.Arcs.Any(arc => arc.Phase == FlightPhase.Cruise && arc.IsCoast),
                Is.False, "the full-blast crossing has no cruise coast");
            Assert.That(plan.Arcs[0].Phase, Is.EqualTo(FlightPhase.Departure));
            Assert.That(plan.Arcs[1].Phase, Is.EqualTo(FlightPhase.Escape));
            Assert.That(plan.Arcs[2].Phase, Is.EqualTo(FlightPhase.Cruise));
            Assert.That(plan.Arcs[2].IsFiniteBurn, Is.True);
            Assert.That(plan.Arcs[3].IsFiniteBurn, Is.True, "the brake");
            Assert.That(plan.Arcs[plan.Arcs.Count - 1].Phase,
                Is.EqualTo(FlightPhase.Parking));
            Assert.That(_session.Phase, Is.EqualTo(FlightPhase.Departure));

            // Thrust is zero at the seam by construction, so measure it once the
            // ship is a little way into the departure arc.
            _session.Advance(plan.DepartureJulianDate + 0.002, 50_000);
            Assert.That(_session.CurrentThrust.MagnitudeMps2, Is.GreaterThan(0.0));
        }

        /// <summary>
        /// The acceptance that ties Begin to the preview: at Mercury 1 g the
        /// trip-time window's minimum is the full-blast zero-coast crossing, so
        /// pressing Begin must fly that plan — with its no-coast seam — and the
        /// autopilot must reach the arrival state, not merely build the arcs.
        /// </summary>
        [Test]
        public void BeginningAtTheFullBlastMinimumFliesThePreviewedPlan()
        {
            _session.BurnLevelG = 1.0;
            _session.Plot("mercury", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            TrajectoryPlan preview = _session.SetPreviewDuration(minimum);

            TestContext.WriteLine($"preview minimum {minimum / JulianDate.SecondsPerDay:F6} d");

            Assert.That(minimum / JulianDate.SecondsPerDay,
                Is.EqualTo(3.22822).Within(0.001),
                "the window's minimum is the full-blast crossing");
            Assert.That(preview.Arcs.Any(arc => arc.Phase == FlightPhase.Cruise && arc.IsCoast),
                Is.False);

            TrajectoryPlan plan = _session.Begin("mercury", _epoch);

            Assert.That(_session.HasPreview, Is.False, "Begin consumes the preview");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying));
            Assert.That(plan.FlightTimeSeconds, Is.EqualTo(minimum).Within(1e-6),
                "the flight is the plan the preview drew");
            Assert.That(plan.FlightTimeDays, Is.EqualTo(3.22822).Within(0.001));
            Assert.That(plan.Arcs.Count, Is.EqualTo(7));
            Assert.That(plan.Arcs[0].Phase, Is.EqualTo(FlightPhase.Departure));
            Assert.That(plan.Arcs[1].Phase, Is.EqualTo(FlightPhase.Escape));
            Assert.That(plan.Arcs[2].IsFiniteBurn, Is.True, "the departure burn");
            Assert.That(plan.Arcs[3].IsFiniteBurn, Is.True, "the brake");
            Assert.That(plan.Arcs.Any(arc => arc.Phase == FlightPhase.Cruise && arc.IsCoast),
                Is.False, "the full-blast minimum has no cruise coast");
            Assert.That(plan.Arcs[plan.Arcs.Count - 1].Phase,
                Is.EqualTo(FlightPhase.Parking));

            FlightStep step = _session.Advance(plan.ArrivalJulianDate, 200_000);
            double positionError = Vector3d.Distance(_session.State.PositionM,
                plan.ArrivalState.PositionM);
            double velocityError = (_session.State.VelocityMps - plan.ArrivalState.VelocityMps)
                .Magnitude;
            TestContext.WriteLine($"coast-floor flight arrived {JulianDate.Format(step.ReachedJulianDate)}, " +
                                  $"{positionError:F1} m, {velocityError:F4} m/s, " +
                                  $"{step.Substeps} substeps");

            Assert.That(step.CollisionDetected, Is.False);
            Assert.That(step.BudgetExhausted, Is.False);
            Assert.That(step.Arrived, Is.True);
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Arrived));
            Assert.That(positionError, Is.LessThan(10_000.0), "within 10 km of the arrival state");
            Assert.That(velocityError, Is.LessThan(10.0), "within 10 m/s of the arrival state");
        }

        [Test]
        public void AdvancingToTheArrivalDateArrivesMatchedOnTheParkingOrbit()
        {
            TrajectoryPlan plan = _session.Begin("mars", _epoch);

            FlightStep step = _session.Advance(plan.ArrivalJulianDate, 50_000);

            TestContext.WriteLine($"arrived at {JulianDate.Format(step.ReachedJulianDate)}, " +
                                  $"{step.Substeps} substeps");

            Assert.That(step.CollisionDetected, Is.False);
            Assert.That(step.BudgetExhausted, Is.False);
            Assert.That(step.Arrived, Is.True);
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Arrived));
            Assert.That(_session.ArrivedJulianDate,
                Is.EqualTo(plan.ArrivalJulianDate).Within(1e-6));

            double positionError = Vector3d.Distance(_session.State.PositionM,
                plan.ArrivalState.PositionM);
            double velocityError = (_session.State.VelocityMps - plan.ArrivalState.VelocityMps)
                .Magnitude;
            TestContext.WriteLine($"arrival error {positionError:F1} m, {velocityError:F4} m/s");

            Assert.That(positionError, Is.LessThan(10_000.0), "within 10 km of the orbit");
            Assert.That(velocityError, Is.LessThan(10.0), "within 10 m/s of the orbit");
        }

        /// <summary>
        /// A station is a valid <c>PlaceAt</c> target: the ship starts in the
        /// station's own <see cref="SolarSystemModel.ComputeState"/> state, so a
        /// ship parked at Ares Junction is a legitimate departure for a Go To.
        /// </summary>
        [Test]
        public void PlaceAtAStationSeedsTheShipInTheStationsOwnState()
        {
            foreach (string id in new[]
                     {
                         "gateway", "ares_junction", "helios_watch", "nyx_anchor",
                         "jovian_yard", "titan_reach"
                     })
            {
                _session.PlaceAt(id, _epoch);
                _model.ComputeState(_model.Get(id), _epoch,
                    out Vector3d position, out Vector3d velocity);

                Assert.That(Vector3d.Distance(_session.State.PositionM, position),
                    Is.LessThan(1e-6), id);
                Assert.That((_session.State.VelocityMps - velocity).Magnitude,
                    Is.LessThan(1e-9), id);
                Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle), id);
            }
        }

        /// <summary>
        /// A plot to a station produces the hold-point rendezvous: a feasible
        /// plan with a trip-time window, no capture entry radius and no inbound
        /// fall, and an arrival state on the station's 500 m hold point with the
        /// station's velocity. The preview never moves the ship.
        /// </summary>
        [Test]
        public void PlottingAStationReturnsAFeasibleHoldPreview()
        {
            _session.PlaceAt("ares_junction", _epoch);
            ShipState before = _session.State;

            TrajectoryPlan preview = _session.Plot("gateway", _epoch);

            Assert.That(_session.HasPreview, Is.True);
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
            Assert.That(preview.IsFeasible, Is.True, preview.InfeasibleReason);
            Assert.That(preview.TargetId, Is.EqualTo("gateway"));
            Assert.That(preview.Arcs.Count, Is.EqualTo(3),
                "no climb: cruise burn, coast, velocity match");
            Assert.That(preview.Arcs[preview.Arcs.Count - 1].Phase,
                Is.EqualTo(FlightPhase.Capture));
            Assert.That(preview.Arcs[preview.Arcs.Count - 1].IsFiniteBurn, Is.True);
            Assert.That(preview.Arcs.Any(arc =>
                    arc.Phase == FlightPhase.Approach || arc.Phase == FlightPhase.Parking),
                Is.False, "a station has no approach or parking orbit");
            Assert.That(preview.CaptureEntryRadiusM, Is.EqualTo(0.0));
            Assert.That(preview.CaptureInboundSeconds, Is.EqualTo(0.0));

            _model.ComputeState(_model.Get("gateway"), preview.ArrivalJulianDate,
                out Vector3d stationPosition, out Vector3d stationVelocity);
            Vector3d hold = stationPosition
                            - stationVelocity.Normalized * TripPlanner.StationHoldDistanceM;
            Assert.That(Vector3d.Distance(preview.ArrivalState.PositionM, hold),
                Is.LessThan(1.0), "the arrival state is the hold point");
            Assert.That((preview.ArrivalState.VelocityMps - stationVelocity).Magnitude,
                Is.LessThan(1e-3), "the arrival velocity matches the station's");

            Assert.That(_session.PreviewMinimumSeconds, Is.GreaterThan(0.0));
            Assert.That(_session.PreviewMaximumSeconds,
                Is.GreaterThanOrEqualTo(_session.PreviewMinimumSeconds));
            Assert.That(Vector3d.Distance(_session.State.PositionM, before.PositionM),
                Is.Zero, "a preview never moves the ship");
        }

        /// <summary>
        /// The station's 3× trip-time window. From a Mars 300 km equatorial orbit
        /// to Gateway the minimum is <see cref="TripPlanner.PlanFastest"/>'s coast
        /// floor — for a station that is the split-aware floor, not a burn-only
        /// crossing — and the maximum is the planner's 3× cap, because the cap
        /// itself is feasible. The class is a deep sweep; this case is one floor
        /// build and one cap probe, so it is also tagged flight and runs in the
        /// fast gate.
        /// </summary>
        [Test]
        [Category("flight")]
        public void TheStationWindowIsTheSplitAwareFloorAndThreeTimesIt()
        {
            _session.Place(FlightFixture.ShipInEquatorialOrbit(_model, "mars", 300e3));

            TrajectoryPlan preview = _session.Plot("gateway", _epoch);
            double minimumDays = _session.PreviewMinimumSeconds / JulianDate.SecondsPerDay;
            double maximumDays = _session.PreviewMaximumSeconds / JulianDate.SecondsPerDay;

            TestContext.WriteLine($"mars 300 km → gateway window " +
                                  $"{minimumDays:F5}–{maximumDays:F5} d, " +
                                  $"{preview.DeltaVMps / 1000.0:F4} km/s, " +
                                  $"{preview.Arcs.Count} arcs");

            Assert.That(preview.IsFeasible, Is.True, preview.InfeasibleReason);
            Assert.That(preview.TargetId, Is.EqualTo("gateway"));
            Assert.That(preview.FlightTimeSeconds,
                Is.EqualTo(_session.PreviewStartSeconds)
                    .Within(0.5 * (maximumDays - minimumDays)
                        / (SolarSystemHud.TimeSliderSteps - 1)
                        * JulianDate.SecondsPerDay),
                "the plotted preview is the plot's start trip");
            Assert.That(minimumDays, Is.EqualTo(54.36495).Within(0.01),
                "a station's nav minimum is the split-aware coast floor");
            Assert.That(maximumDays, Is.EqualTo(163.09485).Within(0.03),
                "the window ends at three times the floor");
            Assert.That(maximumDays,
                Is.EqualTo(minimumDays * TripPlanner.MaxDurationScale).Within(1e-9),
                "the cap itself is feasible, so the window is exactly 3×");
            Assert.That(preview.Arcs.Count, Is.EqualTo(5),
                "break, escape, departure burn, coast, velocity match");
            Assert.That(preview.Arcs[preview.Arcs.Count - 1].Phase,
                Is.EqualTo(FlightPhase.Capture));
            Assert.That(preview.Arcs.Any(arc =>
                    arc.Phase == FlightPhase.Cruise && arc.IsCoast),
                Is.True, "the split floor keeps a cruise coast");
        }

        /// <summary>
        /// The trip-time window asks the coast profile for its slow end. Every
        /// probe starts at the coast floor and moves slower, so the short-coast
        /// gap is behind it and the rescue has nothing to fill. Venus → Earth is
        /// the case that exposed the cost: its 41.99559-day cap is refused, the
        /// slow end sits at 22.31016 d, and before this rule each refused probe
        /// also paid the rescue's burn-only moving-target solve.
        /// </summary>
        [Test]
        public void TheWindowProbesTheCoastProfileWithoutTheShortCoastRescue()
        {
            _planner.BurnLevelG = 1.0;
            _session.Place(VenusConicParkingOrbit());

            TrajectoryPlan preview = _planner.PlanFastest(_session.State, "earth",
                out TrajectoryPlan coastFloor);
            Assert.That(preview.IsFeasible, Is.True, preview.InfeasibleReason);
            Assert.That(coastFloor.IsFeasible, Is.True, coastFloor.InfeasibleReason);

            var metrics = new PlanMetrics();
            _planner.Metrics = metrics;
            metrics.Reset();
            double maximum;
            try
            {
                maximum = _session.MaximumPreviewSeconds("earth",
                    coastFloor.FlightTimeSeconds, _planner, _session.State);
            }
            finally
            {
                _planner.Metrics = null;
            }

            double maximumDays = maximum / JulianDate.SecondsPerDay;
            TestContext.WriteLine($"venus → earth window max {maximumDays:F5} d, " +
                                  $"{metrics.BuildsCertified} certified builds, " +
                                  $"{metrics.BurnOnlyBuilds} burn-only builds");

            Assert.That(maximumDays, Is.EqualTo(22.31016).Within(0.05),
                "the slow end is the coast profile's own limit");
            Assert.That(metrics.BuildsCertified,
                Is.EqualTo(1 + FlightSession.WindowProbes),
                "the refused cap and the six bisection probes are coast builds");
            Assert.That(metrics.BurnOnlyBuilds, Is.Zero,
                "the window probe never enters the short-coast rescue");
        }

        /// <summary>
        /// Begin a station trip and fly it through <see cref="FlightSession.Advance"/>.
        /// Ares Junction to Gateway is the measured 54.16210-day, three-arc
        /// rendezvous, and the session reaches the hold state with no parking
        /// capture: the terminal arc is the finite velocity match and the status
        /// is <see cref="FlightStatus.Arrived"/>.
        ///
        /// The arrival is the plan's hold contract, not a looser tracked one:
        /// the match arc carries a finer integrator hint
        /// (<see cref="TripPlanner.StationMatchStepSamples"/>) so its own
        /// truncation stays well inside the contract, and the arrival step keeps
        /// the terminal burn's final RK4 stage (<see cref="FlightSession"/>'s
        /// thrust gate) — without that stage the tracked match loses h/6 of the
        /// command and misses by tenths of a metre per second. Every other arc
        /// keeps the default cost.
        /// </summary>
        [Test]
        public void BeginningAStationTripArrivesOnTheHoldState()
        {
            _session.PlaceAt("ares_junction", _epoch);
            TrajectoryPlan plan = _session.Begin("gateway", _epoch);

            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying));
            Assert.That(_session.HasPreview, Is.False);
            Assert.That(plan.IsFeasible, Is.True, plan.InfeasibleReason);
            Assert.That(plan.TargetId, Is.EqualTo("gateway"));
            Assert.That(plan.Arcs.Count, Is.EqualTo(3));
            Assert.That(plan.Arcs.Any(arc =>
                    arc.Phase == FlightPhase.Approach || arc.Phase == FlightPhase.Parking),
                Is.False, "a station has no parking capture to fall into");

            PlanArc match = plan.Arcs[plan.Arcs.Count - 1];
            Assert.That(match.Phase, Is.EqualTo(FlightPhase.Capture));
            Assert.That(match.IsFiniteBurn, Is.True);
            Assert.That(match.SuggestedMaxStepSeconds, Is.LessThan(
                    match.DurationSeconds / 250.0),
                "the terminal match carries the finer station step policy");
            Assert.That(match.SuggestedMaxStepSeconds,
                Is.EqualTo(Math.Clamp(match.DurationSeconds / TripPlanner.StationMatchStepSamples,
                    0.5, 600.0)).Within(1e-9));

            FlightStep step = _session.Advance(plan.ArrivalJulianDate, 50_000);

            Assert.That(step.Arrived, Is.True);
            Assert.That(step.BudgetExhausted, Is.False);
            Assert.That(step.CollisionDetected, Is.False);
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Arrived));
            Assert.That(_session.ArrivedJulianDate,
                Is.EqualTo(plan.ArrivalJulianDate).Within(1e-6));

            double positionError = Vector3d.Distance(_session.State.PositionM,
                plan.ArrivalState.PositionM);
            double velocityError = (_session.State.VelocityMps - plan.ArrivalState.VelocityMps)
                .Magnitude;
            TestContext.WriteLine($"station arrival error {positionError:F4} m, " +
                                  $"{velocityError:E4} m/s, {step.Substeps} substeps, " +
                                  $"match hint {match.SuggestedMaxStepSeconds:F2} s");

            _model.ComputeState(_model.Get("gateway"), plan.ArrivalJulianDate,
                out Vector3d stationPosition, out Vector3d stationVelocity);
            Vector3d hold = stationPosition
                            - stationVelocity.Normalized * TripPlanner.StationHoldDistanceM;
            TestContext.WriteLine($"tracked hold error " +
                $"{Vector3d.Distance(_session.State.PositionM, hold):F4} m, " +
                $"{(_session.State.VelocityMps - stationVelocity).Magnitude:E4} m/s");

            Assert.That(positionError, Is.LessThan(1.0), "the tracked hold point, in metres");
            Assert.That(velocityError, Is.LessThan(1e-3),
                "the tracked match, within a millimetre per second");
            Assert.That(plan.ArrivalState.VelocityMps, Is.EqualTo(stationVelocity)
                .Within(1e-3), "the plan's own hold state matches the station");
            Assert.That(_session.CurrentThrust.IsActive, Is.False, "the drive is off");
        }

        /// <summary>
        /// At a giant the zero-coast crossing does not win, so PlanFastest
        /// returns the coast floor and Begin must fly that: the same rule, the
        /// other branch.
        /// </summary>
        [Test]
        public void BeginningAtACoastFloorTargetFliesTheCoastFloor()
        {
            ShipState departure = _session.State.WithJulianDate(_epoch);
            TrajectoryPlan coastFloor = _planner.Plan(departure, "uranus");

            _session.Plot("uranus", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            TrajectoryPlan preview = _session.SetPreviewDuration(minimum);

            TestContext.WriteLine($"uranus coast floor {coastFloor.FlightTimeDays:F5} d, " +
                                  $"preview minimum {minimum / JulianDate.SecondsPerDay:F5} d");

            Assert.That(preview, Is.SameAs(_session.Preview));
            Assert.That(minimum, Is.EqualTo(coastFloor.FlightTimeSeconds).Within(1e-6),
                "the giant's minimum is the coast floor, not a burn-only crossing");

            TrajectoryPlan plan = _session.Begin("uranus", _epoch);

            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying));
            Assert.That(plan.FlightTimeSeconds, Is.EqualTo(minimum).Within(1e-6),
                "Begin flies the coast floor the preview showed");
            Assert.That(plan.Arcs.Any(arc => arc.Phase == FlightPhase.Cruise && arc.IsCoast),
                Is.True, "the coast floor has a cruise coast");
        }

        [Test]
        public void TheSessionArrivalStyleReachesThePlanner()
        {
            Assert.That(_session.ArrivalStyle, Is.EqualTo(CaptureStyle.Conic));

            TrajectoryPlan plan = _session.Begin("mars", _epoch);

            Assert.That(plan.Arcs.Count, Is.EqualTo(7));
            Assert.That(plan.Arcs[2].IsFiniteBurn, Is.True);
            Assert.That(plan.Arcs[plan.Arcs.Count - 1].Phase,
                Is.EqualTo(FlightPhase.Parking));
        }

        [Test]
        public void ChangingTheArrivalStyleRebuildsThePreviewAndLeavesTheShipStill()
        {
            TrajectoryPlan conic = _session.Plot("mars", _epoch);
            double conicTrip = _session.PreviewDurationSeconds;
            ShipState before = _session.State;

            _session.SetArrivalStyle(CaptureStyle.FiniteBurn);
            TrajectoryPlan hybrid = WaitForPublishedPreview();

            Assert.That(_session.ArrivalStyle, Is.EqualTo(CaptureStyle.FiniteBurn));
            Assert.That(_session.Preview, Is.SameAs(hybrid), "the rebuilt plan is published");
            Assert.That(hybrid, Is.Not.SameAs(conic), "the preview is rebuilt, not relabelled");
            Assert.That(hybrid.TargetId, Is.EqualTo("mars"));
            Assert.That(hybrid.Arcs.Any(arc => arc.Phase == FlightPhase.Coast), Is.True);
            Assert.That(hybrid.Arcs.Any(arc => arc.Phase == FlightPhase.Parking), Is.True);
            Assert.That(hybrid.Arcs.Any(arc => arc.IsFiniteBurn), Is.True);
            Assert.That(_session.PreviewMinimumSeconds, Is.GreaterThan(0.0));
            Assert.That(_session.PreviewMinimumSeconds,
                Is.LessThanOrEqualTo(_session.PreviewDurationSeconds + 1e-3),
                "the trip-time window is the new style's fastest plan");
            double rebuildStep = (_session.PreviewMaximumSeconds
                                  - _session.PreviewMinimumSeconds)
                                 / (SolarSystemHud.TimeSliderSteps - 1);
            Assert.That(_session.PreviewDurationSeconds,
                Is.EqualTo(conicTrip).Within(0.5 * rebuildStep),
                "the rebuild keeps the player's trip time inside the new window");
            Assert.That(_session.PreviewJulianDate, Is.EqualTo(_epoch));
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
            Assert.That(_session.State.JulianDate, Is.EqualTo(before.JulianDate));
            Assert.That(Vector3d.Distance(_session.State.PositionM, before.PositionM), Is.Zero,
                "changing the arrival style never moves the ship");

            _session.SetArrivalStyle(CaptureStyle.Conic);
            TrajectoryPlan back = WaitForPublishedPreview();

            Assert.That(_session.ArrivalStyle, Is.EqualTo(CaptureStyle.Conic));
            Assert.That(back.Arcs.Count, Is.EqualTo(8),
                "the conic capture is back, at the player's kept trip time");
            Assert.That(back.Arcs[back.Arcs.Count - 1].Phase,
                Is.EqualTo(FlightPhase.Parking));
        }

        // --- The background preview planner ------------------------------------

        /// <summary>The test-side equivalent of the HUD's per-frame pump for the
        /// plot pipeline: wait for the worker's plan and publish it on this
        /// thread.</summary>
        private TrajectoryPlan WaitForPublishedPreview()
        {
            TrajectoryPlan published = null;
            WaitUntil(() => _session.TryApplyCompletedPreview(out published),
                "no preview was published");
            return published;
        }

        [Test]
        public void ThePreviewMinimumIsTheFullBlastCrossing()
        {
            _session.BurnLevelG = 1.0;
            var watch = Stopwatch.StartNew();
            TrajectoryPlan preview = _session.Plot("mercury", _epoch);
            watch.Stop();

            ShipState departure = _session.State.WithJulianDate(_epoch);
            TrajectoryPlan fastest = _planner.PlanFastest(departure, "mercury");
            TrajectoryPlan coastFloor = _planner.Plan(departure, "mercury");

            TestContext.WriteLine(
                $"preview minimum {_session.PreviewMinimumSeconds / JulianDate.SecondsPerDay:F5} d, " +
                $"fastest {fastest.FlightTimeDays:F5} d, " +
                $"coast floor {coastFloor.FlightTimeDays:F5} d, " +
                $"plot {watch.Elapsed.TotalSeconds:F2} s");

            Assert.That(preview, Is.SameAs(_session.Preview));
            Assert.That(_session.PreviewMinimumSeconds,
                Is.EqualTo(fastest.FlightTimeSeconds).Within(1e-6),
                "the minimum is the planner's fastest plan");
            Assert.That(fastest.FlightTimeSeconds,
                Is.LessThan(coastFloor.FlightTimeSeconds),
                "the full-blast crossing beats the coast floor");
            Assert.That(preview.FlightTimeSeconds,
                Is.EqualTo(_session.PreviewStartSeconds)
                    .Within(0.5 * (_session.PreviewMaximumSeconds
                                   - _session.PreviewMinimumSeconds)
                        / (SolarSystemHud.TimeSliderSteps - 1)),
                "the plot publishes its start trip, eight steps above the minimum");
            Assert.That(_session.PreviewStartSeconds,
                Is.GreaterThan(_session.PreviewMinimumSeconds),
                "the start trip leaves the handle room to drag faster");

            Assert.That(preview.Arcs.Count(arc => arc.IsFiniteBurn),
                Is.GreaterThanOrEqualTo(2),
                "the start trip still carries the departure burn and the brake");

            // A duration above the floor still builds the coast path, and a
            // retime anywhere in the window is feasible.
            double above = coastFloor.FlightTimeSeconds
                           + 0.5 * JulianDate.SecondsPerDay;
            TrajectoryPlan slower = _session.SetPreviewDuration(above);

            Assert.That(slower.IsFeasible, Is.True, slower.InfeasibleReason);
            Assert.That(slower.FlightTimeSeconds, Is.EqualTo(above).Within(1.0));
            Assert.That(slower.Arcs.Any(arc => arc.Phase == FlightPhase.Cruise && arc.IsCoast),
                Is.True, "a retime above the floor is the coasting profile");
        }

        [Test]
        public void ARetimeBelowTheFloorClampsToTheMinimum()
        {
            _session.BurnLevelG = 1.0;
            _session.Plot("mercury", _epoch);

            double minimum = _session.PreviewMinimumSeconds;
            double requested = 0.5 * minimum;
            TrajectoryPlan retimed = _session.SetPreviewDuration(requested);

            TestContext.WriteLine(
                $"retime {requested / JulianDate.SecondsPerDay:F5} d against the " +
                $"floor {minimum / JulianDate.SecondsPerDay:F5} d: " +
                $"feasible {retimed.IsFeasible}, {retimed.FlightTimeDays:F5} d, " +
                $"{retimed.DeltaVMps / 1000.0:F0} km/s, {retimed.Arcs.Count} arcs");

            Assert.That(retimed.IsFeasible, Is.True, retimed.InfeasibleReason);
            Assert.That(retimed.FlightTimeSeconds, Is.EqualTo(minimum).Within(1.0),
                "a request below the floor is clamped to the floor");
            Assert.That(retimed.Arcs.Count, Is.EqualTo(7),
                "break, escape, departure burn, brake, and the capture chain");

            for (int i = 0; i < retimed.Arcs.Count - 1; i++)
            {
                PlanArc left = retimed.Arcs[i];
                PlanArc right = retimed.Arcs[i + 1];
                Assert.That(Vector3d.Distance(left.Path.PositionAt(1.0),
                    right.Path.PositionAt(0.0)), Is.LessThan(1e3), $"seam {i} position");
                Assert.That((left.Path.VelocityAt(1.0) + right.EntryImpulseVectorMps
                    - right.Path.VelocityAt(0.0)).Magnitude, Is.LessThan(1.0),
                    $"seam {i} velocity");
            }
        }

        [Test]
        public void APlotAsyncPublishesTheStartTrip()
        {
            Assert.That(_session.PlotAsync("mars", _epoch), Is.True,
                "a plot is queued, not built");

            TrajectoryPlan published = WaitForPublishedPreview();

            Assert.That(published.TargetId, Is.EqualTo("mars"));
            Assert.That(published.IsFeasible, Is.True);
            Assert.That(_session.Preview, Is.SameAs(published));
            Assert.That(_session.PreviewJulianDate, Is.EqualTo(_epoch));
            Assert.That(_session.PreviewMinimumSeconds,
                Is.LessThan(published.FlightTimeSeconds),
                "the window keeps the fastest trip as its lower bound");
            double step = (_session.PreviewMaximumSeconds
                           - _session.PreviewMinimumSeconds)
                          / (SolarSystemHud.TimeSliderSteps - 1);
            Assert.That(published.FlightTimeSeconds,
                Is.EqualTo(_session.PreviewStartSeconds).Within(0.5 * step),
                "the plot publishes eight steps above the fastest trip");
            Assert.That(_session.PreviewDurationSeconds, Is.EqualTo(published.FlightTimeSeconds));
            Assert.That(_session.PreviewMaximumSeconds,
                Is.GreaterThan(_session.PreviewMinimumSeconds),
                "the window offers the profile's accepted upper end");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
            Assert.That(_session.Plan, Is.Null, "plotting never starts a flight");
        }

        [Test]
        public void APublishedPlanBindsItsFiniteBurnsToTheFlightsField()
        {
            _session.PlotAsync("mars", _epoch);
            TrajectoryPlan published = WaitForPublishedPreview();
            AssertFiniteBurnsUse(published, _gravity);

            // The retime is built on the same worker field and published by the
            // same pump, so it must take the flight's field too.
            _session.Plot("mars", _epoch);
            double middle = _session.PreviewMinimumSeconds
                + 0.5 * (_session.PreviewMaximumSeconds - _session.PreviewMinimumSeconds);
            Assert.That(_session.RequestPreviewDuration(middle), Is.True);
            TrajectoryPlan retimed = WaitForPublishedRetime();
            AssertFiniteBurnsUse(retimed, _gravity);
        }

        private static void AssertFiniteBurnsUse(TrajectoryPlan plan, IGravityField field)
        {
            int burns = 0;
            foreach (FiniteBurnArc burn in plan.Arcs.Select(arc => arc.Path)
                         .OfType<FiniteBurnArc>())
            {
                burns++;
                Assert.That(burn.Gravity, Is.SameAs(field),
                    "a published finite burn still prepares the worker's field");
            }

            Assert.That(burns, Is.GreaterThan(0), "the route has a finite burn to check");
        }

        [Test]
        public void APlotAsyncMatchesTheSynchronousPlot()
        {
            _session.PlotAsync("mars", _epoch);
            TrajectoryPlan published = WaitForPublishedPreview();

            TrajectoryPlan sync = _session.Plot("mars", _epoch);

            // The async worker solved the window the synchronous Plot reads
            // back from the shared cache, so the plans are the same instance.
            Assert.That(sync, Is.SameAs(published));
            Assert.That(_session.Preview, Is.SameAs(sync));
        }

        [Test]
        public void TheNewestPlotAsyncWins()
        {
            _session.PlotAsync("mars", _epoch);
            _session.PlotAsync("venus", _epoch);

            TrajectoryPlan published = WaitForPublishedPreview();
            Assert.That(published.TargetId, Is.EqualTo("venus"),
                "the second plot supersedes the first, newest-first");
        }

        /// <summary>
        /// A selection's warm-up is not a preview: it publishes nothing, draws
        /// nothing, and the Plot click adopts it without solving again. The
        /// adopted plan is the one the synchronous plot reads back from the
        /// window cache, which is what "already solved" means.
        /// </summary>
        [Test]
        public void APrimedPlanIsAdoptedByThePlotClickWithoutSolving()
        {
            Assert.That(_session.PrimeAsync("mars", _epoch), Is.True);
            Assert.That(_session.HasPreview, Is.False, "a warm-up is not a preview");

            WaitUntil(() => _session.HasPrimedPreview("mars"),
                "the warmed plan never arrived");
            Assert.That(_session.HasPreview, Is.False, "warming publishes nothing");

            Assert.That(_session.TryAdoptPrimedPreview("mars", out TrajectoryPlan adopted),
                Is.True);
            Assert.That(_session.Preview, Is.SameAs(adopted));
            Assert.That(_session.PreviewJulianDate, Is.EqualTo(_epoch));
            Assert.That(_session.PreviewStartSeconds,
                Is.EqualTo(adopted.FlightTimeSeconds).Within(1.0),
                "the warmed plan is the plot's start trip");

            Assert.That(_session.TryAdoptPrimedPreview("mars", out _), Is.False,
                "a warm-up is adopted once");

            TrajectoryPlan reference = _session.Plot("mars", _epoch);
            Assert.That(reference, Is.SameAs(adopted),
                "the warmed plan is the plan a plot would have built");

            // The slider builds from the pinned departure, so an adopted plan
            // must carry it as a plot does.
            TrajectoryPlan retimed = _session.SetPreviewDuration(2.0 * adopted.FlightTimeSeconds);
            Assert.That(retimed, Is.Not.Null);
            Assert.That(retimed.DepartureJulianDate, Is.EqualTo(_epoch),
                "a retime after adoption uses the adopted departure");
        }

        /// <summary>A warm-up for another body is not this click's plan, and it
        /// is kept for the click that names it.</summary>
        [Test]
        public void APrimedPlanForAnotherTargetIsNotAdopted()
        {
            _session.PrimeAsync("venus", _epoch);
            WaitUntil(() => _session.HasPrimedPreview("venus"),
                "the warmed plan never arrived");

            Assert.That(_session.TryAdoptPrimedPreview("mars", out _), Is.False);
            Assert.That(_session.HasPreview, Is.False, "a refused adopt publishes nothing");
            Assert.That(_session.HasPrimedPreview("venus"), Is.True,
                "the other body's plan still waits");
        }


        /// <summary>
        /// A second plot to the same target continues the build that is already
        /// queued or running. The published departure is the first ask's, so a
        /// repeat click pays for one solve rather than restarting the
        /// several-second one.
        /// </summary>
        [Test]
        public void ARepeatPlotToTheSameTargetContinuesTheBuild()
        {
            double later = _epoch + 1.0;

            Assert.That(_session.PlotAsync("mars", _epoch), Is.True, "the plot is queued");
            Assert.That(_session.IsPlotPending("mars"), Is.True);
            Assert.That(_session.IsPlotPending("venus"), Is.False,
                "another target is not queued");

            Assert.That(_session.PlotAsync("mars", later), Is.True,
                "a repeat ask is accepted, not refused");

            TrajectoryPlan published = WaitForPublishedPreview();
            Assert.That(published.TargetId, Is.EqualTo("mars"));
            Assert.That(_session.PreviewJulianDate, Is.EqualTo(_epoch),
                "the first ask's departure is kept, so the solve is not restarted");
            Assert.That(_session.IsPlotPending("mars"), Is.False,
                "nothing is left queued once the plan publishes");
        }

        [Test]
        public void APlotAsyncToAnUnknownTargetReportsTheFailure()
        {
            _session.PlotAsync("planet-x", _epoch);

            WaitUntil(() => !string.IsNullOrEmpty(_session.TakePreviewFailure()),
                "the background plot failure never arrived");
            Assert.That(_session.HasPreview, Is.False,
                "a failed build publishes nothing");
        }

        [Test]
        public void APlotAsyncToADisposedSessionIsRefused()
        {
            _session.Dispose();
            Assert.That(_session.PlotAsync("mars", _epoch), Is.False,
                "a disposed session refuses new work instead of starting a thread");
        }

        [Test]
        public void ArrivalStyleWithoutAPreviewOnlySetsThePlanner()
        {
            Assert.That(_session.SetArrivalStyle(CaptureStyle.FiniteBurn), Is.Null);
            Assert.That(_session.ArrivalStyle, Is.EqualTo(CaptureStyle.FiniteBurn));

            // The burn-only minimum always ends on the conic capture chain, so
            // retime above the floor where the chosen style is visible in the
            // plan Begin flies.
            _session.Plot("mars", _epoch);
            _session.SetPreviewDuration(2.0 * _session.PreviewMinimumSeconds);
            TrajectoryPlan plan = _session.Begin("mars", _epoch);
            Assert.That(plan.Arcs.Count, Is.EqualTo(9));

            // A live flight keeps the plan it was begun with.
            TrajectoryPlan live = _session.Plan;
            _session.SetArrivalStyle(CaptureStyle.Conic);
            Assert.That(_session.Plan, Is.SameAs(live));
            Assert.That(_session.Preview, Is.Null);
        }

        [Test]
        public void AdvancingAConicArrivalAppliesTheBurnsAndArrivesMatched()
        {
            var planner = new TripPlanner(_model, _gravity)
            {
                ArrivalStyle = CaptureStyle.Conic
            };
            var session = new FlightSession(_model, _gravity, planner);
            session.PlaceAt("gateway", _epoch);

            TrajectoryPlan plan = session.Begin("mars", _epoch);
            Assert.That(plan.Arcs.Count, Is.EqualTo(7),
                "the full-blast minimum is break, escape, departure burn, brake, and the capture chain");
            Assert.That(plan.ImpulseDeltaVMps, Is.GreaterThan(0.0));

            FlightStep step = session.Advance(plan.ArrivalJulianDate, 200_000);
            double positionError = Vector3d.Distance(session.State.PositionM,
                plan.ArrivalState.PositionM);
            double velocityError = (session.State.VelocityMps - plan.ArrivalState.VelocityMps)
                .Magnitude;
            TestContext.WriteLine($"conic arrival error {positionError:F1} m, " +
                                  $"{velocityError:F4} m/s, {step.Substeps} substeps");

            Assert.That(step.CollisionDetected, Is.False);
            Assert.That(step.BudgetExhausted, Is.False);
            Assert.That(step.Arrived, Is.True);
            Assert.That(session.Status, Is.EqualTo(FlightStatus.Arrived));
            Assert.That(positionError, Is.LessThan(10_000.0));
            Assert.That(velocityError, Is.LessThan(10.0));

            BodyRuntime mars = _model.Get("mars");
            double period = ParkingOrbit.PeriodSeconds(mars);
            double requested = session.State.JulianDate + period / JulianDate.SecondsPerDay;
            FlightStep coast = session.Advance(requested, 200_000);

            Assert.That(coast.CollisionDetected, Is.False);
            Assert.That(session.State.JulianDate, Is.EqualTo(requested).Within(1e-6));
            Assert.That(session.Status, Is.EqualTo(FlightStatus.Arrived));
        }

        [Test]
        public void AdvancingAFixedBurnArrivalStepsThroughTheBurnAndArrivesMatched()
        {
            var planner = new TripPlanner(_model, _gravity)
            {
                ArrivalStyle = CaptureStyle.FiniteBurn
            };
            var session = new FlightSession(_model, _gravity, planner);
            session.PlaceAt("gateway", _epoch);

            // The burn-only minimum always keeps the conic capture, so retime
            // above the coast floor to fly the hybrid capture the style asks for.
            session.Plot("mars", _epoch);
            session.SetPreviewDuration(2.0 * session.PreviewMinimumSeconds);
            TrajectoryPlan plan = session.Begin("mars", _epoch);
            Assert.That(plan.Arcs.Count, Is.EqualTo(9));
            Assert.That(plan.FiniteBurnDeltaVMps, Is.GreaterThan(0.0));
            Assert.That(plan.ImpulseDeltaVMps, Is.GreaterThan(0.0));

            FlightStep step = session.Advance(plan.ArrivalJulianDate, 200_000);
            double positionError = Vector3d.Distance(session.State.PositionM,
                plan.ArrivalState.PositionM);
            double velocityError = (session.State.VelocityMps - plan.ArrivalState.VelocityMps)
                .Magnitude;
            TestContext.WriteLine($"fixed burn arrival error {positionError:F1} m, " +
                                  $"{velocityError:F4} m/s, {step.Substeps} substeps");

            Assert.That(step.CollisionDetected, Is.False);
            Assert.That(step.BudgetExhausted, Is.False);
            Assert.That(step.Arrived, Is.True);
            Assert.That(session.Status, Is.EqualTo(FlightStatus.Arrived));
            Assert.That(positionError, Is.LessThan(10_000.0));
            Assert.That(velocityError, Is.LessThan(10.0));
        }

        [Test]
        public void TheReachedDateIsClampedToWhatTheBudgetCouldIntegrate()
        {
            TrajectoryPlan plan = _session.Begin("mars", _epoch);
            double requested = _epoch + 1.0; // one day, more than five substeps can cover

            FlightStep step = _session.Advance(requested, 5);

            Assert.That(step.BudgetExhausted, Is.True, "the budget must be reported");
            Assert.That(step.ReachedJulianDate, Is.LessThan(requested),
                "the ship cannot reach the requested date");
            Assert.That(step.ReachedJulianDate, Is.GreaterThan(_epoch), "but it must make progress");
            Assert.That(_session.State.JulianDate, Is.EqualTo(step.ReachedJulianDate),
                "the session reports the date it actually reached");

            // The caller may resume from there; the plan is still live.
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying));
            Assert.That(plan.ArrivalJulianDate, Is.GreaterThan(step.ReachedJulianDate));
        }

        [Test]
        public void ArrivedShipCoastsAndKeepsItsOrbitWithTheDriveOff()
        {
            TrajectoryPlan plan = _session.Begin("mars", _epoch);
            _session.Advance(plan.ArrivalJulianDate, 50_000);

            BodyRuntime mars = _model.Get("mars");
            double radius = ParkingOrbit.RadiusM(mars, plan.MaxAccelerationMps2);
            double period = ParkingOrbit.PeriodSeconds(mars, plan.MaxAccelerationMps2);

            double before = _session.State.JulianDate;
            double requested = before + 3.0 * period / JulianDate.SecondsPerDay;
            FlightStep coast = _session.Advance(requested, 50_000);

            Assert.That(coast.CollisionDetected, Is.False);
            Assert.That(_session.State.JulianDate, Is.EqualTo(requested).Within(1e-6),
                "an arrived ship keeps coasting with the clock");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Arrived));
            Assert.That(_session.CurrentThrust.MagnitudeMps2, Is.EqualTo(0.0),
                "the drive is off once the plan completes");

            _model.ComputeState(mars, _session.State.JulianDate,
                out Vector3d marsPosition, out Vector3d marsVelocity);
            Vector3d relativePosition = _session.State.PositionM - marsPosition;
            Vector3d relativeVelocity = _session.State.VelocityMps - marsVelocity;

            double eccentricity = TwoBody.Eccentricity(relativePosition, relativeVelocity, mars.Gm);
            TestContext.WriteLine($"after three orbits: r={relativePosition.Magnitude / 1000.0:F0} km, " +
                                  $"e={eccentricity:E3}");

            Assert.That(Math.Abs(relativePosition.Magnitude - radius) / radius, Is.LessThan(0.02));
            Assert.That(eccentricity, Is.LessThan(0.03));
        }

        [Test]
        public void CancelStopsTheFlightAndLeavesTheShipWhereItIs()
        {
            _session.Begin("mars", _epoch);
            _session.Advance(_epoch + 0.1, 50_000);
            double date = _session.State.JulianDate;

            _session.Cancel();

            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
            Assert.That(_session.Plan, Is.Null);

            FlightStep step = _session.Advance(date + 1.0, 50_000);
            Assert.That(step.ReachedJulianDate, Is.EqualTo(date));
            Assert.That(_session.State.JulianDate, Is.EqualTo(date));
        }

        [Test]
        public void AnIdleSessionDoesNotMoveTheShip()
        {
            FlightStep step = _session.Advance(_epoch + 1.0, 50_000);

            Assert.That(step.ReachedJulianDate, Is.EqualTo(_epoch));
            Assert.That(step.Substeps, Is.EqualTo(0));
            Assert.That(_session.State.JulianDate, Is.EqualTo(_epoch));
        }

        [Test]
        public void TeleportMovesTheShipAndClearsTheVelocity()
        {
            var position = new Vector3d(1.2e11, -3.0e10, 4.0e9);
            _session.Teleport(position, _epoch);

            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
            Assert.That(Vector3d.Distance(_session.State.PositionM, position), Is.EqualTo(0.0));
            Assert.That(_session.State.VelocityMps.Magnitude, Is.EqualTo(0.0));
        }

        [Test]
        public void AFlightThroughABodyIsAbortedRatherThanIntegratedThroughIt()
        {
            _session.PlaceAt("mars", _epoch); // inside Mars, at its centre
            _session.Begin("mars", _epoch);
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying),
                "the short capture arc from the centre must be flyable");

            FlightStep step = _session.Advance(_session.Plan.ArrivalJulianDate, 5_000);

            Assert.That(step.CollisionDetected, Is.True);
            Assert.That(step.CollisionBodyId, Is.EqualTo("mars"));
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Aborted));
            Assert.That(_session.Failure, Does.Contain("collision"));
        }

        [Test]
        public void PlottingARouteNeverMovesTheShipOrTakesOwnership()
        {
            ShipState before = _session.State;

            TrajectoryPlan preview = _session.Plot("mars", _epoch);

            Assert.That(preview, Is.Not.Null);
            Assert.That(preview.TargetId, Is.EqualTo("mars"));
            Assert.That(_session.HasPreview, Is.True);
            Assert.That(_session.IsPreviewing, Is.True);
            Assert.That(_session.Plan, Is.Null, "a preview is not a flight plan");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
            Assert.That(_session.State.JulianDate, Is.EqualTo(before.JulianDate));
            Assert.That(Vector3d.Distance(_session.State.PositionM, before.PositionM), Is.Zero);
            Assert.That(_session.State.VelocityMps.Magnitude, Is.EqualTo(before.VelocityMps.Magnitude));
        }

        [Test]
        public void BeginInsideThePreviewWindowFliesTheDrawnPlanAndArrivesExactly()
        {
            TrajectoryPlan preview = _session.Plot("mars", _epoch);
            double later = _epoch + 0.5 * _session.PreviewStaleAfterDays;
            var metrics = new PlanMetrics();
            _planner.Metrics = metrics;
            TrajectoryPlan plan;
            try
            {
                plan = _session.Begin("mars", later);
            }
            finally
            {
                _planner.Metrics = null;
            }

            Assert.That(metrics.FastestCalls, Is.Zero,
                "inside the freshness window Begin must not pay for a second plot");
            Assert.That(plan, Is.SameAs(preview),
                "Begin flies the plan the player was looking at");
            Assert.That(plan.DepartureJulianDate, Is.EqualTo(_epoch).Within(1e-12),
                "and from the departure it was certified at");
            Assert.That(_session.HasPreview, Is.False, "Begin consumes the preview");
            Assert.That(_session.State.JulianDate, Is.EqualTo(_epoch).Within(1e-12),
                "the ship adopts the preview's own departure state");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying));

            FlightStep step = _session.Advance(plan.ArrivalJulianDate, 50_000);

            Assert.That(step.Arrived, Is.True);
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Arrived));
            Assert.That(Vector3d.Distance(_session.State.PositionM, plan.ArrivalState.PositionM),
                Is.LessThan(10_000.0));
        }

        [Test]
        public void BeginBeyondThePreviewWindowReplansAtTheCurrentDate()
        {
            TrajectoryPlan preview = _session.Plot("mars", _epoch);
            double later = _epoch + 1.2 * _session.PreviewStaleAfterDays;

            TrajectoryPlan plan = _session.Begin("mars", later);

            Assert.That(plan, Is.Not.SameAs(preview),
                "a preview the session calls stale is replanned, not flown");
            Assert.That(plan.DepartureJulianDate, Is.EqualTo(later).Within(1e-12));
            Assert.That(_session.State.JulianDate, Is.EqualTo(later).Within(1e-12));
            Assert.That(_session.HasPreview, Is.False, "Begin consumes the preview");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying), _session.Failure);
        }

        [Test]
        public void BeginningAtTheMinimumInsideTheWindowFliesTheDrawnMinimum()
        {
            _session.Plot("mars", _epoch);
            double previewMinimum = _session.PreviewMinimumSeconds;
            TrajectoryPlan preview = _session.SetPreviewDuration(previewMinimum);
            double later = _epoch + 0.5 * _session.PreviewStaleAfterDays;

            TrajectoryPlan plan = _session.Begin("mars", later);

            Assert.That(plan, Is.SameAs(preview));
            Assert.That(plan.FlightTimeSeconds,
                Is.EqualTo(previewMinimum).Within(1e-6),
                "the drawn minimum is flown, not a fresh number");
            Assert.That(plan.Arcs.Any(arc => arc.Phase == FlightPhase.Cruise && arc.IsCoast),
                Is.False, "the drawn minimum is the no-coast crossing");
        }

        [Test]
        public void BeginningAtTheMinimumBeyondTheWindowFliesTheReplannedMinimum()
        {
            _session.Plot("mars", _epoch);
            double previewMinimum = _session.PreviewMinimumSeconds;
            _session.SetPreviewDuration(previewMinimum);
            double later = _epoch + 1.2 * _session.PreviewStaleAfterDays;
            TrajectoryPlan replanned = _planner.PlanFastest(
                _session.State.WithJulianDate(later), "mars");

            TestContext.WriteLine($"preview minimum {previewMinimum / JulianDate.SecondsPerDay:F6} d, " +
                                  $"replanned at +1.2 windows " +
                                  $"{replanned.FlightTimeSeconds / JulianDate.SecondsPerDay:F6} d");

            Assert.That(replanned.FlightTimeSeconds,
                Is.Not.EqualTo(previewMinimum).Within(1.0),
                "the fresh minimum really is a different plan from the preview's number");

            TrajectoryPlan plan = _session.Begin("mars", later);

            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying),
                _session.Failure);
            Assert.That(plan.FlightTimeSeconds, Is.EqualTo(replanned.FlightTimeSeconds).Within(1e-6),
                "a stale preview at its minimum flies the fresh minimum, not the old number");
            Assert.That(plan.Arcs.Any(arc => arc.Phase == FlightPhase.Cruise && arc.IsCoast),
                Is.False, "the fresh minimum is the full-blast crossing");
        }

        [Test]
        public void ABeginForAnotherTargetDoesNotFlyThePreview()
        {
            TrajectoryPlan preview = _session.Plot("mars", _epoch);

            TrajectoryPlan plan = _session.Begin("moon", _epoch);

            Assert.That(plan, Is.Not.SameAs(preview));
            Assert.That(plan.TargetId, Is.EqualTo("moon"));
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying), _session.Failure);
        }

        [Test]
        public void ASecondPlotReplacesTheFirstAndCancelClearsIt()
        {
            _session.Plot("mars", _epoch);
            TrajectoryPlan venus = _session.Plot("venus", _epoch);

            Assert.That(_session.Preview, Is.SameAs(venus), "only one preview exists");
            Assert.That(_session.Preview.TargetId, Is.EqualTo("venus"));

            _session.Cancel();

            Assert.That(_session.HasPreview, Is.False);
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
        }

        [Test]
        public void APreviewIsFreshUntilOnePercentOfItsFlightTimeHasPassed()
        {
            TrajectoryPlan preview = _session.Plot("mars", _epoch);
            double window = FlightSession.PreviewStaleFraction * preview.FlightTimeDays;

            Assert.That(window, Is.GreaterThan(0.0));
            Assert.That(_session.IsPreviewStale(_epoch), Is.False);
            Assert.That(_session.IsPreviewStale(_epoch + 0.5 * window), Is.False);
            Assert.That(_session.IsPreviewStale(_epoch + 1.01 * window), Is.True);
            Assert.That(_session.PreviewStaleInSeconds(_epoch + 0.5 * window),
                Is.GreaterThan(0.0));
            Assert.That(_session.PreviewStaleInSeconds(_epoch + 1.01 * window),
                Is.LessThan(0.0));
        }

        [Test]
        public void AnIdleShipCoastsWithTheClockAndKeepsItsPreview()
        {
            _session.Plot("mars", _epoch);
            ShipState before = _session.State;
            double later = _epoch + 1.2 * _session.PreviewStaleAfterDays;

            FlightStep step = _session.Coast(later, 20_000);

            Assert.That(step.ReachedJulianDate, Is.EqualTo(later).Within(1e-9));
            Assert.That(_session.State.JulianDate, Is.EqualTo(later).Within(1e-9));
            Assert.That(Vector3d.Distance(_session.State.PositionM, before.PositionM),
                Is.GreaterThan(1.0), "the ship moves on its orbit");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
            Assert.That(_session.HasPreview, Is.True, "coasting must not discard the preview");
            Assert.That(_session.IsPreviewStale(later), Is.True,
                "1.2 times the preview's one-percent window is stale");
        }

        [Test]
        public void CoastingIsRefusedWhileAFlightOwnsTheShip()
        {
            _session.Begin("mars", _epoch);
            ShipState before = _session.State;

            FlightStep step = _session.Coast(_epoch + 0.01, 20_000);

            Assert.That(step.ReachedJulianDate, Is.EqualTo(before.JulianDate));
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying));
        }

        [Test]
        public void RetimingThePreviewChangesItsTimeButNotTheShip()
        {
            TrajectoryPlan fastest = _session.Plot("mars", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            ShipState before = _session.State;

            TrajectoryPlan slower = _session.SetPreviewDuration(2.0 * minimum);

            Assert.That(_session.Preview, Is.SameAs(slower));
            Assert.That(slower, Is.Not.SameAs(fastest));
            Assert.That(slower.FlightTimeSeconds, Is.EqualTo(2.0 * minimum).Within(1e-3));
            Assert.That(_session.PreviewDurationSeconds,
                Is.EqualTo(2.0 * minimum).Within(1e-3));
            Assert.That(_session.PreviewMinimumSeconds, Is.EqualTo(minimum));
            Assert.That(_session.PreviewMaximumSeconds,
                Is.EqualTo(21.50253 * JulianDate.SecondsPerDay)
                    .Within(0.05 * JulianDate.SecondsPerDay),
                "the slow end is three times the coast floor, not the full-blast minimum");
            Assert.That(_session.PreviewMaximumSeconds,
                Is.GreaterThan(minimum * TripPlanner.MaxDurationScale));
            Assert.That(_session.PreviewJulianDate, Is.EqualTo(_epoch),
                "the draft stays pinned to the date it was plotted at");
            Assert.That(slower.ArrivalJulianDate,
                Is.GreaterThan(fastest.ArrivalJulianDate),
                "a longer trip arrives later, at a different target position");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Idle));
            Assert.That(_session.State.JulianDate, Is.EqualTo(before.JulianDate));
            Assert.That(Vector3d.Distance(_session.State.PositionM, before.PositionM),
                Is.EqualTo(0.0), "retiming never moves the ship");
        }

        [Test]
        public void RetimingBackToTheFloorReusesTheCachedFloorPlan()
        {
            _session.Plot("mars", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            TrajectoryPlan floor = _session.SetPreviewDuration(minimum);

            TrajectoryPlan slower = _session.SetPreviewDuration(2.0 * minimum);
            Assert.That(slower, Is.Not.SameAs(floor), "a longer trip is a new build");

            TrajectoryPlan back = _session.SetPreviewDuration(minimum);

            Assert.That(back, Is.SameAs(floor),
                "the floor is the plan the window already solved; a retime to it must " +
                "not pay for a second certified build");
            Assert.That(_session.Preview, Is.SameAs(floor));
            Assert.That(back.FlightTimeSeconds, Is.EqualTo(minimum).Within(1e-3));
        }

        /// <summary>
        /// The slider's background path reuses the floor too. A drag to the left
        /// end asks for the duration the window already solved, so the worker
        /// must not rebuild it: a cold build is the profile's most expensive
        /// call, and on a near-floor needle it can refuse the very duration the
        /// window advertises.
        /// </summary>
        [Test]
        public void ABackgroundRetimeToTheFloorReusesTheCachedFloorPlan()
        {
            _session.Plot("mars", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            TrajectoryPlan floor = _session.SetPreviewDuration(minimum);
            _session.SetPreviewDuration(2.0 * minimum);

            Assert.That(_session.RequestPreviewDuration(minimum), Is.True);
            Assert.That(_session.TryApplyCompletedRetime(out TrajectoryPlan published),
                Is.True, "a request that lands on the floor is answered from the window");

            Assert.That(published, Is.SameAs(floor),
                "the floor is the plan the window already solved; the worker must " +
                "not pay for a second certified build");
            Assert.That(_session.Preview, Is.SameAs(floor));
            Assert.That(_session.PendingPreviewSeconds, Is.NaN);
        }

        /// <summary>
        /// A duration the player has already waited for is a cache hit. The
        /// point is a drag that goes out and comes back: paying for the same
        /// multi-second build twice is what the cache exists to stop.
        /// </summary>
        [Test]
        public void RetimingBackToAPreviouslyBuiltDurationReusesTheCachedPlan()
        {
            _session.Plot("mars", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            double first = 1.6 * minimum;
            double other = 2.2 * minimum;

            TrajectoryPlan builtOnce = _session.SetPreviewDuration(first);
            TrajectoryPlan different = _session.SetPreviewDuration(other);
            Assert.That(different, Is.Not.SameAs(builtOnce),
                "a different duration is a different trip and a new build");

            TrajectoryPlan back = _session.SetPreviewDuration(first);

            Assert.That(back, Is.SameAs(builtOnce),
                "the duration was already built; returning to it must reuse the plan");
            Assert.That(_session.Preview, Is.SameAs(builtOnce));
            Assert.That(back.FlightTimeSeconds, Is.EqualTo(first).Within(1.0));
        }

        /// <summary>
        /// The slider's background path reuses a previously built duration too.
        /// It is handed to the publisher directly, so no worker is started for
        /// work the session has already paid for.
        /// </summary>
        [Test]
        public void ABackgroundRetimeToAPreviouslyBuiltDurationIsAnsweredFromTheCache()
        {
            _session.Plot("mars", _epoch);
            double chosen = 1.7 * _session.PreviewMinimumSeconds;
            TrajectoryPlan built = _session.SetPreviewDuration(chosen);

            Assert.That(_session.RequestPreviewDuration(chosen), Is.True);
            Assert.That(_session.HasRetimeWorker, Is.False,
                "a cached duration must not queue a background build");
            Assert.That(_session.TryApplyCompletedRetime(out TrajectoryPlan published),
                Is.True, "the cached plan is waiting for the publisher");

            Assert.That(published, Is.SameAs(built));
            Assert.That(_session.Preview, Is.SameAs(built));
            Assert.That(_session.PendingPreviewSeconds, Is.NaN);
        }

        /// <summary>
        /// A continuous slider returns near, not bit-identical to, a value it
        /// visited. The cache matches within a fraction of the window so that a
        /// handle put back near its old position still hits, while a genuinely
        /// different trip still builds.
        /// </summary>
        [Test]
        public void ARepeatAskNearACachedDurationReusesItsPlan()
        {
            _session.Plot("mars", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            double span = _session.PreviewMaximumSeconds - minimum;
            double chosen = 1.8 * minimum;
            TrajectoryPlan built = _session.SetPreviewDuration(chosen);

            TrajectoryPlan near = _session.SetPreviewDuration(
                chosen + 0.001 * span);
            Assert.That(near, Is.SameAs(built),
                "a handle returned within a fraction of the window reuses the plan");

            TrajectoryPlan far = _session.SetPreviewDuration(chosen + 0.02 * span);
            Assert.That(far, Is.Not.SameAs(built),
                "outside the tolerance is a different trip and a new build");
        }

        /// <summary>
        /// Retimed plans belong to their departure date, exactly like the
        /// window. A new date drops them, so plotting back to an old date must
        /// build again rather than hand back a plan made at another departure.
        /// </summary>
        [Test]
        public void AChangedDepartureDateDropsTheCachedRetimes()
        {
            _session.Plot("mars", _epoch);
            double chosen = 1.6 * _session.PreviewMinimumSeconds;
            TrajectoryPlan first = _session.SetPreviewDuration(chosen);

            _session.Plot("mars", _epoch + 0.5);
            _session.Plot("mars", _epoch);
            TrajectoryPlan again = _session.SetPreviewDuration(chosen);

            Assert.That(again, Is.Not.SameAs(first),
                "the date change dropped the retimed plans instead of reading " +
                "one back");
        }

        /// <summary>
        /// The cache bound is a memory trade, so pin the size that justifies it.
        /// A plan is dominated by the finite burns' interpolation tables — a
        /// position and a velocity <see cref="Vector3d"/> per sample, at the
        /// certified 512 samples for the departure burn and the brake. This is
        /// the measurement behind keeping dozens of plans rather than a handful.
        /// </summary>
        [Test]
        public void APreviewPlanCostsAboutFiftyKilobytes()
        {
            TrajectoryPlan plan = _session.Plot("mars", _epoch);
            int elementBytes = Marshal.SizeOf<Vector3d>();

            long tables = 0;
            int burns = 0;
            foreach (PlanArc arc in plan.Arcs)
            {
                if (!(arc.Path is FiniteBurnArc burn)) continue;
                burns++;
                tables += ArrayBytes(burn, "_localPositionsM", elementBytes);
                tables += ArrayBytes(burn, "_localVelocitiesMps", elementBytes);
            }

            TestContext.WriteLine(
                $"plan tables {tables / 1024.0:F1} KiB over {burns} burns and " +
                $"{plan.Arcs.Count} arcs; one cached plan is about " +
                $"{tables / 1024.0:F1} KiB");

            Assert.That(burns, Is.GreaterThanOrEqualTo(2),
                "the profile has a departure burn and a brake");
            Assert.That(tables, Is.GreaterThan(32L * 1024),
                "the finite-burn tables are the plan's memory; this is not an " +
                "empty measure");
            Assert.That(tables, Is.LessThan(128L * 1024),
                "a plan must stay small enough for the retime cache to keep dozens");
        }

        /// <summary>Bytes an array field holds, including the array header and
        /// length word, for the test's memory estimate.</summary>
        private static long ArrayBytes(object owner, string fieldName, int elementBytes)
        {
            FieldInfo field = owner.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            return field?.GetValue(owner) is Array array
                ? (long)elementBytes * array.Length + 32L
                : 0L;
        }

        [Test]
        public void ThePreviewDurationIsClampedToItsWindow()
        {
            _session.Plot("mars", _epoch);
            double minimum = _session.PreviewMinimumSeconds;

            TrajectoryPlan below = _session.SetPreviewDuration(0.25 * minimum);
            Assert.That(below.FlightTimeSeconds, Is.EqualTo(minimum).Within(1e-3),
                "the handle cannot ask for an infeasible plan");

            TrajectoryPlan above = _session.SetPreviewDuration(10.0 * minimum);
            Assert.That(above.FlightTimeSeconds,
                Is.EqualTo(21.50253 * JulianDate.SecondsPerDay)
                    .Within(0.05 * JulianDate.SecondsPerDay),
                "the clamp is three times the coast floor, not the full-blast minimum");
        }

        [Test]
        public void BeginFlightsTheRetimedPreviewAtTheChosenTime()
        {
            _session.Plot("mars", _epoch);
            double chosen = 2.0 * _session.PreviewMinimumSeconds;
            _session.SetPreviewDuration(chosen);

            TrajectoryPlan plan = _session.Begin("mars", _epoch);

            Assert.That(_session.HasPreview, Is.False, "Begin consumes the preview");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying));
            Assert.That(plan.FlightTimeSeconds, Is.EqualTo(chosen).Within(1e-3),
                "the flight keeps the time the player chose");
            Assert.That(plan.IsFeasible, Is.True);
        }

        [Test]
        public void ReplottingTheSameRouteReusesTheCachedFloorAndWindow()
        {
            TrajectoryPlan first = _session.Plot("mars", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            double maximum = _session.PreviewMaximumSeconds;

            TrajectoryPlan repeat = _session.Plot("mars", _epoch);

            Assert.That(repeat, Is.SameAs(first),
                "the same departure, target, level, and style reuses the solved window");
            Assert.That(_session.PreviewMinimumSeconds, Is.EqualTo(minimum));
            Assert.That(_session.PreviewMaximumSeconds, Is.EqualTo(maximum));

            TrajectoryPlan otherTarget = _session.Plot("venus", _epoch);
            Assert.That(otherTarget, Is.Not.SameAs(first), "another target misses the cache");
            Assert.That(_session.Preview.TargetId, Is.EqualTo("venus"));
        }

        [Test]
        public void AChangedDepartureDateInvalidatesTheCachedWindow()
        {
            TrajectoryPlan first = _session.Plot("mars", _epoch);

            TrajectoryPlan later = _session.Plot("mars", _epoch + 0.5);
            Assert.That(later, Is.Not.SameAs(first), "a later departure is a new window");

            TrajectoryPlan back = _session.Plot("mars", _epoch);
            Assert.That(back, Is.Not.SameAs(first),
                "the date change dropped the old window instead of reading it back");
        }

        [Test]
        public void ABurnLevelChangeMissesTheWindowCache()
        {
            _session.BurnLevelG = 0.3;
            TrajectoryPlan slow = _session.Plot("mars", _epoch);

            _session.SetBurnLevel(0.5);
            TrajectoryPlan fast = _session.SetPreviewDuration(
                _session.PreviewMinimumSeconds);

            Assert.That(fast, Is.Not.SameAs(slow),
                "a different burn level is a different plan");
            Assert.That(fast.FiniteBurnAccelerationMps2,
                Is.EqualTo(0.5 * TripPlanner.StandardGravityMps2).Within(1e-6));
        }

        [Test]
        public void AnUnknownPreviewTargetIsRejectedAndLeavesTheOldPreviewAlone()
        {
            TrajectoryPlan preview = _session.Plot("mars", _epoch);

            Assert.Throws<ArgumentException>(() => _session.Plot("planet-x", _epoch));
            Assert.That(_session.Preview, Is.SameAs(preview));
        }

        [Test]
        public void PlanningAndFlyingLeaveTheOrreryUntouched()
        {
            double date = _model.CurrentJulianDate;
            Vector3d earth = _model.Get("earth").PositionM;

            TrajectoryPlan plan = _session.Begin("mars", _epoch);
            _session.Advance(plan.ArrivalJulianDate, 50_000);

            Assert.That(_model.CurrentJulianDate, Is.EqualTo(date));
            Assert.That(Vector3d.Distance(_model.Get("earth").PositionM, earth), Is.EqualTo(0.0));
        }

        [Test]
        public void AnUnknownTargetIsRejected()
        {
            Assert.Throws<ArgumentException>(() => _session.Begin("planet-x", _epoch));
        }

        // --- The background retime ---------------------------------------------

        /// <summary>
        /// The slider's path: the newest request wins. The first request is
        /// already building when the second is queued, so the finished first
        /// plan is stale; it must never be published, and the second must be.
        /// </summary>
        [Test]
        public void TheBackgroundRetimePublishesTheNewestRequestAndDropsTheStaleOne()
        {
            TrajectoryPlan initial = _session.Plot("mars", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            double first = 1.25 * minimum;
            double second = 1.75 * minimum;

            Assert.That(_session.RequestPreviewDuration(first), Is.True);
            WaitUntil(() => _session.IsRetimeBuilding,
                "the first retime never started building");

            Assert.That(_session.RequestPreviewDuration(second), Is.True);
            Assert.That(_session.Preview, Is.SameAs(initial),
                "the published preview stays until the newest plan is ready");

            TrajectoryPlan published = WaitForPublishedRetime();
            Assert.That(published.FlightTimeSeconds, Is.EqualTo(second).Within(1e-3),
                "the newest request is the one that reaches the HUD");
            Assert.That(_session.Preview, Is.SameAs(published));
            Assert.That(_session.PreviewDurationSeconds, Is.EqualTo(second).Within(1e-3));
            Assert.That(_session.PendingPreviewSeconds, Is.NaN,
                "nothing is outstanding once the newest plan is published");
            Assert.That(_session.IsRetimePending, Is.False);
        }

        /// <summary>
        /// The worker's plan is the same plan the deterministic synchronous path
        /// builds for the same inputs. Both are full-field builds: the worker
        /// gets its own planner and gravity field, not the flight simulation's.
        /// </summary>
        [Test]
        public void TheBackgroundPlanEqualsTheSynchronousPlan()
        {
            _session.Plot("mars", _epoch);
            double chosen = 1.6 * _session.PreviewMinimumSeconds;

            _session.RequestPreviewDuration(chosen);
            TrajectoryPlan background = WaitForPublishedRetime();

            TrajectoryPlan synchronous = _session.SetPreviewDuration(chosen);

            Assert.That(background.FlightTimeSeconds,
                Is.EqualTo(synchronous.FlightTimeSeconds).Within(1e-6));
            Assert.That(background.ArrivalJulianDate,
                Is.EqualTo(synchronous.ArrivalJulianDate).Within(1e-12));
            Assert.That(background.Arcs.Count, Is.EqualTo(synchronous.Arcs.Count));
            Assert.That(background.PeakThrustMps2,
                Is.EqualTo(synchronous.PeakThrustMps2).Within(1e-9));
            Assert.That(background.DeltaVMps,
                Is.EqualTo(synchronous.DeltaVMps).Within(1e-6));
            Assert.That(background.MinimumClearanceM,
                Is.EqualTo(synchronous.MinimumClearanceM).Within(1.0));
            Assert.That(background.IsFeasible, Is.EqualTo(synchronous.IsFeasible));
            Assert.That(background.PeakThrustMps2,
                Is.LessThanOrEqualTo(background.MaxAccelerationMps2 * (1.0 + 1e-6)),
                "the published plan is the full-field certified one");
        }

        /// <summary>
        /// A pending request does not disturb the published preview: the plan,
        /// its duration, its arrival and its route stay the last full-field
        /// plan until the worker hands over a newer one.
        /// </summary>
        [Test]
        public void ThePreviousPreviewRemainsPublishedUntilTheNewPlanIsReady()
        {
            TrajectoryPlan initial = _session.Plot("mars", _epoch);
            int arcs = initial.Arcs.Count;
            double arrival = initial.ArrivalJulianDate;
            double asked = 2.0 * _session.PreviewMinimumSeconds;

            _session.RequestPreviewDuration(asked);

            Assert.That(_session.Preview, Is.SameAs(initial));
            Assert.That(_session.PreviewDurationSeconds,
                Is.EqualTo(initial.FlightTimeSeconds));
            Assert.That(_session.Preview.ArrivalJulianDate, Is.EqualTo(arrival));
            Assert.That(_session.Preview.Arcs.Count, Is.EqualTo(arcs));
            Assert.That(_session.PendingPreviewSeconds, Is.EqualTo(asked).Within(1e-3),
                "the handle's ask is still visible while the plan lags");
            Assert.That(_session.IsRetimePending, Is.True);

            TrajectoryPlan published = WaitForPublishedRetime();
            Assert.That(published, Is.Not.SameAs(initial));
            Assert.That(_session.Preview, Is.SameAs(published));
            Assert.That(_session.PreviewDurationSeconds, Is.EqualTo(asked).Within(1e-3));
        }

        /// <summary>
        /// Discarding the preview drops an outstanding retime: a plan for the
        /// old preview must never appear over the new state.
        /// </summary>
        [Test]
        public void DiscardingThePreviewDropsAnOutstandingRetime()
        {
            _session.Plot("mars", _epoch);
            _session.RequestPreviewDuration(1.5 * _session.PreviewMinimumSeconds);
            WaitUntil(() => _session.IsRetimeBuilding, "the retime never started building");

            _session.DiscardPreview();

            Assert.That(_session.IsRetimePending, Is.False,
                "a discarded ask can no longer be published");
            Assert.That(_session.PendingPreviewSeconds, Is.NaN);

            // The stale build still finishes on the worker; it must be dropped.
            WaitUntil(() => !_session.IsRetimeBuilding,
                "the discarded build never finished");
            Assert.That(_session.TryApplyCompletedRetime(out _), Is.False);
            Assert.That(_session.HasPreview, Is.False);
        }

        /// <summary>
        /// A synchronous retime is authoritative: it cancels an outstanding ask,
        /// publishes its own plan immediately, and the worker's stale build is
        /// dropped when it lands.
        /// </summary>
        [Test]
        public void ASynchronousRetimeSupersedesAnOutstandingBackgroundAsk()
        {
            _session.Plot("mars", _epoch);
            double minimum = _session.PreviewMinimumSeconds;
            _session.RequestPreviewDuration(1.4 * minimum);
            WaitUntil(() => _session.IsRetimeBuilding, "the retime never started building");

            TrajectoryPlan synchronous = _session.SetPreviewDuration(1.8 * minimum);

            Assert.That(synchronous.FlightTimeSeconds, Is.EqualTo(1.8 * minimum).Within(1e-3));
            Assert.That(_session.Preview, Is.SameAs(synchronous));
            Assert.That(_session.IsRetimePending, Is.False,
                "the background ask was superseded, not left dangling");
            Assert.That(_session.PendingPreviewSeconds, Is.NaN);

            WaitUntil(() => !_session.IsRetimeBuilding,
                "the superseded build never finished");
            Assert.That(_session.TryApplyCompletedRetime(out _), Is.False,
                "the superseded build must not publish over the synchronous plan");
            Assert.That(_session.Preview, Is.SameAs(synchronous));
        }

        /// <summary>
        /// The lifecycle: Dispose joins the worker, refuses new requests, and a
        /// disposed session never publishes. A test that ends with an alive
        /// worker would hang the editor's domain reload, so this is the guard.
        /// </summary>
        [Test]
        public void DisposingTheSessionStopsTheRetimeWorker()
        {
            _session.Plot("mars", _epoch);
            Assert.That(_session.RequestPreviewDuration(
                1.5 * _session.PreviewMinimumSeconds), Is.True);
            Assert.That(_session.HasRetimeWorker, Is.True,
                "the first request starts the worker");

            _session.Dispose();

            Assert.That(_session.HasRetimeWorker, Is.False, "Dispose joins the worker");
            Assert.That(_session.RequestPreviewDuration(
                2.0 * _session.PreviewMinimumSeconds), Is.False,
                "a disposed session refuses new work instead of starting a thread");
            Assert.That(_session.TryApplyCompletedRetime(out _), Is.False);
            Assert.That(_session.HasRetimeWorker, Is.False);
        }

        /// <summary>The test-side equivalent of the HUD's per-frame pump: wait
        /// for a finished plan and publish it on this thread.</summary>
        private TrajectoryPlan WaitForPublishedRetime()
        {
            TrajectoryPlan published = null;
            WaitUntil(() => _session.TryApplyCompletedRetime(out published),
                "no retimed plan was published");
            return published;
        }

        // --- Prefetching the slider's neighbours -------------------------------

        /// <summary>A slider step in the preview's own window: the HUD offers
        /// <see cref="SolarSystemHud.TimeSliderSteps"/> positions, so one step is
        /// the span over the count minus one.</summary>
        private static double StepSeconds(double minimum, double maximum, int step) =>
            minimum + (maximum - minimum) * step / (SolarSystemHud.TimeSliderSteps - 1);

        private void WaitForPrefetchIdle()
        {
            WaitUntil(() => !_session.IsPrefetchPending,
                "the prefetch never settled");
        }

        /// <summary>
        /// A fresh plot publishes eight of the control's 63 intervals above
        /// the window minimum, so the handle starts with room to drag faster
        /// and clear of the two unseeded steps.
        /// </summary>
        [Test]
        public void APlotPublishesEightStepsAboveTheFastestTrip()
        {
            TrajectoryPlan plotted = _session.Plot("mars", _epoch);

            double minimum = _session.PreviewMinimumSeconds;
            double maximum = _session.PreviewMaximumSeconds;
            double step = (maximum - minimum) / (SolarSystemHud.TimeSliderSteps - 1);

            TestContext.WriteLine(
                $"plot {plotted.FlightTimeSeconds / JulianDate.SecondsPerDay:F5} d, " +
                $"step {step / JulianDate.SecondsPerDay:F5} d, " +
                $"minimum {minimum / JulianDate.SecondsPerDay:F5} d");

            Assert.That((plotted.FlightTimeSeconds - minimum) / step,
                Is.EqualTo(8.0).Within(1e-6),
                "the plotted trip is eight slider steps above the fastest");
            Assert.That(_session.PreviewStartSeconds,
                Is.EqualTo(plotted.FlightTimeSeconds).Within(0.5 * step));
            Assert.That(_session.HasCachedPlanAt(plotted.FlightTimeSeconds), Is.True,
                "the start plan is cached, so returning to it is free");
        }

        /// <summary>
        /// A published plot queues six neighbours each side of its start trip.
        /// The plot starts eight steps above the window minimum, so the lower
        /// six reach step 2 and step 1 clamps away; nothing is invented below
        /// the minimum.
        /// </summary>
        [Test]
        public void APlotPrefetchesSixStepsEachSideOfItsStart()
        {
            _session.PlotAsync("mars", _epoch);
            TrajectoryPlan plotted = WaitForPublishedPreview();
            WaitForPrefetchIdle();

            double minimum = _session.PreviewMinimumSeconds;
            double maximum = _session.PreviewMaximumSeconds;

            TestContext.WriteLine($"plot {plotted.FlightTimeDays:F5} d: " +
                $"{_session.PrefetchBuilds} neighbours prefetched from " +
                $"{minimum / JulianDate.SecondsPerDay:F5} d over " +
                $"{(maximum - minimum) / JulianDate.SecondsPerDay:F5} d");

            Assert.That(_session.PrefetchBuilds, Is.GreaterThanOrEqualTo(12),
                "the plot built six neighbours each side");
            for (int step = 2; step <= 14; step++)
            {
                Assert.That(_session.HasCachedPlanAt(
                        StepSeconds(minimum, maximum, step)), Is.True,
                    $"step {step} is in the cache");
            }

            Assert.That(_session.HasCachedPlanAt(StepSeconds(minimum, maximum, 1)),
                Is.False, "the plot's six lower steps stop above step 1");
            Assert.That(_session.HasCachedPlanAt(StepSeconds(minimum, maximum, 15)),
                Is.False, "the plot's six upper steps stop below step 15");
            Assert.That(_session.Preview, Is.SameAs(plotted),
                "prefetching never republishes the preview");
        }

        /// <summary>
        /// A drag queues twelve steps ahead of the ask in the direction the
        /// handle travelled. The direction comes from the step index against
        /// the last accepted ask, so the queue is a window ahead of the handle,
        /// not a symmetric pair.
        /// </summary>
        [Test]
        public void ADragPrefetchesTwelveStepsInTheDirectionOfTravel()
        {
            _session.PlotAsync("mars", _epoch);
            WaitForPublishedPreview();
            WaitForPrefetchIdle();

            double minimum = _session.PreviewMinimumSeconds;
            double maximum = _session.PreviewMaximumSeconds;
            double step = (maximum - minimum) / (SolarSystemHud.TimeSliderSteps - 1);
            double target = StepSeconds(minimum, maximum, 20);

            Assert.That(_session.RequestPreviewDuration(target), Is.True);
            double[] queued = _session.QueuedPrefetchSeconds();

            TestContext.WriteLine($"{queued.Length} neighbours queued above step 20");

            Assert.That(queued, Has.Length.EqualTo(12),
                "a drag queues twelve steps, all in the direction of travel");
            for (int i = 1; i <= 12; i++)
            {
                double expected = target + i * step;
                Assert.That(queued.Any(seconds =>
                        Math.Abs(seconds - expected) <= 1e-6), Is.True,
                    $"step {20 + i} is queued");
            }
        }

        /// <summary>
        /// The drag's first move publishes from the cache: no build, no wait.
        /// The counters are the evidence, not a time.
        /// </summary>
        [Test]
        public void ADragPublishesThePrefetchedNeighbourWithoutABuild()
        {
            _session.PlotAsync("mars", _epoch);
            TrajectoryPlan plotted = WaitForPublishedPreview();
            WaitForPrefetchIdle();

            double target = StepSeconds(_session.PreviewMinimumSeconds,
                _session.PreviewMaximumSeconds, 14);
            int builds = _session.RetimeBuilds;
            int hits = _session.RetimeCacheHits;

            Assert.That(_session.RequestPreviewDuration(target), Is.True);
            TrajectoryPlan published = WaitForPublishedRetime();

            TestContext.WriteLine($"drag to step 14 at " +
                $"{published.FlightTimeDays:F5} d: builds " +
                $"{_session.RetimeBuilds - builds}, cache hits " +
                $"{_session.RetimeCacheHits - hits}");

            Assert.That(published.FlightTimeSeconds, Is.EqualTo(target).Within(1e-3));
            Assert.That(published, Is.Not.SameAs(plotted));
            Assert.That(_session.RetimeBuilds, Is.EqualTo(builds),
                "the prefetched neighbour needed no build");
            Assert.That(_session.RetimeCacheHits, Is.EqualTo(hits + 1),
                "the ask was answered from the cache");
        }

        /// <summary>
        /// A prefetch fills a cache slot and nothing else: it never publishes a
        /// retime, never publishes a preview, and never leaves an ask
        /// outstanding.
        /// </summary>
        [Test]
        public void APrefetchNeverPublishesByItself()
        {
            _session.PlotAsync("mars", _epoch);
            TrajectoryPlan plotted = WaitForPublishedPreview();
            WaitForPrefetchIdle();

            Assert.That(_session.PrefetchBuilds, Is.GreaterThan(0),
                "the plot queued neighbours to prefetch");
            Assert.That(_session.TryApplyCompletedRetime(out _), Is.False,
                "a prefetched plan is never a published retime");
            Assert.That(_session.TryApplyCompletedPreview(out _), Is.False,
                "a prefetch is not a preview build");
            Assert.That(_session.Preview, Is.SameAs(plotted));
            Assert.That(_session.PreviewDurationSeconds,
                Is.EqualTo(plotted.FlightTimeSeconds));
            Assert.That(_session.IsRetimePending, Is.False);
            Assert.That(_session.PendingPreviewSeconds, Is.NaN);
        }

        /// <summary>
        /// Discarding the preview drops the queued neighbours: they belong to
        /// the preview that is going away, and none of them may publish.
        /// </summary>
        [Test]
        public void DiscardingThePreviewDropsQueuedPrefetch()
        {
            _session.PlotAsync("mars", _epoch);
            WaitForPublishedPreview();

            _session.DiscardPreview();

            Assert.That(_session.QueuedPrefetchCount, Is.Zero,
                "the queued neighbours are dropped with the preview");
            WaitForPrefetchIdle();
            int settled = _session.PrefetchBuilds;

            Assert.That(_session.HasPreview, Is.False);
            Assert.That(_session.TryApplyCompletedRetime(out _), Is.False,
                "a prefetched plan cannot resurrect a discarded preview");
            Assert.That(_session.PreviewDurationSeconds, Is.NaN);
            Assert.That(_session.PrefetchBuilds, Is.EqualTo(settled),
                "no new neighbour is queued after the discard");
        }

        /// <summary>
        /// A real retime that arrives while a neighbour is building waits for
        /// that one build and no more: an in-flight build cannot be cancelled,
        /// so one build is the prefetch's latency tail. That build is a build's
        /// own cost, not the warm retime's — the plot queues its lower
        /// neighbours first, and those sit near the floor at Mars. The queued
        /// neighbours are replaced by the ask's own direction at once.
        /// </summary>
        [Test]
        public void ARetimeArrivingMidPrefetchWaitsAtMostOneBuild()
        {
            _session.PlotAsync("mars", _epoch);
            WaitForPublishedPreview();
            WaitUntil(() => _session.IsPrefetchBuilding,
                "the plot's prefetch never started");

            double target = 1.5 * _session.PreviewMinimumSeconds;
            double[] before = _session.QueuedPrefetchSeconds();
            long started = Stopwatch.GetTimestamp();
            Assert.That(_session.RequestPreviewDuration(target), Is.True);

            double[] after = _session.QueuedPrefetchSeconds();
            Assert.That(after, Is.Not.Empty,
                "the ask queues its own neighbours ahead");
            Assert.That(after, Is.All.GreaterThan(target),
                "the stale neighbours are replaced by the new direction's");
            if (before.Length > 0)
            {
                Assert.That(before, Is.All.LessThan(target),
                    "the plot's queued neighbours were below the new ask");
            }

            TrajectoryPlan published = WaitForPublishedRetime();
            double waited = (Stopwatch.GetTimestamp() - started) * 1000.0
                            / Stopwatch.Frequency;

            // The same duration, built on this thread with no worker beside it,
            // and the neighbour the plot had queued: the wait is at most that
            // in-flight prefetch plus this ask's own build.
            ShipState departure = _session.State.WithJulianDate(_epoch);
            double neighbour = StepSeconds(_session.PreviewMinimumSeconds,
                _session.PreviewMaximumSeconds, 7);

            var watch = Stopwatch.StartNew();
            TrajectoryPlan reference = _planner.PlanAtDuration(departure, "mars", target);
            double oneBuild = watch.Elapsed.TotalMilliseconds;

            watch.Restart();
            _planner.PlanAtDuration(departure, "mars", neighbour);
            double prefetchBuild = watch.Elapsed.TotalMilliseconds;

            TestContext.WriteLine($"mid-prefetch retime: {waited:F0} ms against a " +
                $"{oneBuild:F0} ms ask build and a {prefetchBuild:F0} ms neighbour " +
                $"({waited / oneBuild:F2} ask builds), queued prefetch " +
                $"{_session.QueuedPrefetchCount}");

            Assert.That(published.FlightTimeSeconds, Is.EqualTo(target).Within(1e-3));
            Assert.That(reference.IsFeasible, Is.True);
            Assert.That(waited,
                Is.LessThanOrEqualTo((prefetchBuild + oneBuild) * 1.5 + 300.0),
                "the ask waits for the in-flight prefetch plus its own build, not a third; " +
                "the window's first step is the slow short coast");
        }

        // --- Route choice: the candidate model and the session's selection ----

        private RouteOption Route(RouteKind kind) =>
            _session.RouteOptions.FirstOrDefault(option => option.Kind == kind);

        private RouteCandidate Candidate(CoastBranch branch, SecondBurnSense sense) =>
            new RouteCandidate(RouteKind.Cheapest,
                RouteCandidate.LabelFor(RouteKind.Cheapest), _epoch, branch, sense);

        /// <summary>
        /// The default route is the fastest row, and that row's plan is the plan
        /// the plot publishes — the start trip, not a separate minimum. The
        /// window's <see cref="TripPlanner.PlanFastest"/> remains the slider's
        /// left end, so a player who ignores the list keeps the behaviour and
        /// the camera they had, and no row shows a plan the screen does not
        /// hold.
        /// </summary>
        [Test]
        public void TheDefaultRouteIsThePlottedFastest()
        {
            Assert.That(_session.RouteOptions, Is.Empty,
                "no route list exists before a plot");
            Assert.That(_session.SelectRoute(RouteKind.Fastest), Is.False);

            TrajectoryPlan start = _session.Plot("mars", _epoch);
            RouteOption fastest = Route(RouteKind.Fastest);
            TrajectoryPlan reference = _planner.PlanFastest(
                _session.State.WithJulianDate(_epoch), "mars");

            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Fastest));
            Assert.That(fastest, Is.Not.Null);
            Assert.That(fastest.IsBuilt, Is.True);
            Assert.That(fastest.IsSelectable, Is.True);
            Assert.That(fastest.Refusal, Is.EqualTo(CoastRefusal.None));

            TestContext.WriteLine($"route fastest {fastest.Plan.FlightTimeDays:F5} d, " +
                $"{fastest.Plan.DeltaVMps / 1000.0:F1} km/s; " +
                $"plot publishes {start.FlightTimeDays:F5} d; " +
                $"window minimum {reference.FlightTimeDays:F5} d");

            Assert.That(fastest.Plan, Is.SameAs(start),
                "the fastest row is the plan the plot published");
            Assert.That(fastest.Plan.FlightTimeSeconds,
                Is.EqualTo(start.FlightTimeSeconds), "matching flight time");
            Assert.That(fastest.Plan.DeltaVMps, Is.EqualTo(start.DeltaVMps),
                "matching delta-v");
            Assert.That(fastest.Plan.ArrivalJulianDate,
                Is.EqualTo(start.ArrivalJulianDate), "matching arrival");

            Assert.That(_session.PreviewMinimumSeconds,
                Is.EqualTo(reference.FlightTimeSeconds),
                "the slider's left end stays the window's PlanFastest");
            Assert.That(start, Is.Not.SameAs(reference),
                "the plot publishes the start trip, not the window minimum");

            // The plot offers the comparison rows but builds none of them, and
            // the powered and sprint rows sit between the cheapest row and the
            // window, in that order.
            Assert.That(_session.RouteOptions.Count, Is.EqualTo(5),
                "fastest, cheapest, powered, sprint, next window");
            Assert.That(_session.RouteOptions[0].Kind, Is.EqualTo(RouteKind.Fastest));
            Assert.That(_session.RouteOptions[1].Kind, Is.EqualTo(RouteKind.Cheapest));
            Assert.That(_session.RouteOptions[2].Kind, Is.EqualTo(RouteKind.Powered));
            Assert.That(_session.RouteOptions[3].Kind, Is.EqualTo(RouteKind.Sprint));
            Assert.That(_session.RouteOptions[4].Kind, Is.EqualTo(RouteKind.NextWindow));

            RouteOption powered = Route(RouteKind.Powered);
            Assert.That(powered.IsBuilt, Is.False, "the plot builds no powered plan");
            Assert.That(powered.IsSelectable, Is.True);
            Assert.That(powered.Refusal, Is.EqualTo(CoastRefusal.None));
            Assert.That(double.IsNaN(powered.NextWindowJulianDate), Is.True);
            Assert.That(powered.Candidate.Family, Is.EqualTo(RouteFamily.Powered));

            RouteOption sprint = Route(RouteKind.Sprint);
            Assert.That(sprint.Label, Is.EqualTo("Sprint"));
            Assert.That(sprint.IsBuilt, Is.False, "the plot builds no sprint plan");
            Assert.That(sprint.IsSelectable, Is.True);
            Assert.That(sprint.Refusal, Is.EqualTo(CoastRefusal.None));
            Assert.That(double.IsNaN(sprint.NextWindowJulianDate), Is.True);
            Assert.That(sprint.Candidate.Family, Is.EqualTo(RouteFamily.Sprint));
            Assert.That(Route(RouteKind.Cheapest).IsBuilt, Is.False);
            Assert.That(_session.RouteBuilds, Is.Zero,
                "the plot leaves every comparison row for a selection");
        }

        /// <summary>
        /// Selecting the cheapest row builds the window's slow end on the
        /// worker and publishes it. The slow end is the lowest delta-v trip in
        /// the measured window, and the selection drives the slider's window and
        /// Begin without moving the ship.
        /// </summary>
        [Test]
        public void SelectingTheCheapestRouteBuildsTheSlowEndAndPublishesIt()
        {
            _session.Plot("mars", _epoch);
            RouteOption fastest = Route(RouteKind.Fastest);
            RouteOption cheapest = Route(RouteKind.Cheapest);
            double minimum = _session.PreviewMinimumSeconds;
            double maximum = _session.PreviewMaximumSeconds;

            Assert.That(cheapest, Is.Not.Null, "the cheapest row is offered by the plot");
            Assert.That(cheapest.IsBuilt, Is.False, "and built only when it is selected");
            Assert.That(cheapest.IsSelectable, Is.True);

            Assert.That(_session.SelectRoute(RouteKind.Cheapest), Is.True);
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Cheapest));
            Assert.That(_session.IsRoutePending, Is.True,
                "the row reads as pending until its plan lands");

            TrajectoryPlan plan = WaitForPublishedPreview();

            TestContext.WriteLine($"cheapest {plan.FlightTimeDays:F5} d, " +
                $"{plan.DeltaVMps / 1000.0:F1} km/s, window " +
                $"{minimum / JulianDate.SecondsPerDay:F5}-" +
                $"{maximum / JulianDate.SecondsPerDay:F5} d");

            Assert.That(plan.IsFeasible, Is.True);
            Assert.That(plan.FlightTimeSeconds, Is.EqualTo(maximum).Within(1e-3),
                "the cheapest trip is the window's slow end");
            Assert.That(plan.DeltaVMps,
                Is.LessThanOrEqualTo(fastest.Plan.DeltaVMps),
                "the slow end is the lowest delta-v trip in the window");
            Assert.That(_session.Preview, Is.SameAs(plan));
            Assert.That(cheapest.Plan, Is.SameAs(plan),
                "the row carries the plan it published");
            Assert.That(_session.IsRoutePending, Is.False);

            Assert.That(_session.PreviewMinimumSeconds, Is.EqualTo(minimum),
                "the slider's window belongs to the target, not to the row");
            Assert.That(_session.PreviewMaximumSeconds, Is.EqualTo(maximum));

            TrajectoryPlan flown = _session.Begin("mars", _epoch);

            Assert.That(flown, Is.SameAs(plan), "Begin flies the selected route");
            Assert.That(flown.FlightTimeSeconds, Is.EqualTo(maximum).Within(1e-3));
            Assert.That(_session.HasPreview, Is.False, "Begin consumes the preview");
            Assert.That(_session.Status, Is.EqualTo(FlightStatus.Flying));
        }

        /// <summary>
        /// Selecting the powered row builds the accelerate/coast/decelerate
        /// crossing at the trip time the default plan already shows, on the
        /// worker, and publishes it. The row is a comparison at the time on
        /// screen, not a new duration, so the published plan's flight time is the
        /// plotted plan's and the slider's window does not move.
        /// </summary>
        [Test]
        public void SelectingThePoweredRouteBuildsTheDefaultTimeAndPublishesIt()
        {
            TrajectoryPlan start = _session.Plot("mars", _epoch);
            RouteOption powered = Route(RouteKind.Powered);
            double duration = start.FlightTimeSeconds;
            double minimum = _session.PreviewMinimumSeconds;
            double maximum = _session.PreviewMaximumSeconds;
            int builds = _session.RouteBuilds;

            Assert.That(powered, Is.Not.Null, "the powered row is offered by the plot");
            Assert.That(powered.IsBuilt, Is.False, "and built only when it is selected");
            Assert.That(powered.IsSelectable, Is.True);
            Assert.That(powered.Candidate.Family, Is.EqualTo(RouteFamily.Powered));

            Assert.That(_session.SelectRoute(RouteKind.Powered), Is.True);
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Powered));
            Assert.That(_session.IsRoutePending, Is.True,
                "the row reads as pending until its plan lands");

            TrajectoryPlan plan = WaitForPublishedPreview();

            TestContext.WriteLine($"powered {plan.FlightTimeDays:F5} d, " +
                $"{plan.DeltaVMps / 1000.0:F1} km/s, plot {duration / JulianDate.SecondsPerDay:F5} d");

            Assert.That(plan.IsFeasible, Is.True, plan.InfeasibleReason);
            Assert.That(plan.FlightTimeSeconds, Is.EqualTo(duration).Within(1.0),
                "the powered trip is the default plan's trip time");
            Assert.That(plan.Arcs.Any(arc =>
                    arc.Phase == FlightPhase.Cruise && arc.IsFiniteBurn),
                Is.True, "the crossing accelerates");
            Assert.That(_session.Preview, Is.SameAs(plan));
            Assert.That(powered.Plan, Is.SameAs(plan), "the row carries its plan");
            Assert.That(_session.RouteBuilds, Is.EqualTo(builds + 1));
            Assert.That(_session.IsRoutePending, Is.False);
            Assert.That(_session.PreviewMinimumSeconds, Is.EqualTo(minimum),
                "the slider's window belongs to the target, not to the row");
            Assert.That(_session.PreviewMaximumSeconds, Is.EqualTo(maximum));
        }

        /// <summary>
        /// Selecting the sprint row publishes the nav computer's **minimum**, the
        /// full-blast zero-coast crossing the window already solved — not the
        /// start trip the fastest row shows. There is no build and no duration:
        /// the plan's time is the crossing's output, so the row is keyed by its
        /// family alone and fills no retime slot.
        /// Measured at the epoch, Gateway → Mars at 0.3 g is **6.66965 d /
        /// 1,538,095 m/s** in seven arcs, against the 8.55319 d start trip the
        /// plot publishes.
        /// </summary>
        [Test]
        public void SelectingTheSprintRoutePublishesTheWindowMinimumWithoutABuild()
        {
            TrajectoryPlan plot = _session.Plot("mars", _epoch);
            RouteOption sprint = Route(RouteKind.Sprint);
            double minimum = _session.PreviewMinimumSeconds;
            double maximum = _session.PreviewMaximumSeconds;
            int builds = _session.RouteBuilds;

            Assert.That(sprint, Is.Not.Null, "the sprint row is offered by the plot");
            Assert.That(sprint.Label, Is.EqualTo("Sprint"));
            Assert.That(sprint.IsBuilt, Is.False, "the plot builds no sprint plan");
            Assert.That(sprint.IsSelectable, Is.True);
            Assert.That(sprint.Candidate.Family, Is.EqualTo(RouteFamily.Sprint));

            Assert.That(_session.SelectRoute(RouteKind.Sprint), Is.True);
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Sprint));
            Assert.That(_session.IsRoutePending, Is.False,
                "the window's minimum is already solved, so nothing is building");

            TrajectoryPlan plan = _session.Preview;

            TestContext.WriteLine($"sprint {plan.FlightTimeDays:F5} d, " +
                $"{plan.DeltaVMps / 1000.0:F1} km/s, plot " +
                $"{plot.FlightTimeDays:F5} d, minimum " +
                $"{minimum / JulianDate.SecondsPerDay:F5} d");

            Assert.That(plan.IsFeasible, Is.True, plan.InfeasibleReason);
            Assert.That(plan.FlightTimeDays, Is.EqualTo(6.66965).Within(0.01),
                "the nav minimum's own time");
            Assert.That(plan.DeltaVMps, Is.EqualTo(1_538_095.0).Within(5_000.0),
                "the measured 0.3 g full-blast crossing");
            Assert.That(plan.FlightTimeSeconds, Is.EqualTo(minimum).Within(1e-6),
                "the sprint is the slider's left end, the nav minimum");
            Assert.That(plan.FlightTimeSeconds, Is.LessThan(plot.FlightTimeSeconds),
                "faster than the start trip the fastest row publishes");
            Assert.That(plan.Arcs.Any(arc =>
                    arc.Phase == FlightPhase.Cruise && arc.IsFiniteBurn),
                Is.True, "the full-blast crossing accelerates");
            Assert.That(_session.Preview, Is.SameAs(plan));
            Assert.That(sprint.Plan, Is.SameAs(plan), "the row carries its plan");
            Assert.That(_session.RouteBuilds, Is.EqualTo(builds),
                "the sprint selection builds nothing");
            Assert.That(_session.PreviewMinimumSeconds, Is.EqualTo(minimum),
                "the slider's window belongs to the target, not to the row");
            Assert.That(_session.PreviewMaximumSeconds, Is.EqualTo(maximum));
            Assert.That(_session.HasCachedPlanFor(sprint.Candidate,
                    plan.FlightTimeSeconds), Is.False,
                "a sprint is keyed by its family, not by a duration");
        }

        /// <summary>
        /// A slider retime on a sprint selection ignores the requested duration
        /// and rebuilds the nav minimum: the row is defined by the minimum, so
        /// the handle moves but the trip does not. Nothing is cached under the
        /// asked duration, because no such plan exists.
        /// </summary>
        [Test]
        public void ASprintRetimeIgnoresTheDurationAndKeepsTheMinimum()
        {
            _session.Plot("mars", _epoch);
            Assert.That(_session.SelectRoute(RouteKind.Sprint), Is.True);
            TrajectoryPlan sprint = _session.Preview;
            RouteOption row = Route(RouteKind.Sprint);
            double asked = _session.PreviewMinimumSeconds
                           + (_session.PreviewMaximumSeconds
                              - _session.PreviewMinimumSeconds) / 10.0;

            TrajectoryPlan retimed = _session.SetPreviewDuration(asked);

            Assert.That(retimed, Is.Not.SameAs(sprint),
                "the retime rebuilds rather than returning the cache entry");
            Assert.That(retimed.FlightTimeSeconds,
                Is.EqualTo(sprint.FlightTimeSeconds).Within(1.0),
                "the minimum is the answer, not the asked duration");
            Assert.That(retimed.DeltaVMps, Is.EqualTo(sprint.DeltaVMps).Within(1.0));
            Assert.That(_session.Preview, Is.SameAs(retimed));
            Assert.That(_session.HasCachedPlanFor(row.Candidate, asked), Is.False,
                "the sprint fills no duration slot");
        }

        /// <summary>
        /// The slider's async path on a sprint selection: `RequestPreviewDuration`
        /// queues the family's minimum on the worker, and the finished plan
        /// publishes through `TryApplyCompletedRetime` even though its flight time
        /// is not the asked duration. Nothing lands in the duration-keyed retime
        /// cache, because a sprint has no such slot.
        /// </summary>
        [Test]
        public void ASprintRetimeThroughTheWorkerPublishesTheNavMinimum()
        {
            _session.Plot("mars", _epoch);
            Assert.That(_session.SelectRoute(RouteKind.Sprint), Is.True);
            TrajectoryPlan sprint = _session.Preview;
            RouteOption row = Route(RouteKind.Sprint);
            double asked = _session.PreviewMinimumSeconds
                           + (_session.PreviewMaximumSeconds
                              - _session.PreviewMinimumSeconds) / 10.0;

            Assert.That(asked, Is.GreaterThan(_session.PreviewMinimumSeconds));

            Assert.That(_session.RequestPreviewDuration(asked), Is.True);
            WaitUntil(() => _session.IsRetimeBuilding, "the sprint retime never started");
            WaitUntil(() => !_session.IsRetimeBuilding, "the sprint retime never finished");

            Assert.That(_session.TryApplyCompletedRetime(out TrajectoryPlan published),
                Is.True, "the worker's sprint plan publishes");
            Assert.That(published.IsFeasible, Is.True, published.InfeasibleReason);
            Assert.That(published.FlightTimeSeconds,
                Is.EqualTo(sprint.FlightTimeSeconds).Within(1.0),
                "the nav minimum is the answer, not the asked duration");
            Assert.That(published.FlightTimeSeconds,
                Is.EqualTo(_session.PreviewMinimumSeconds).Within(1e-6),
                "the published plan is the slider's left end");
            Assert.That(published.FlightTimeSeconds,
                Is.Not.EqualTo(asked).Within(60.0),
                "the asked duration is not the trip");
            Assert.That(_session.Preview, Is.SameAs(published));
            Assert.That(row.Plan, Is.SameAs(published), "the row carries the plan");
            Assert.That(_session.HasCachedPlanFor(row.Candidate, asked), Is.False,
                "the sprint fills no duration slot");
            Assert.That(_session.TakeRetimeFailure(), Is.Null);
        }

        /// <summary>
        /// The two families keep their own cache slots at the same duration. A
        /// coast plan and a powered plan are different builds — the powered row
        /// reads the retime cache under its own geometry — so selecting the
        /// cheapest row again returns the cheapest plan, not the powered one.
        /// </summary>
        [Test]
        public void ACoastAndAPoweredPlanAtTheSameDurationKeepTheirOwnSlots()
        {
            _session.Plot("mars", _epoch);

            Assert.That(_session.SelectRoute(RouteKind.Cheapest), Is.True);
            TrajectoryPlan coast = WaitForPublishedPreview();
            double duration = coast.FlightTimeSeconds;

            Assert.That(_session.SelectRoute(RouteKind.Powered), Is.True);
            TrajectoryPlan powered = WaitForPublishedPreview();

            TestContext.WriteLine($"coast {coast.FlightTimeDays:F5} d / " +
                $"{coast.DeltaVMps / 1000.0:F1} km/s, powered " +
                $"{powered.FlightTimeDays:F5} d / {powered.DeltaVMps / 1000.0:F1} km/s");

            Assert.That(powered.FlightTimeSeconds, Is.EqualTo(duration).Within(1.0),
                "the powered row builds at the same duration");
            Assert.That(powered, Is.Not.SameAs(coast),
                "the two families build their own plans");

            Assert.That(_session.SelectRoute(RouteKind.Cheapest), Is.True);
            Assert.That(_session.Preview, Is.SameAs(coast),
                "the cheapest plan is read from its own family's slot");
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Cheapest));
            Assert.That(Route(RouteKind.Powered).Plan, Is.SameAs(powered),
                "and the powered row keeps the plan it built");
        }

        /// <summary>
        /// A powered build that refuses does not replace the route on screen. The
        /// row keeps the refusal so its click can explain it, the selection
        /// returns to the fastest row, and the published preview and the route
        /// line are the ones the player already had. Measured at the epoch,
        /// Gateway → Mars at 0.3 g is refused just above the window minimum: at
        /// 6.7 d the short-coast seam does not close, while the minimum itself
        /// returns the burn-only crossing.
        /// </summary>
        [Test]
        public void ARefusedPoweredBuildLeavesThePreviewAndReturnsToFastest()
        {
            _session.Plot("mars", _epoch);
            _session.SetPreviewDuration(6.7 * JulianDate.SecondsPerDay);
            TrajectoryPlan published = _session.Preview;
            Assert.That(published, Is.Not.Null);
            Assert.That(published.IsFeasible, Is.True, published.InfeasibleReason);

            Assert.That(_session.SelectRoute(RouteKind.Powered), Is.True);
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Powered));

            WaitUntil(() => !_session.IsRoutePending,
                "the powered build never finished");

            Assert.That(_session.TryApplyCompletedPreview(out TrajectoryPlan refused),
                Is.False, "an infeasible powered build is not published");
            Assert.That(refused, Is.Null);
            Assert.That(_session.Preview, Is.SameAs(published),
                "the route on screen is unchanged");
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Fastest),
                "the selection returns to the fastest row");
            Assert.That(Route(RouteKind.Powered).Plan, Is.Not.Null);
            Assert.That(Route(RouteKind.Powered).Plan.IsFeasible, Is.False,
                "the row carries the refusal it built");
            Assert.That(_session.TakePreviewFailure(), Is.Not.Empty,
                "the failure text names the reason");
        }

        /// <summary>
        /// A refused powered build returns to the row the player came from, not
        /// to Fastest by default. Measured at the epoch from Jupiter at 0.3 g to
        /// Earth: the cheapest row publishes the window's slow end, 245.85551 d,
        /// and the powered crossing refuses there, so the plan on screen is still
        /// the cheapest row's and the selection must say so.
        /// </summary>
        [Test]
        public void ARefusedPoweredBuildReturnsToTheRowThePlayerCameFrom()
        {
            _session.Place(ConicParkingOrbit("jupiter"));
            _session.Plot("earth", _epoch);
            double maximum = _session.PreviewMaximumSeconds;

            Assert.That(_session.SelectRoute(RouteKind.Cheapest), Is.True);
            TrajectoryPlan cheapest = WaitForPublishedPreview();
            Assert.That(cheapest.FlightTimeSeconds, Is.EqualTo(maximum).Within(1e-3),
                "the cheapest row builds the window's slow end");

            Assert.That(_session.SelectRoute(RouteKind.Powered), Is.True);
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Powered));

            WaitUntil(() => !_session.IsRoutePending,
                "the powered build never finished");

            Assert.That(_session.TryApplyCompletedPreview(out _), Is.False,
                "the powered crossing refuses at the window's slow end");
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Cheapest),
                "the gold row returns to the plan still on screen");
            Assert.That(_session.Preview, Is.SameAs(cheapest),
                "the cheapest plan is unchanged");
            Assert.That(Route(RouteKind.Cheapest).Plan, Is.SameAs(cheapest));
            Assert.That(Route(RouteKind.Powered).Plan, Is.Not.Null);
            Assert.That(Route(RouteKind.Powered).Plan.IsFeasible, Is.False,
                "the powered row keeps its refusal");
        }

        /// <summary>
        /// A powered retime that refuses is a failed comparison, not a route: the
        /// published plan stays, the refusal is recorded, and nothing is cached.
        /// Measured at the epoch, Gateway → Mars at 0.3 g refuses just above the
        /// window minimum — at 6.7 d the short-coast seam does not close. The
        /// synchronous twin behaves the same way.
        /// </summary>
        [Test]
        public void APoweredRetimeThatRefusesKeepsThePublishedPlanAndCachesNothing()
        {
            _session.Plot("mars", _epoch);
            Assert.That(_session.SelectRoute(RouteKind.Powered), Is.True);
            TrajectoryPlan powered = WaitForPublishedPreview();
            double refusedSeconds = 6.7 * JulianDate.SecondsPerDay;

            Assert.That(_session.RequestPreviewDuration(refusedSeconds), Is.True);
            WaitUntil(() => _session.IsRetimeBuilding, "the retime never started");
            WaitUntil(() => !_session.IsRetimeBuilding, "the retime never finished");

            Assert.That(_session.TryApplyCompletedRetime(out TrajectoryPlan refused),
                Is.False, "a refused powered retime is not published");
            Assert.That(refused, Is.Null);
            Assert.That(_session.Preview, Is.SameAs(powered),
                "the plan on screen is unchanged");
            Assert.That(_session.TakeRetimeFailure(), Does.StartWith("powered route: "),
                "the failure names the powered family");

            Assert.That(_session.SetPreviewDuration(refusedSeconds),
                Is.SameAs(powered), "the synchronous twin keeps it too");
            Assert.That(_session.Preview, Is.SameAs(powered));
            Assert.That(_session.HasCachedPlanFor(
                    Route(RouteKind.Powered).Candidate, refusedSeconds),
                Is.False, "a refusal is not cached");
        }

        /// <summary>
        /// A powered rebuild is asked for by the selected row, so a refusal keeps
        /// that row and its previous plan instead of returning to another row or
        /// putting the refusal where a plan was. Measured at the epoch from
        /// Jupiter at 0.3 g to Earth: the powered crossing publishes at 52.76016
        /// d, and a burn-level change to 1 g re-solves it as a refusal.
        /// </summary>
        [Test]
        public void ARefusedPoweredRebuildKeepsTheRowAndItsPreviousPlan()
        {
            _session.Place(ConicParkingOrbit("jupiter"));
            _session.Plot("earth", _epoch);
            Assert.That(_session.SelectRoute(RouteKind.Powered), Is.True);
            TrajectoryPlan powered = WaitForPublishedPreview();
            RouteOption row = Route(RouteKind.Powered);
            Assert.That(row.Plan, Is.SameAs(powered));

            _session.SetBurnLevel(1.0);
            WaitUntil(() => !_session.IsPreviewPending("earth"),
                "the powered rebuild never finished");

            Assert.That(_session.TryApplyCompletedPreview(out _), Is.False,
                "the 1 g rebuild refuses");
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Powered),
                "a rebuild keeps the row that asked for it");
            Assert.That(row.Plan, Is.SameAs(powered),
                "the row keeps its previous plan, not the refusal");
            Assert.That(_session.Preview, Is.SameAs(powered),
                "the route on screen is unchanged");
            Assert.That(_session.TakePreviewFailure(), Does.StartWith("powered route: "),
                "the failure is recorded for the panel");
        }

        /// <summary>
        /// A refused powered retime must not publish over a row selected while it
        /// was building. The gate is in the worker's completion, where the
        /// request's family is known: selecting another row does not bump the
        /// retime generation, so an apply-time check alone would see the new
        /// selection's coast family and publish the refusal.
        /// </summary>
        [Test]
        public void APoweredRetimeRefusalDoesNotPublishOverANewSelection()
        {
            _session.Plot("mars", _epoch);
            Assert.That(_session.SelectRoute(RouteKind.Powered), Is.True);
            WaitForPublishedPreview();
            TrajectoryPlan fastest = Route(RouteKind.Fastest).Plan;

            Assert.That(_session.RequestPreviewDuration(
                6.7 * JulianDate.SecondsPerDay), Is.True);
            WaitUntil(() => _session.IsRetimeBuilding, "the retime never started");

            Assert.That(_session.SelectRoute(RouteKind.Fastest), Is.True);
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Fastest));
            Assert.That(_session.Preview, Is.SameAs(fastest));

            WaitUntil(() => !_session.IsRetimeBuilding, "the retime never finished");

            Assert.That(_session.TryApplyCompletedRetime(out _), Is.False,
                "a refused powered retime never publishes over the new selection");
            Assert.That(_session.Preview, Is.SameAs(fastest),
                "the fastest plan is still on screen");
            Assert.That(_session.TakeRetimeFailure(), Does.StartWith("powered route: "));
        }

        /// <summary>
        /// The plot builds the speed row it already solved and no cheapest
        /// plan: the background work a plot leaves behind is the fastest row's
        /// prefetched neighbours, which cost the plot nothing on the main
        /// thread.
        /// </summary>
        [Test]
        public void ThePlotBuildsNoCheapestPlan()
        {
            _session.Plot("mars", _epoch);

            Assert.That(_session.RouteBuilds, Is.Zero,
                "a plot builds the fastest row only");
            Assert.That(Route(RouteKind.Cheapest).IsBuilt, Is.False);

            _session.PlotAsync("mars", _epoch + 0.25);
            WaitForPublishedPreview();
            WaitForPrefetchIdle();

            TestContext.WriteLine($"plot builds {_session.RouteBuilds}, " +
                $"prefetch builds {_session.PrefetchBuilds}");

            Assert.That(_session.RouteBuilds, Is.Zero,
                "the plot's prefetch fills the fastest row's neighbours, " +
                "not the cheapest trip");
            Assert.That(Route(RouteKind.Cheapest).IsBuilt, Is.False);
        }

        /// <summary>
        /// A window, a plan and a pin seed belong to the candidate geometry
        /// that built them. The long-way branch is not shipped, so the plan a
        /// long-way lookup would build is the short-way one; the key is what
        /// keeps the two apart, and the same holds for the second burn's sense.
        /// </summary>
        [Test]
        public void APlanOrSeedBuiltForOneCandidateIsNotReadByAnother()
        {
            TrajectoryPlan plotted = _session.Plot("mars", _epoch);
            double seconds = plotted.FlightTimeSeconds;

            RouteCandidate shortWay = Candidate(CoastBranch.ShortWay,
                SecondBurnSense.Brake);
            RouteCandidate longWay = Candidate(CoastBranch.LongWay,
                SecondBurnSense.Brake);
            RouteCandidate accelerate = Candidate(CoastBranch.ShortWay,
                SecondBurnSense.Accelerate);

            Assert.That(_session.HasCachedWindowFor(shortWay), Is.True,
                "the plot solved the short-way window");
            Assert.That(_session.HasCachedWindowFor(longWay), Is.False,
                "a long-way candidate does not read a short-way window");
            Assert.That(_session.HasCachedWindowFor(accelerate), Is.False,
                "an accelerating candidate does not read a braking window");

            Assert.That(_session.HasCachedPlanFor(shortWay, seconds), Is.True);
            Assert.That(_session.HasCachedPlanFor(longWay, seconds), Is.False,
                "a long-way candidate does not read a short-way plan");
            Assert.That(_session.HasCachedPlanFor(accelerate, seconds), Is.False,
                "an accelerating candidate does not read a braking plan");

            Assert.That(_session.CachedSeedFor(shortWay, seconds).IsValid, Is.True,
                "the start trip carries the pin a neighbour may start from");
            Assert.That(_session.CachedSeedFor(longWay, seconds).IsValid, Is.False,
                "a long-way seed is never handed to a short-way build");
            Assert.That(_session.CachedSeedFor(accelerate, seconds).IsValid, Is.False,
                "an accelerating seed is never handed to a braking build");
        }

        /// <summary>
        /// The prefetch is armed from the selected row: it queues the
        /// neighbours around that row's own trip, with that row's candidate
        /// geometry, and it never publishes or moves the handle.
        /// </summary>
        [Test]
        public void ThePrefetchFollowsTheSelectedRouteAndNeverPublishes()
        {
            _session.PlotAsync("mars", _epoch);
            WaitForPublishedPreview();
            WaitForPrefetchIdle();

            int builds = _session.PrefetchBuilds;
            int routeBuilds = _session.RouteBuilds;

            Assert.That(_session.SelectRoute(RouteKind.Cheapest), Is.True);
            TrajectoryPlan cheapest = WaitForPublishedPreview();
            WaitForPrefetchIdle();

            double step = (_session.PreviewMaximumSeconds - _session.PreviewMinimumSeconds)
                          / (SolarSystemHud.TimeSliderSteps - 1);
            double neighbour = _session.PreviewMaximumSeconds - step;

            TestContext.WriteLine($"prefetch after the cheapest route: " +
                $"{_session.PrefetchBuilds - builds} neighbours, " +
                $"{_session.RouteBuilds - routeBuilds} route build");

            Assert.That(_session.RouteBuilds, Is.EqualTo(routeBuilds + 1));
            Assert.That(_session.PrefetchBuilds, Is.GreaterThan(builds),
                "the prefetch re-arms around the selected route's trip");
            Assert.That(_session.HasCachedPlanAt(neighbour), Is.True,
                "the neighbour below the slow end is filled");
            Assert.That(_session.Preview, Is.SameAs(cheapest),
                "a prefetch never publishes");
            Assert.That(_session.TryApplyCompletedRetime(out _), Is.False);
            Assert.That(_session.PreviewDurationSeconds,
                Is.EqualTo(cheapest.FlightTimeSeconds));
        }

        /// <summary>
        /// A cheapest selection that arrives while the fastest row's prefetch is
        /// building is the newest ask: it publishes the cheapest plan, and the
        /// prefetch — which has no publisher — cannot overtake it.
        /// </summary>
        [Test]
        public void ACheapestSelectionDuringAFastestPrefetchPublishesTheCheapest()
        {
            _session.PlotAsync("mars", _epoch);
            WaitForPublishedPreview();
            WaitUntil(() => _session.IsPrefetchBuilding,
                "the plot's prefetch never started");

            Assert.That(_session.SelectRoute(RouteKind.Cheapest), Is.True);
            Assert.That(_session.IsRoutePending, Is.True);
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Cheapest));

            TrajectoryPlan published = WaitForPublishedPreview();

            Assert.That(published.FlightTimeSeconds,
                Is.EqualTo(_session.PreviewMaximumSeconds).Within(1e-3),
                "the selection publishes over the prefetch, which publishes nothing");
            Assert.That(_session.Preview, Is.SameAs(published));
        }

        /// <summary>
        /// A fastest selection that arrives while the cheapest plan is building
        /// publishes the fastest row at once and supersedes the cheaper build:
        /// the generation and the candidate both have to match before a build
        /// may publish.
        /// </summary>
        [Test]
        public void AFastestSelectionDuringACheapestBuildPublishesTheFastest()
        {
            _session.Plot("mars", _epoch);
            TrajectoryPlan fastest = Route(RouteKind.Fastest).Plan;

            Assert.That(_session.SelectRoute(RouteKind.Cheapest), Is.True);
            WaitUntil(() => _session.IsRetimeBuilding,
                "the cheapest build never started building");

            Assert.That(_session.SelectRoute(RouteKind.Fastest), Is.True);

            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Fastest));
            Assert.That(_session.Preview, Is.SameAs(fastest),
                "the fastest row publishes the plan it carries");
            Assert.That(_session.IsRoutePending, Is.False,
                "the cheaper build was superseded, not left dangling");

            WaitUntil(() => !_session.IsRetimeBuilding,
                "the superseded build never finished");

            Assert.That(_session.TryApplyCompletedPreview(out _), Is.False,
                "a superseded cheapest build must not publish over the selection");
            Assert.That(_session.Preview, Is.SameAs(fastest));
        }

        /// <summary>
        /// A refused fastest plan's next short-way window is a route row: it
        /// carries the refusal class and the date, and it is never selectable
        /// because its departure is in the future and that design is deferred.
        /// Nothing on a refused route is built.
        /// </summary>
        [Test]
        public void TheNextWindowRouteIsShownAndNeverSelected()
        {
            TrajectoryPlan refused = _session.Plot("saturn", _epoch);

            Assert.That(refused.IsFeasible, Is.False);
            Assert.That(refused.NextWindowKind,
                Is.EqualTo(NextWindowKind.ShortWayGeometry));

            RouteOption next = Route(RouteKind.NextWindow);

            Assert.That(next, Is.Not.Null, "the refused plan's window is a route row");
            Assert.That(next.NextWindowJulianDate,
                Is.EqualTo(refused.NextWindowJulianDate));
            Assert.That(next.Refusal, Is.EqualTo(CoastRefusal.ShortWayGeometry));
            Assert.That(next.IsSelectable, Is.False);
            Assert.That(next.IsBuilt, Is.False);

            Assert.That(Route(RouteKind.Fastest).IsSelectable, Is.False,
                "a refused fastest row cannot be selected");
            Assert.That(Route(RouteKind.Cheapest).IsSelectable, Is.False,
                "a route with no window has no cheap trip to offer");
            Assert.That(Route(RouteKind.Powered), Is.Null,
                "a refused route has no crossing to power across");
            Assert.That(Route(RouteKind.Sprint), Is.Null,
                "a refused route has no crossing to sprint across");
            Assert.That(_session.RouteOptions.Count, Is.EqualTo(3),
                "fastest, cheapest and the next window");
            Assert.That(_session.RouteOptions[2].Kind,
                Is.EqualTo(RouteKind.NextWindow));

            int builds = _session.RouteBuilds;

            Assert.That(_session.SelectRoute(RouteKind.NextWindow), Is.False);
            Assert.That(_session.SelectRoute(RouteKind.Sprint), Is.False);
            Assert.That(_session.SelectRoute(RouteKind.Powered), Is.False);
            Assert.That(_session.SelectRoute(RouteKind.Cheapest), Is.False);
            Assert.That(_session.SelectRoute(RouteKind.Fastest), Is.False);
            Assert.That(_session.RouteBuilds, Is.EqualTo(builds),
                "nothing on a refused route is built");
            Assert.That(_session.IsRoutePending, Is.False);
            Assert.That(_session.SelectedRoute, Is.EqualTo(RouteKind.Fastest));
        }

        /// <summary>The benchmark's Venus departure: the conic parking orbit's
        /// radius with a circular speed in the ecliptic plane.</summary>
        private ShipState VenusConicParkingOrbit() => ConicParkingOrbit("venus");

        /// <summary>A body's conic parking orbit, phased prograde to the body's
        /// own flight: the matrix's departure state.</summary>
        private ShipState ConicParkingOrbit(string bodyId)
        {
            BodyRuntime body = _model.Get(bodyId);
            _model.ComputeState(body, _epoch, out Vector3d position,
                out Vector3d velocity);
            double radius = ParkingOrbit.ConicRadiusM(body);
            double speed = TwoBody.CircularSpeedMps(body.Gm, radius);
            Vector3d planeVelocity = velocity
                - body.PoleEcliptic * Vector3d.Dot(velocity, body.PoleEcliptic);
            Vector3d tangent = planeVelocity.SqrMagnitude > 1.0
                ? planeVelocity.Normalized
                : body.EquatorY;
            Vector3d radial = Vector3d.Cross(tangent, body.PoleEcliptic).Normalized;
            return new ShipState(_epoch, position + radial * radius,
                velocity + tangent * speed);
        }

        private static void WaitUntil(Func<bool> condition, string message)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                if (watch.Elapsed.TotalSeconds > 20.0) Assert.Fail(message);
                Thread.Sleep(1);
            }
        }
    }
}
