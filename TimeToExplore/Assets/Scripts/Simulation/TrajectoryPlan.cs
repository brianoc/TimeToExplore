using System;
using System.Collections.Generic;
using TimeToExplore.Core;

namespace TimeToExplore.Simulation
{
    /// <summary>
    /// A complete Go To plan: an ordered chain of arcs from the ship's current
    /// state to a stable parking orbit around the target. A quintic chain is
    /// continuous in position, velocity and acceleration; a conic chain is
    /// continuous in position and acceleration and steps in velocity by its
    /// impulsive burns.
    /// </summary>
    public sealed class TrajectoryPlan
    {
        private readonly List<PlanArc> _arcs;

        public TrajectoryPlan(string targetId, double maxAccelerationMps2, List<PlanArc> arcs,
            ShipState departureState, ShipState arrivalState)
        {
            if (arcs == null || arcs.Count == 0)
                throw new ArgumentException("A plan needs at least one arc.", nameof(arcs));

            TargetId = targetId;
            MaxAccelerationMps2 = maxAccelerationMps2;
            _arcs = arcs;
            DepartureState = departureState;
            ArrivalState = arrivalState;
        }

        public string TargetId { get; }
        public double MaxAccelerationMps2 { get; }
        public IReadOnlyList<PlanArc> Arcs => _arcs;

        internal bool HasFullFieldFiniteBurn
        {
            get
            {
                foreach (PlanArc arc in _arcs)
                    if (arc.Path is FiniteBurnArc burn && burn.Gravity != null)
                        return true;
                return false;
            }
        }

        /// <summary>
        /// Bind every full-field finite burn to a caller-owned field. Two-body
        /// burns keep their null gravity field. Publication uses this to move a
        /// worker-built plan onto the main thread. Autopilot construction calls
        /// it again with a separate reference field, keeping reference queries
        /// out of the integrator's actual-state field.
        /// </summary>
        internal void RebindGravity(IGravityField gravity)
        {
            foreach (PlanArc arc in _arcs)
                if (arc.Path is FiniteBurnArc burn && burn.Gravity != null)
                    burn.RebindGravity(gravity);
        }

        /// <summary>Reference state at the start of the plan.</summary>
        public ShipState DepartureState { get; }

        /// <summary>Reference state at the end of the plan: the parking orbit for
        /// a planet target, or the hold point for a station.</summary>
        public ShipState ArrivalState { get; }

        public double DepartureJulianDate => _arcs[0].StartJulianDate;
        public double ArrivalJulianDate => _arcs[_arcs.Count - 1].EndJulianDate;

        public double FlightTimeSeconds => (ArrivalJulianDate - DepartureJulianDate) * JulianDate.SecondsPerDay;
        public double FlightTimeDays => FlightTimeSeconds / JulianDate.SecondsPerDay;

        public double PeakThrustMps2
        {
            get
            {
                double peak = 0.0;
                foreach (PlanArc arc in _arcs)
                    if (arc.PeakThrustMps2 > peak) peak = arc.PeakThrustMps2;
                return peak;
            }
        }

        public double PeakThrottle => MaxAccelerationMps2 > 0.0
            ? Math.Clamp(PeakThrustMps2 / MaxAccelerationMps2, 0.0, double.PositiveInfinity)
            : 0.0;

        public bool IsFeasible => string.IsNullOrEmpty(InfeasibleReason)
                                  && PeakThrustMps2 <= MaxAccelerationMps2 * (1.0 + 1e-6);

        /// <summary>Why the plan is not flyable, or null. A conic arrival that
        /// cannot be built reports the reason rather than a fake thrust, and a
        /// plan the drive cannot fly names the arc that needs the most thrust
        /// and the peak it requires.</summary>
        public string InfeasibleReason { get; internal set; }

        /// <summary>The refusal family beside the sentence: what a search
        /// branches on. <see cref="CoastRefusal.None"/> on a feasible plan.
        /// The sentence stays the text the HUD and the flight report show.</summary>
        public CoastRefusal Refusal => RefusalInfo.Refusal;

