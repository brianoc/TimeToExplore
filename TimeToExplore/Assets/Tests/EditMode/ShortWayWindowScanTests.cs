using System;
using NUnit.Framework;
using TimeToExplore.Core;
using TimeToExplore.Simulation;

namespace TimeToExplore.Tests.EditMode
{
    /// <summary>
    /// The geometry scan's pure rule, on a synthetic two-body geometry: a
    /// circular target and a fixed departure point. The scan must return the
    /// first prograde-short sample, reject the near-collinear crossing before it
    /// and every behind sample, and stay cheap — one position per candidate
    /// date.
    /// </summary>
    [Category("flight")]
    public class ShortWayWindowScanTests
    {
        private static readonly Vector3d Departure = new Vector3d(1.0, 0.0, 0.0);
        private const double PeriodDays = 64.0;

        /// <summary>A target on the unit circle, one degree per day, crossing
        /// the departure ray at day 10: behind before it, collinear at it,
        /// ahead after it.</summary>
        private static Vector3d TargetAt(double julianDate)
        {
            double radians = (julianDate - 10.0) * Math.PI / 180.0;
            return new Vector3d(Math.Cos(radians), Math.Sin(radians), 0.0);
        }

        [Test]
        public void TheScanReturnsTheFirstProgradeShortSample()
        {
            int calls = 0;
            bool found = ShortWayWindowScan.TryFindFirstProgradeShort(0.0,
                PeriodDays, date =>
                {
                    calls++;
                    return TargetAt(date);
                }, Departure, out double windowJulianDate);

            Assert.That(found, Is.True);
            Assert.That(windowJulianDate, Is.EqualTo(11.0).Within(1e-9),
                "day 11 is the first sample one degree ahead");
            Assert.That(calls, Is.EqualTo(11),
                "one position per sample, and it stops at the first window");
        }

        [Test]
        public void TheSampleBeforeTheWindowIsRejected()
        {
            Assert.That(ShortWayWindowScan.IsProgradeShort(Departure, TargetAt(10.0)),
                Is.False, "the crossing itself is near-collinear and rejected");
            Assert.That(ShortWayWindowScan.IsProgradeShort(Departure, TargetAt(9.0)),
                Is.False, "a target behind the departure point is retrograde");
            Assert.That(ShortWayWindowScan.IsProgradeShort(Departure, TargetAt(11.0)),
                Is.True, "one degree ahead is a prograde short arc");
        }

        [Test]
        public void AWindowPastTheSamplesIsNotFound()
        {
            bool found = ShortWayWindowScan.TryFindFirstProgradeShort(0.0,
                PeriodDays, _ => TargetAt(1.0), Departure, out double windowJulianDate);

            Assert.That(found, Is.False);
            Assert.That(double.IsNaN(windowJulianDate), Is.True);
        }

        [Test]
        public void AStationaryTargetIsNeverProgradeShort()
        {
            bool found = ShortWayWindowScan.TryFindFirstProgradeShort(0.0,
                PeriodDays, _ => Departure * 2.0, Departure, out double windowJulianDate);

            Assert.That(found, Is.False, "a near-collinear pair is rejected");
            Assert.That(double.IsNaN(windowJulianDate), Is.True);
            Assert.That(ShortWayWindowScan.IsProgradeShort(Vector3d.Zero, Departure),
                Is.False, "a zero-length position is rejected");
        }
    }
}
