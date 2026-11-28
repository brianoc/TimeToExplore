using System;
using TimeToExplore.Core;

namespace TimeToExplore.Simulation
{
    /// <summary>
    /// Finds the next date on which a trip's **short arc is prograde**. The
    /// coast's Lambert solve refuses when the target is behind the departure
    /// point (the short arc then runs retrograde), and the floor search only
    /// grows through the next few weeks, so a window a few days or months away
    /// can be missed. This scan is the cheap answer the refusal path uses: it
    /// samples the target's heliocentric position once per candidate arrival
    /// date and returns the first date whose short arc is prograde.
    /// <para>
    /// The test is the geometry the coast needs, not a plan: the target is
    /// 0–180° ahead of the departure point about the ecliptic pole, so
    /// <c>Dot(Cross(departure, target), Up) &gt; 0</c>. A near-collinear pair is
    /// rejected because the cross product's direction is noise there, and the
    /// first (or last) few degrees of a window are not a usable Lambert
    /// transfer. One <see cref="SolarSystemModel.ComputeState"/> per sample is
    /// the whole cost; no plan is built here.
    /// </para>
    /// </summary>
    public static class ShortWayWindowScan
    {
        /// <summary>Candidate arrival dates sampled across one target orbital
        /// period. Sixty-four puts about five days between samples for Earth
        /// and three for Venus, which the seed's margin absorbs; a finer scan
        /// would be a search, and the seeded floor search owns that.</summary>
        public const int SampleCount = 64;

        /// <summary>How collinear the pair may be before the cross product's
        /// direction is treated as noise. It is the sine of the angle between
        /// the two positions, so 1e-3 is about 0.06°: a transfer that close to
        /// the departure ray is not a usable short arc.</summary>
        public const double NearCollinearSine = 1e-3;

        /// <summary>True when the target is 0–180° ahead of the departure
        /// point about the ecliptic pole: the short arc runs prograde. A pair
        /// that is near-collinear, or has a zero-length position, is
        /// rejected.</summary>
        public static bool IsProgradeShort(Vector3d departurePosition,
            Vector3d targetPosition)
        {
            double departureLength = departurePosition.Magnitude;
            double targetLength = targetPosition.Magnitude;
            if (!(departureLength > 0.0) || !(targetLength > 0.0)) return false;

            Vector3d cross = Vector3d.Cross(departurePosition, targetPosition);
            if (!(cross.Magnitude > NearCollinearSine * departureLength * targetLength))
                return false;

            return Vector3d.Dot(cross, Vector3d.Up) > 0.0;
        }

        /// <summary>
        /// The first prograde-short arrival date at or after one sample past
        /// <paramref name="firstSampleJulianDate"/>, sampled across one target
        /// period. Returns <c>true</c> and the date through
        /// <paramref name="windowJulianDate"/>, or <c>false</c> when no sample
        /// is prograde-short. The sample before the returned one is the last
        /// rejected candidate, which is what pins the window to its first
        /// crossing.
        /// </summary>
        public static bool TryFindFirstProgradeShort(double firstSampleJulianDate,
            double targetPeriodDays, Func<double, Vector3d> targetPositionAt,
            Vector3d departurePosition, out double windowJulianDate)
        {
            windowJulianDate = double.NaN;
            if (targetPositionAt == null) return false;
            if (!(targetPeriodDays > 0.0) || !double.IsFinite(targetPeriodDays))
                return false;

            double stepDays = targetPeriodDays / SampleCount;
            for (int sample = 1; sample <= SampleCount; sample++)
            {
                double julianDate = firstSampleJulianDate + sample * stepDays;
                if (!IsProgradeShort(departurePosition, targetPositionAt(julianDate)))
                    continue;

                windowJulianDate = julianDate;
                return true;
            }

            return false;
        }
    }
}