        /// <summary>The refusal class and the numbers the probe prints for it.
        /// <c>default</c> is <see cref="CoastRefusal.None"/> with no numbers,
        /// which is what a feasible plan carries.</summary>
        public CoastRefusalInfo RefusalInfo { get; internal set; }

        internal void SetRefusal(string reason, CoastRefusalInfo info)
        {
            InfeasibleReason = reason;
            RefusalInfo = info;
        }

        /// <summary>The arrival date of the next prograde-short window when the
        /// geometry scan found one, or <c>NaN</c>. Only a refused plan carries
        /// a date: a feasible plan flies now, so it has nothing to wait for.
        /// The HUD reports it as the next short-way window; it does not promise
        /// that a plan will exist then.</summary>
        public double NextWindowJulianDate { get; internal set; } = double.NaN;

        /// <summary>What <see cref="NextWindowJulianDate"/> is, when it is
        /// present. <see cref="TimeToExplore.Simulation.NextWindowKind.None"/>
        /// on a feasible plan and on a refusal a later window cannot fix.</summary>
        public NextWindowKind NextWindowKind { get; internal set; }

        /// <summary>Attach the geometry scan's next window to a refused plan.
        /// The refusal sentence and class are untouched: the plan still says
        /// why it cannot fly, and the date sits beside it.</summary>
        internal void SetNextWindow(double julianDate)
        {
            NextWindowJulianDate = julianDate;
            NextWindowKind = TimeToExplore.Simulation.NextWindowKind.ShortWayGeometry;
        }

        /// <summary>Name the arc that sets the peak when the plan is over the
        /// drive, and the thrust it needs. The planner calls this on every plan
        /// it returns; the build loop reads <see cref="IsFeasible"/> without it
        /// so a trial plan can still grow towards a longer, gentler trip.</summary>
        internal void EnsureInfeasibleReason()
        {
            if (!string.IsNullOrEmpty(InfeasibleReason)) return;
            if (PeakThrustMps2 <= MaxAccelerationMps2 * (1.0 + 1e-6)) return;

            PlanArc worst = null;
            foreach (PlanArc arc in _arcs)
                if (worst == null || arc.PeakThrustMps2 > worst.PeakThrustMps2) worst = arc;

            string reason = worst == null
                ? $"the plan peaks at {PeakThrustMps2:F1} m/s², above the " +
                  $"{MaxAccelerationMps2:F1} m/s² drive"
                : $"{ArcLabel(worst)} needs {worst.PeakThrustMps2:F1} m/s², above the " +
                  $"{MaxAccelerationMps2:F1} m/s² drive";
            SetRefusal(reason,
                new CoastRefusalInfo(CoastRefusalClassifier.Classify(reason)));
        }

        /// <summary>A short name for the arc in a rejection message: the same
        /// words the nav computer uses for it.</summary>
        private static string ArcLabel(PlanArc arc)
        {
            if (arc.IsFiniteBurn)
            {
                switch (arc.Phase)
                {
                    case FlightPhase.Cruise: return "the departure burn";
                    case FlightPhase.Capture: return "the brake";
                    case FlightPhase.Climb: return "the spiral departure";
                    default: return "the capture burn";
                }
            }

            if (arc.IsCoast) return "the coast";
            return arc.Phase == FlightPhase.Departure ? "the departure break" : "the powered arc";
        }

        public double DeltaVMps
        {
            get
            {
                double total = 0.0;
                foreach (PlanArc arc in _arcs)
                    total += arc.DeltaVMps + arc.EntryImpulseMps;
                return total;
            }
        }

        /// <summary>The dry mass the fuel readout is quoted against: the
        /// departure state's, or the design default when a caller has not set
        /// one.</summary>
        public double DryMassKg => DepartureState.DryMassKg > 0.0
            ? DepartureState.DryMassKg
            : ShipState.DefaultDryMassKg;

