using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TimeToExplore.Core;
using TimeToExplore.Simulation;

namespace TimeToExplore.Tests.EditMode
{
    /// <summary>
    /// The worker's snapshot of the planner configuration must stay complete.
    /// A new settable knob on <see cref="TripPlanner"/> that is not copied to the
    /// worker builds the plan on screen with a different value from the one the
    /// request asked for, and nothing else fails: no compile error, no numeric
    /// baseline moves, no behaviour test notices. This fixture turns that silent
    /// drift into a failure.
    /// </summary>
    [Category("flight")]
    public class PlannerSettingsTests
    {
        /// <summary>Planner values a request carries per build instead of
        /// copying from the session, because a rebuild may ask for a different
        /// one.</summary>
        private static readonly string[] RequestScoped =
        {
            nameof(TripPlanner.ArrivalStyle),
            nameof(TripPlanner.BurnLevelG),
            nameof(TripPlanner.DepartureModel)
        };

        /// <summary>Internal test controls. The worker's planner is only ever
        /// given the snapshot, and no product code sets these on the session
        /// planner, so they stay at their constructor defaults and do not reach
        /// a background build.</summary>
        private static readonly string[] TestSeams =
        {
            nameof(TripPlanner.DepartureVInfinityOverrideMps),
            nameof(TripPlanner.UseDepartureSplit),
            nameof(TripPlanner.UseSpiralDeparture)
        };

        /// <summary>Planner values that belong to the thread that attached them
        /// and are never copied to the worker.</summary>
        private static readonly string[] Diagnostics =
        {
            nameof(TripPlanner.Trace),
            nameof(TripPlanner.Metrics)
        };

        [Test]
        public void EverySettablePlannerKnobIsSnapshottedRequestScopedOrDiagnostic()
        {
            string[] settable = SettableKnobNames()
                .Where(name => !RequestScoped.Contains(name)
                               && !TestSeams.Contains(name)
                               && !Diagnostics.Contains(name))
                .OrderBy(name => name)
                .ToArray();

            Assert.That(SnapshotNames(), Is.EqualTo(settable),
                "a settable TripPlanner knob is missing from PlannerSettings, so the " +
                "worker would build with a different value from the request; add it " +
                "to PlannerSettings, or to the request-scoped, test-seam or diagnostic " +
                "list if that is what it is");
        }

        [Test]
        public void ApplyToCopiesEverySnapshottedValueOntoTheWorkerPlanner()
        {
            SolarSystemModel model = CatalogueFixture.LoadModel();
            var source = new TripPlanner(model, FlightFixture.FullField(model));
            var target = new TripPlanner(model, FlightFixture.FullField(model));

            string[] names = SnapshotNames();
            Assert.That(names, Is.Not.Empty);

            // A distinct non-default value per knob, so a mapping that swaps two
            // of them fails as loudly as one that copies neither.
            for (int i = 0; i < names.Length; i++)
            {
                PropertyInfo property = typeof(TripPlanner).GetProperty(names[i]);
                Assert.That(property, Is.Not.Null,
                    $"PlannerSettings has a {names[i]} value TripPlanner does not have");
                property.SetValue(source, DistinctValue(property.PropertyType, i));
            }

            new FlightSession.PlannerSettings(source).ApplyTo(target);

            for (int i = 0; i < names.Length; i++)
            {
                PropertyInfo property = typeof(TripPlanner).GetProperty(names[i]);
                Assert.That(property.GetValue(target), Is.EqualTo(property.GetValue(source)),
                    $"{names[i]} did not reach the worker's planner");
            }
        }

        private static string[] SnapshotNames() =>
            typeof(FlightSession.PlannerSettings)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(property => property.Name)
                .OrderBy(name => name)
                .ToArray();

        private static IEnumerable<string> SettableKnobNames() =>
            typeof(TripPlanner)
                .GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Where(IsSettable)
                .Select(property => property.Name);

        /// <summary>A public or internal setter; a private one is a derived value,
        /// not a knob a request can ask for.</summary>
        private static bool IsSettable(PropertyInfo property)
        {
            MethodInfo setter = property.GetSetMethod(nonPublic: true);
            return setter != null && (setter.IsPublic || setter.IsAssembly);
        }

        private static object DistinctValue(Type type, int index)
        {
            if (type == typeof(double)) return 0.5 + 0.125 * index;
            if (type == typeof(int)) return 17 + index;
            if (type == typeof(bool)) return index % 2 == 0;
            if (type.IsEnum)
            {
                Array values = Enum.GetValues(type);
                return values.GetValue(values.Length - 1);
            }

            Assert.Fail($"PlannerSettings gained a {type.Name} knob; teach this test " +
                        "how to give it a distinct value");
            return null;
        }
    }
}
