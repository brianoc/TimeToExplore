using NUnit.Framework;
using TimeToExplore.Player;
using UnityEngine;

namespace TimeToExplore.Tests.EditMode
{
    /// <summary>
    /// The two focus tweens in isolation: exact endpoints, a geometric
    /// distance, a shortest-arc bearing, a direct rotation slerp, and a
    /// cancellation.
    /// </summary>
    [Category("presentation")]
    public class FocusPoseTransitionTests
    {
        [Test]
        public void TheEndpointsAreExact()
        {
            Vector3 start = new Vector3(0f, 0f, 1_000f);
            Vector3 end = new Vector3(18.794f, 6.840f, 0f);
            Quaternion startRotation = Quaternion.identity;
            Quaternion endRotation = Quaternion.Euler(0f, 90f, 0f);

            var transition = new FocusPoseTransition { DurationSeconds = 1f };
            transition.Begin(start, startRotation, end, endRotation);

            Assert.That(transition.IsActive, Is.True);
            Assert.That(Vector3.Distance(transition.OffsetUnitsAt, start),
                Is.LessThan(1e-3f));
            Assert.That(Quaternion.Angle(transition.RotationAt, startRotation),
                Is.LessThan(1e-4f));

            Assert.That(transition.Advance(1f), Is.True);
            Assert.That(transition.IsActive, Is.False);
            Assert.That(Vector3.Distance(transition.OffsetUnitsAt, end), Is.LessThan(1e-3f));
            Assert.That(Quaternion.Angle(transition.RotationAt, endRotation), Is.LessThan(1e-3f));
        }

        [Test]
        public void TheDistanceFromTheOriginEasesGeometrically()
        {
            var transition = new FocusPoseTransition { DurationSeconds = 1f };
            transition.Begin(new Vector3(0f, 0f, 1_000f), Quaternion.identity,
                new Vector3(0f, 0f, 20f), Quaternion.identity);

            transition.Advance(0.5f);

            // Halfway in time is the geometric mean of the two distances, so a
            // dive of several orders of magnitude reads as an even zoom.
            Assert.That(transition.OffsetUnitsAt.magnitude,
                Is.EqualTo(Mathf.Sqrt(1_000f * 20f)).Within(1e-2f));
            Assert.That(transition.OffsetUnitsAt.magnitude, Is.LessThan(500f),
                "a linear position tween would still be at the far end here");
        }

        [Test]
        public void TheBearingTurnsAlongTheShortestArc()
        {
            // A 150° arc: the short way is 150°, the long way would be 210°.
            Vector3 start = new Vector3(1f, 0f, 0f);
            Vector3 end = new Vector3(-0.866f, 0f, 0.5f);
            var transition = new FocusPoseTransition { DurationSeconds = 1f };
            transition.Begin(start, Quaternion.identity, end, Quaternion.identity);

            transition.Advance(0.5f);

            Vector3 direction = transition.OffsetUnitsAt.normalized;
            Assert.That(Vector3.Angle(direction, start), Is.EqualTo(75f).Within(0.1f),
                "half of the 150° arc, not 105° of the long way round");
            Assert.That(direction.z, Is.GreaterThan(0f), "and on the short side");
            Assert.That(direction.y, Is.EqualTo(0f).Within(1e-4f),
                "the arc stays in the plane of the two bearings");
        }

        [Test]
        public void TheRotationIsADirectSlerp()
        {
            Quaternion endRotation = Quaternion.Euler(30f, 120f, 20f);
            float total = Quaternion.Angle(Quaternion.identity, endRotation);
            var transition = new FocusPoseTransition { DurationSeconds = 1f };
            transition.Begin(new Vector3(0f, 0f, 1f), Quaternion.identity,
                new Vector3(1f, 0f, 0f), endRotation);

            transition.Advance(0.25f);
            Assert.That(Quaternion.Angle(Quaternion.identity, transition.RotationAt),
                Is.EqualTo(total * FocusPoseTransition.Ease(0.25f)).Within(0.1f),
                "the slerp follows the eased progress, a direct interpolation");

            transition.Advance(0.25f);
            Assert.That(Quaternion.Angle(Quaternion.identity, transition.RotationAt),
                Is.EqualTo(total * 0.5f).Within(0.1f), "half of the slerp");
        }

        [Test]
        public void AZeroOffsetEndsAtTheOtherEndpoint()
        {
            var transition = new FocusPoseTransition { DurationSeconds = 1f };
            transition.Begin(Vector3.zero, Quaternion.identity,
                new Vector3(0f, 0f, 10f), Quaternion.identity);

            Assert.That(transition.OffsetUnitsAt.magnitude, Is.EqualTo(0f).Within(1e-6f));

            transition.Advance(0.5f);
            Assert.That(Vector3.Distance(transition.OffsetUnitsAt,
                new Vector3(0f, 0f, 5f)), Is.LessThan(1e-3f),
                "the linear fallback is sane mid-way");

            transition.Advance(0.5f);
            Assert.That(transition.OffsetUnitsAt.magnitude,
                Is.EqualTo(10f).Within(1e-4f));
        }

        [Test]
        public void AZeroDurationLandsAtOnce()
        {
            var transition = new FocusPoseTransition { DurationSeconds = 0f };
            transition.Begin(new Vector3(0f, 0f, 10f), Quaternion.identity,
                new Vector3(0f, 0f, 1f), Quaternion.Euler(10f, 0f, 0f));

            Assert.That(transition.Advance(0.016f), Is.True);
            Assert.That(transition.OffsetUnitsAt.magnitude, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void CancelStopsTheTween()
        {
            var transition = new FocusPoseTransition();
            transition.Begin(new Vector3(0f, 0f, 10f), Quaternion.identity,
                new Vector3(0f, 0f, 1f), Quaternion.identity);

            transition.Cancel();

            Assert.That(transition.IsActive, Is.False);
            Assert.That(transition.Advance(1f), Is.False);
        }
    }
}
