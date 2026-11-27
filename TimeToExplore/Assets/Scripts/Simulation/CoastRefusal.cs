using System;

namespace TimeToExplore.Simulation
{
    /// <summary>
    /// Why a trip build refused, as a class a search can branch on. The
    /// human-readable <see cref="TrajectoryPlan.InfeasibleReason"/> is unchanged
    /// and stays the text the HUD and the flight report show; this enum is the
    /// machine answer beside it. A feasible plan is <see cref="None"/>.
    /// </summary>
    public enum CoastRefusal
    {
        None,
        ShortWayGeometry,
        BrakeDirection,
        Approach,
        Climb,
        Thrust,
        TimeBudget
    }

    /// <summary>
    /// A refusal class with the numbers the probe prints beside it: the Lambert
    /// transfer angle and the time the departure climb had and needed. A number
    /// is <c>null</c> when that refusal does not carry it. The struct is small
    /// enough to travel on the plan without changing a build.
    /// </summary>
    public readonly struct CoastRefusalInfo
    {
        public CoastRefusalInfo(CoastRefusal refusal, double? transferAngleRad = null,
            double? availableSeconds = null, double? climbSeconds = null)
        {
            Refusal = refusal;
            TransferAngleRad = transferAngleRad;
            AvailableSeconds = availableSeconds;
            ClimbSeconds = climbSeconds;
        }

        /// <summary>Nothing was refused: the plan is feasible.</summary>
        public static CoastRefusalInfo None => default;

        public CoastRefusal Refusal { get; }

        /// <summary>The short-way Lambert transfer angle, in radians, or
        /// <c>null</c> when the refusal has no Lambert geometry.</summary>
        public double? TransferAngleRad { get; }

        /// <summary>The time the trip left for the departure climb, in seconds,
        /// or <c>null</c> when the refusal is not a climb refusal.</summary>
        public double? AvailableSeconds { get; }

        /// <summary>The time the climb needed, in seconds, or <c>null</c> when
        /// the refusal did not measure one.</summary>
        public double? ClimbSeconds { get; }
    }

    /// <summary>
    /// The one place a refusal sentence is turned into a
    /// <see cref="CoastRefusal"/>. The planner still composes its sentences for
    /// the reader; this helper reads them once, so no caller parses prose and
    /// the mapping cannot drift into several copies. The classes are checked in
    /// family order: the brake's direction, the short-way geometry, the
    /// departure climb, the drive, the approach, then the trip time, which is
    /// also the catch-all for a build that could not place its arcs in the time
    /// it was given.
    /// </summary>
    internal static class CoastRefusalClassifier
    {
        internal static CoastRefusal Classify(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return CoastRefusal.None;

            if (Contains(reason, "arrives slower than the target's"))
                return CoastRefusal.BrakeDirection;

            if (Contains(reason, "no prograde short-way Lambert transfer")
                || Contains(reason, "no seam")
                || Contains(reason, "seam did not close")
                || Contains(reason, "does not close on the capture entry")
                || Contains(reason, "arcs do not meet")
                || Contains(reason, "no heliocentric arc")
                || Contains(reason, "inside the target's sphere of influence")
                || Contains(reason, "point target with no capture chain"))
                return CoastRefusal.ShortWayGeometry;

            if (Contains(reason, "escape")
                || Contains(reason, "climb")
                || Contains(reason, "break alone")
                || Contains(reason, "for the break")
                || Contains(reason, "departure ceiling")
                || Contains(reason, "prograde direction about the departure body")
                || Contains(reason, "the departure burn did not settle"))
                return CoastRefusal.Climb;

            if ((Contains(reason, "above the") && Contains(reason, " drive"))
                || Contains(reason, "thrust margin")
                || Contains(reason, "commands no fixed-burn acceleration")
                || Contains(reason, "fixed burn acceleration is not positive")
                || Contains(reason, "handover band")   // empty band: the drive is too weak
                || Contains(reason, "no fixed-thrust burn reaches"))
                return CoastRefusal.Thrust;

            if (Contains(reason, "fixed burn passes"))
            {
                // A failed clearance names the burn: the departure one is the
                // climb's, the brake and the capture are the approach's.
                return Contains(reason, "departure")
                    ? CoastRefusal.Climb
                    : CoastRefusal.Approach;
            }

            if (Contains(reason, "approach")
                || Contains(reason, "handover ceiling")
                || Contains(reason, "capture")
                || Contains(reason, "periapsis")
                || Contains(reason, "parking")
                || Contains(reason, "entry radius")
                || Contains(reason, "incoming")
                || Contains(reason, "inbound")
                || Contains(reason, "hyperbol")
                || Contains(reason, "hold point")
                || Contains(reason, "transfer ellipse")
                || Contains(reason, "transfer coast to apoapsis")
                || Contains(reason, "joined to the brake's start")
                || Contains(reason, "gravitational parameter"))
                return CoastRefusal.Approach;

            return CoastRefusal.TimeBudget;
        }

        private static bool Contains(string reason, string value) =>
            reason.Contains(value, StringComparison.Ordinal);
    }
}