        /// <summary>Propellant the plan would burn for its
        /// <see cref="DeltaVMps"/>, from the rocket equation. A readout only:
        /// the ship has no finite tank and its mass does not change in flight
        /// yet.</summary>
        public double PropellantKg => FuelModel.PropellantKg(DeltaVMps, DryMassKg);

        /// <summary>Propellant as a fraction of the mass at departure, which is
        /// what the flight model's table calls the propellant fraction.</summary>
        public double PropellantFraction => FuelModel.PropellantFraction(DeltaVMps);

        /// <summary>Delta-v carried by impulsive burns at arc seams. For a conic
        /// capture these are the periapsis capture and the circularisation; the
        /// rest of the plan is the powered quintic's integrated thrust.</summary>
        public double ImpulseDeltaVMps
        {
            get
            {
                double total = 0.0;
                foreach (PlanArc arc in _arcs) total += arc.EntryImpulseMps;
                return total;
            }
        }

        /// <summary>Delta-v spent inside fixed-thrust burn arcs. Zero for the
        /// quintic and impulsive conic styles.</summary>
        public double FiniteBurnDeltaVMps
        {
            get
            {
                double total = 0.0;
                foreach (PlanArc arc in _arcs)
                    if (arc.IsFiniteBurn) total += arc.DeltaVMps;
                return total;
            }
        }

        /// <summary>The fixed burn acceleration the plan's finite burns use, or
        /// zero when the plan has none. The panel prints it as a g level.</summary>
        /// <summary>The brake/departure fixed point this plan settled on. A
        /// neighbouring build can start its pin from it
        /// (<see cref="PinSeed"/>); a plan that never ran the pin — a burn-only
        /// crossing or a short coast — carries the cold start.</summary>
        public PinSeed PinSeed { get; internal set; }

        public double FiniteBurnAccelerationMps2 { get; internal set; }

        /// <summary>Where the plan's conic or hybrid capture chain is handed
        /// over, measured from the target's centre: the target's sphere of
        /// influence for a coast, the arrival handover floor for a
        /// burn–coast–burn. Zero when the plan uses the quintic capture, which
        /// has no planetocentric entry point.</summary>
        public double CaptureEntryRadiusM { get; internal set; }

        /// <summary>The capture chain's inbound fall, in seconds: the coast from
        /// the entry radius to periapsis. Zero for the quintic capture.</summary>
        public double CaptureInboundSeconds { get; internal set; }

        /// <summary>The departure escape conic's hyperbolic excess speed, in
        /// m/s: zero for the minimum-energy parabolic climb, and `-1` when the
        /// plan has no departure climb (a heliocentric start, a station outside
        /// every sphere, or a trip that starts inside the target's sphere). This
        /// is the split the planner chose, not a caller input.</summary>
        public double DepartureVInfinityMps { get; internal set; } = -1.0;

        /// <summary>Which way the profile's second fixed burn points. Every
        /// build until the refusal-gated retry brakes, so <see cref="SecondBurnSense.Brake"/>
        /// is the default; only a plan the planner built after the deceleration
        /// path refused carries <see cref="SecondBurnSense.Accelerate"/>. The
        /// flight report labels that burn <b>Second burn</b> instead of
        /// <b>Brake</b>.</summary>
        public SecondBurnSense SecondBurnSense { get; internal set; }

        public double MinimumClearanceM
        {
            get
            {
                double minimum = double.PositiveInfinity;
                foreach (PlanArc arc in _arcs)
                    if (arc.MinimumClearanceM < minimum) minimum = arc.MinimumClearanceM;
                return minimum;
            }
        }

        public PlanArc ArcAt(double julianDate)
        {
            foreach (PlanArc arc in _arcs)
                if (arc.Contains(julianDate)) return arc;

            return julianDate < _arcs[0].StartJulianDate ? _arcs[0] : _arcs[_arcs.Count - 1];
        }

        public PlanArc ArcForPhase(FlightPhase phase)
        {
            foreach (PlanArc arc in _arcs)
                if (arc.Phase == phase) return arc;
            return null;
        }

