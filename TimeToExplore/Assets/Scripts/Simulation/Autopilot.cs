using System;
using TimeToExplore.Core;

namespace TimeToExplore.Simulation
{
    /// <summary>
    /// Tracks a trajectory plan. The feed-forward term is the plan's own
    /// acceleration minus the gravity at the ship, which reproduces the
    /// reference curve exactly when the ship starts on it. A small
    /// position/velocity feedback absorbs integrator error and a starting state
    /// that is a little off the plan.
    ///
    /// The feedback is deliberately soft: a time constant of a few minutes is
    /// fast compared with a three-day transfer and slow compared with a
    /// parking orbit.
    ///
    /// The integrator's field stays dedicated to the actual ship state. For a
    /// plan with full-field finite burns, the autopilot uses a separate field
    /// for reference queries and rebinds those burns to it. It forks a
    /// <see cref="GravityField"/> automatically. A custom
    /// <see cref="IGravityField"/> must then supply a separate reference field;
    /// <see cref="ZeroGravityField"/> is stateless and may be shared.
    /// </summary>
    public sealed class Autopilot
    {
        private readonly IGravityField _gravity;
        private readonly TrajectoryPlan _plan;

        /// <param name="referenceGravity">Optional field for reference-path
        /// acceleration. A plan with no full-field finite burn does not need it.
        /// Otherwise it must differ from <paramref name="gravity"/> unless the
        /// field is a <see cref="ZeroGravityField"/>. Custom gravity fields must
        /// supply it because the autopilot cannot fork them.
        /// </param>
        public Autopilot(IGravityField gravity, TrajectoryPlan plan,
            IGravityField referenceGravity = null)
        {
            _gravity = gravity ?? throw new ArgumentNullException(nameof(gravity));
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            if (!_plan.HasFullFieldFiniteBurn) return;

            IGravityField referenceField = referenceGravity
                ?? CreateReferenceGravity(_gravity);
            if (ReferenceEquals(referenceField, _gravity)
                && !(_gravity is ZeroGravityField))
                throw new ArgumentException(
                    "The reference gravity field must be separate from the integrator's field.",
                    nameof(referenceGravity));

            _plan.RebindGravity(referenceField);
        }

        private static IGravityField CreateReferenceGravity(IGravityField gravity)
        {
            if (gravity is ZeroGravityField) return gravity;
            if (gravity is GravityField field) return field.Fork();

            throw new ArgumentException(
                "This gravity field cannot be forked safely. Supply a separate referenceGravity field.",
                nameof(gravity));
        }

        public TrajectoryPlan Plan => _plan;

        /// <summary>Position error gain, in 1/s². Together with the velocity
        /// gain this is a critically damped second-order tracker.</summary>
        public double PositionGainPerSecond2 { get; set; } = 1.0e-5;

        /// <summary>Velocity error gain, in 1/s.</summary>
        public double VelocityGainPerSecond { get; set; } = 6.3e-3;

        public double MaxAccelerationMps2 => _plan.MaxAccelerationMps2;

        public ThrustCommand Compute(ShipState state)
        {
            return Compute(state, state.JulianDate);
        }

        public ThrustCommand Compute(ShipState state, double julianDate)
        {
            if (_plan.IsComplete(julianDate)) return ThrustCommand.None;
            return ComputeForArc(state, _plan.ArcAt(julianDate), julianDate);
        }

        /// <summary>
        /// Track one specific arc. The flight session passes the arc it is
        /// currently integrating so the reference stays on the pre-burn side of
        /// a seam until the impulse has been applied.
        /// </summary>
        public ThrustCommand ComputeForArc(ShipState state, PlanArc arc, double julianDate)
        {
            if (arc == null) return ThrustCommand.None;

            double u = arc.ParameterAt(julianDate);
            Vector3d referencePosition = arc.Path.PositionAt(u);
            Vector3d referenceVelocity = arc.Path.VelocityAt(u);
            Vector3d referenceAcceleration = arc.Path.AccelerationAt(u);
            Vector3d localGravity = _gravity.AccelerationAt(state.PositionM, julianDate);

            Vector3d command = referenceAcceleration - localGravity
                + (referencePosition - state.PositionM) * PositionGainPerSecond2
                + (referenceVelocity - state.VelocityMps) * VelocityGainPerSecond;

            return new ThrustCommand(command).ClampedTo(MaxAccelerationMps2);
        }

        /// <summary>Fly the whole plan, arc by arc, with each arc's own step hint.
        /// A conic plan's impulsive burns are applied when their arc begins.</summary>
        public IntegrationReport Fly(ref ShipState state, ShipIntegrator integrator)
        {
            if (integrator == null) throw new ArgumentNullException(nameof(integrator));

            var total = new IntegrationReport { MinStepSeconds = double.PositiveInfinity };
            foreach (PlanArc arc in _plan.Arcs)
            {
                if (arc.EntryImpulseMps > 0.0)
                    state.VelocityMps += arc.EntryImpulseVectorMps;

                PlanArc leg = arc;
                IntegrationReport report = integrator.Advance(ref state, arc.EndJulianDate,
                    (probe, date) => ComputeForArc(probe, leg, date),
                    arc.SuggestedMaxStepSeconds);
                total.Add(report);
                if (report.CollisionDetected || report.StepLimitReached) break;
            }

            if (double.IsPositiveInfinity(total.MinStepSeconds)) total.MinStepSeconds = 0.0;
            return total;
        }
    }
}