        /// <summary>True when a <see cref="FlightPhase.Climb"/> arc carries the
        /// departure: the prograde spiral replaced the break and the escape
        /// conic. The route list reads it to tell which departure a plan flew,
        /// so the selected row is the departure on screen.</summary>
        public bool UsesSpiralDeparture =>
            ArcForPhase(FlightPhase.Climb) != null;

        public FlightPhase PhaseAt(double julianDate) => ArcAt(julianDate).Phase;

        public bool IsComplete(double julianDate) => julianDate >= ArrivalJulianDate;

        /// <summary>The next arc boundary after a date: the end of the arc the
        /// ship is on, then the following seams, then the arrival. Used by the
        /// flight session to land exactly on the arrival state and by the warp
        /// policy to pace the countdown. Infinite once the plan is complete.</summary>
        public double NextBoundaryJulianDate(double julianDate)
        {
            foreach (PlanArc arc in _arcs)
                if (arc.EndJulianDate > julianDate) return arc.EndJulianDate;
            return double.PositiveInfinity;
        }

        public Vector3d ReferencePositionAt(double julianDate)
        {
            if (julianDate <= DepartureJulianDate) return _arcs[0].Path.PositionAt(0.0);
            if (julianDate >= ArrivalJulianDate) return _arcs[_arcs.Count - 1].Path.PositionAt(1.0);
            return ArcAt(julianDate).ReferencePositionAt(julianDate);
        }

        public Vector3d ReferenceVelocityAt(double julianDate)
        {
            if (julianDate <= DepartureJulianDate) return _arcs[0].Path.VelocityAt(0.0);
            if (julianDate >= ArrivalJulianDate) return _arcs[_arcs.Count - 1].Path.VelocityAt(1.0);
            return ArcAt(julianDate).ReferenceVelocityAt(julianDate);
        }

        public Vector3d ReferenceAccelerationAt(double julianDate)
        {
            if (julianDate <= DepartureJulianDate) return _arcs[0].Path.AccelerationAt(0.0);
            if (julianDate >= ArrivalJulianDate) return _arcs[_arcs.Count - 1].Path.AccelerationAt(1.0);
            return ArcAt(julianDate).ReferenceAccelerationAt(julianDate);
        }

        /// <summary>No thrust once the plan is complete: the ship is on the
        /// parking orbit (or holding at a station) and gravity does the rest.</summary>
        public ThrustCommand ThrustAt(double julianDate, IGravityField gravity)
        {
            if (IsComplete(julianDate)) return ThrustCommand.None;
            return ArcAt(julianDate).ThrustAt(julianDate, gravity);
        }

        /// <summary>Integrator step hint for the next arc boundary.</summary>
        public double SuggestedMaxStepSeconds
        {
            get
            {
                double step = double.PositiveInfinity;
                foreach (PlanArc arc in _arcs)
                    if (arc.SuggestedMaxStepSeconds < step) step = arc.SuggestedMaxStepSeconds;
                return step;
            }
        }

        /// <summary>Sample the reference path into a polyline for the renderer.
        /// Each arc contributes <paramref name="samplesPerArc"/> segments and the
        /// last point is the arrival state.</summary>
        public void SamplePath(int samplesPerArc, List<Vector3d> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (samplesPerArc < 1) throw new ArgumentOutOfRangeException(nameof(samplesPerArc));

            output.Clear();
            for (int a = 0; a < _arcs.Count; a++)
            {
                PlanArc arc = _arcs[a];
                for (int i = 0; i <= samplesPerArc; i++)
                {
                    if (a > 0 && i == 0) continue; // shared seam
                    output.Add(arc.Path.PositionAt((double)i / samplesPerArc));
                }
            }
        }

        public override string ToString() =>
            $"to {TargetId}: {FlightTimeDays:F2} d, {PeakThrustMps2:F2} m/s² peak, " +
            $"{_arcs.Count} arcs, {DeltaVMps / 1000.0:F0} km/s";
    }
}
