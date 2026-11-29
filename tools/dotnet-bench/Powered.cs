using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TimeToExplore.Core;
using TimeToExplore.Simulation;

namespace TimeToExplore.DotnetBench
{
    /// <summary>
    /// The final powered-route comparison: every ordered pair of the eight major
    /// planets at 0.3 g and 1 g, with today's
    /// <see cref="TripPlanner.PlanFastest"/> beside the shipped spiral + coast
    /// where today already flies one, the ideal kinematic spiral + coast at
    /// today's total time otherwise, and the ideal zero-coast sprint's minimum.
    ///
    /// It is a measurement instrument, not a plan. The ideal columns are
    /// two-body and straight-line: they carry no departure well, no burn to
    /// escape it, and no capture, so they are floors to compare against rather
    /// than routes. The departure state is the matrix's: the Gateway station for
    /// Earth, the conic parking orbit for every other planet, at JD 2461359.5
    /// with conic capture.
    ///
    /// The eight-planet table is duplicated from Matrix.cs rather than shared;
    /// tools/test_dotnet_bench.py checks the two lists against the catalogue so
    /// a drift fails the tooling suite.
    /// </summary>
    internal static class PoweredBench
    {
        private const double EpochJulianDate = 2461359.5;
        private const double StandardGravityMps2 = 9.80665;
        private const double SpiralStopLevelG = 1.0;
        private const double SpiralStopVInfinityMps = 16_000.0;
        private const int SpiralStopSamples = 512;

        /// <summary>The two levels the hand-worked evidence uses. A row is one
        /// pair at one level; a refusal at one level is not retried at the
        /// other.</summary>
        private static readonly double[] Levels = { 0.3, 1.0 };

        /// <summary>The eight planets, with the body a departure actually starts
        /// from. Earth leaves from the Gateway station; the others leave from
        /// their conic parking orbit.</summary>
        private static readonly (string Id, string Name, string DepartureId)[] Planets =
        {
            ("mercury", "Mercury", "mercury"),
            ("venus", "Venus", "venus"),
            ("earth", "Earth", "gateway"),
            ("mars", "Mars", "mars"),
            ("jupiter", "Jupiter", "jupiter"),
            ("saturn", "Saturn", "saturn"),
            ("uranus", "Uranus", "uranus"),
            ("neptune", "Neptune", "neptune")
        };

        private const string ModelDescription =
            "Today is TripPlanner.PlanFastest at the row's level with conic capture — the "
            + "nav computer's minimum, which is the production Sprint row's plan. Distance "
            + "is measured from the row's departure state — the Gateway station for Earth, "
            + "the planet's conic parking orbit otherwise — to the target body's position at "
            + "the epoch. Spiral + coast is the shipped plan when Today already flies a "
            + "FlightPhase.Climb arc (the spiral departure), and otherwise an ideal kinematic "
            + "straight-line model over that distance: accelerate at the level for a time tau, "
            + "coast, and decelerate for the same tau at today's total flight time T, with tau "
            + "solved from D = a*tau*T - a*tau^2 and dv = 2*a*tau. Sprint is always the ideal "
            + "zero-coast floor, 2*sqrt(D/a) and 2*sqrt(a*D). The ideal columns ignore the "
            + "departure and arrival wells and carry no capture. A refused Today has no "
            + "spiral + coast time.";

        /// <summary>The ideal spiral + coast counts as headroom only when it is
        /// below this share of today's delta-v. A floor within 10% is not a
        /// route worth claiming.</summary>
        private const double CoastWinsRatio = 0.9;

        internal static int Run(string dataPath, string outputPath, string markdownPath,
            bool plan, string fromFilter, string toFilter, double levelFilter)
        {
            var model = new SolarSystemModel();
            model.Load(File.ReadAllText(dataPath));

            var planner = new TripPlanner(model, new GravityField(model))
            {
                ArrivalStyle = CaptureStyle.Conic
            };

            string fromId = string.IsNullOrEmpty(fromFilter) ? null : PlanetId(model, fromFilter);
            string toId = string.IsNullOrEmpty(toFilter) ? null : PlanetId(model, toFilter);

            var run = new PoweredRun
            {
                model = ModelDescription,
                epochJulianDate = EpochJulianDate,
                recordedAt = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm zzz",
                    CultureInfo.InvariantCulture),
                runtime = ".NET " + Environment.Version + " (CoreCLR)",
                configuration = AppContext.BaseDirectory.Contains("/Debug/",
                    StringComparison.Ordinal) ? "Debug" : "Release",
                planned = plan,
                levels = new List<double>(),
                rows = new List<PoweredRow>(),
                spiralStop = MeasureSpiralStop(model)
            };

            foreach ((string id, string name, string departureId) in Planets)
            {
                if (fromId != null && id != fromId) continue;
                foreach ((string targetId, string targetName, _) in Planets)
                {
                    if (id == targetId) continue;
                    if (toId != null && targetId != toId) continue;
                    foreach (double levelG in Levels)
                    {
                        if (double.IsFinite(levelFilter)
                            && Math.Abs(levelG - levelFilter) > 1e-9) continue;

                        PoweredRow row = MeasureRow(model, planner, id, name, departureId,
                            targetId, targetName, levelG, plan);
                        run.rows.Add(row);
                        if (!run.levels.Contains(levelG)) run.levels.Add(levelG);
                        Console.Error.WriteLine(FormatProgress(row));
                    }
                }
            }

            run.rowCount = run.rows.Count;

            string json = JsonSerializer.Serialize(run, new JsonSerializerOptions
            {
                WriteIndented = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.Never
            });
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");
            File.WriteAllText(outputPath, json);
            Console.Error.WriteLine("Wrote " + outputPath);

            string markdown = ToMarkdown(run);
            Directory.CreateDirectory(Path.GetDirectoryName(markdownPath) ?? ".");
            File.WriteAllText(markdownPath, markdown);
            Console.Error.WriteLine("Wrote " + markdownPath);
            Console.WriteLine(markdown);

            return 0;
        }

        /// <summary>The anchor Phase 1 starts from: integrate the prograde spiral
        /// at Jupiter's conic parking orbit under 1 g of thrust until the
        /// specific energy reaches v∞²/2 for v∞ = 16 km/s. Two-body, thrust
        /// along the instantaneous velocity, so it is the same model the plan's
        /// hand-worked 0.55 h and 19.1 km/s came from.</summary>
        internal static int SpiralStop(string dataPath)
        {
            var model = new SolarSystemModel();
            model.Load(File.ReadAllText(dataPath));
            SpiralStopReport stop = MeasureSpiralStop(model);
            Console.WriteLine($"spiral stop: hours {stop.durationHours.ToString("F4",
                CultureInfo.InvariantCulture)}, delta-v "
                + $"{stop.deltaVMps.ToString("F0", CultureInfo.InvariantCulture)} m/s, "
                + $"end radius {stop.endRadiusM / 1000.0:F0} km");
            return 0;
        }

        private static SpiralStopReport MeasureSpiralStop(SolarSystemModel model)
        {
            BodyRuntime jupiter = model.Get("jupiter")
                ?? throw new ArgumentException("The catalogue has no Jupiter.");
            double radius = ParkingOrbit.ConicRadiusM(jupiter);
            double speed = TwoBody.CircularSpeedMps(jupiter.Gm, radius);
            var position = new Vector3d(radius, 0.0, 0.0);
            var velocity = new Vector3d(0.0, speed, 0.0);
            double acceleration = SpiralStopLevelG * StandardGravityMps2;
            double targetEnergy = 0.5 * SpiralStopVInfinityMps * SpiralStopVInfinityMps;

            // The spiral climbs outward and gains energy monotonically under
            // prograde thrust, so a bisection on duration is enough.
            double low = 1.0;
            double high = 4.0 * 3600.0;
            for (int i = 0; i < 60; i++)
            {
                double middle = 0.5 * (low + high);
                if (EndEnergy(jupiter, position, velocity, acceleration, middle) < targetEnergy)
                    low = middle;
                else
                    high = middle;
            }

            double duration = high;
            if (EndEnergy(jupiter, position, velocity, acceleration, duration) < targetEnergy)
            {
                throw new InvalidOperationException(
                    "The spiral's 4 h upper bound did not reach v-infinity "
                    + SpiralStopVInfinityMps.ToString("F0", CultureInfo.InvariantCulture)
                    + " m/s.");
            }

            FiniteBurnArc.Simulate(jupiter, position, velocity, acceleration, false,
                duration, SpiralStopSamples, out Vector3d endPosition, out Vector3d endVelocity,
                out _);
            return new SpiralStopReport
            {
                levelG = SpiralStopLevelG,
                vInfinityMps = SpiralStopVInfinityMps,
                startRadiusM = radius,
                durationHours = duration / 3600.0,
                deltaVMps = acceleration * duration,
                endRadiusM = endPosition.Magnitude,
                endSpeedMps = endVelocity.Magnitude,
                endSpecificEnergyM2S2 = 0.5 * endVelocity.SqrMagnitude
                                        - jupiter.Gm / endPosition.Magnitude
            };
        }

        private static double EndEnergy(BodyRuntime body, Vector3d position, Vector3d velocity,
            double acceleration, double durationSeconds)
        {
            FiniteBurnArc.Simulate(body, position, velocity, acceleration, false,
                durationSeconds, SpiralStopSamples, out Vector3d endPosition,
                out Vector3d endVelocity, out _);
            return 0.5 * endVelocity.SqrMagnitude - body.Gm / endPosition.Magnitude;
        }

        private static PoweredRow MeasureRow(SolarSystemModel model, TripPlanner planner,
            string fromId, string fromName, string departureId, string toId, string toName,
            double levelG, bool plan)
        {
            ShipState departure = BenchInputs.DepartureState(model, departureId,
                EpochJulianDate);
            double distanceM = DistanceM(model, departure.PositionM, toId);
            var row = new PoweredRow
            {
                from = fromId,
                fromName = fromName,
                to = toId,
                toName = toName,
                levelG = levelG,
                distanceM = distanceM,
                sprint = Sprint(distanceM, levelG)
            };

            if (!plan) return row;

            planner.BurnLevelG = levelG;
            TrajectoryPlan today = planner.PlanFastest(departure, toId);
            row.today = Describe(today);

            if (!row.today.feasible)
            {
                row.verdict = "refused";
                if (row.today.availableSeconds.HasValue
                    && row.sprint.days * JulianDate.SecondsPerDay
                    < row.today.availableSeconds.Value)
                {
                    // Only the straight-line sprint beats the duration the
                    // refusal names. It is a floor, not a route, so the row says
                    // so rather than claiming a fix.
                    row.verdict = "sprint only";
                }

                return row;
            }

            if (HasSpiralClimb(today))
            {
                // Today already flies the spiral departure. Its plan is the
                // shipped spiral + coast, so there is no separate floor to
                // measure at this time.
                row.source = "shipped";
                row.spiralCoast = new PoweredSegment
                {
                    days = today.FlightTimeDays,
                    deltaVMps = today.DeltaVMps,
                    source = "shipped"
                };
                row.verdict = "keep today";
                return row;
            }

            double seconds = today.FlightTimeSeconds;
            double acceleration = levelG * StandardGravityMps2;
            double discriminant = acceleration * acceleration * seconds * seconds
                                  - 4.0 * acceleration * row.distanceM;
            if (discriminant <= 0.0)
            {
                // Today's time is below the sprint's straight-line floor, so
                // there is no coast phase to place. The ideal model does not
                // apply; the floor cannot show headroom over a plan that is
                // already faster than it.
                row.note = "today's time is below the "
                    + row.sprint.days.ToString("F2", CultureInfo.InvariantCulture)
                    + " d straight-line floor";
                row.verdict = "keep today";
                return row;
            }

            double tau = (acceleration * seconds - Math.Sqrt(discriminant))
                         / (2.0 * acceleration);
            row.source = "ideal";
            row.spiralCoast = new PoweredSegment
            {
                days = seconds / JulianDate.SecondsPerDay,
                deltaVMps = 2.0 * acceleration * tau,
                source = "ideal"
            };
            row.verdict = row.spiralCoast.deltaVMps < CoastWinsRatio * today.DeltaVMps
                ? "coast wins"
                : "keep today";
            return row;
        }

        private static bool HasSpiralClimb(TrajectoryPlan plan)
        {
            foreach (PlanArc arc in plan.Arcs)
            {
                if (arc.Phase == FlightPhase.Climb) return true;
            }

            return false;
        }

        private static PoweredPlan Describe(TrajectoryPlan plan)
        {
            if (plan == null)
                return new PoweredPlan { feasible = false, reason = "no plan" };

            if (!plan.IsFeasible)
            {
                return new PoweredPlan
                {
                    feasible = false,
                    refusal = plan.Refusal.ToString(),
                    reason = string.IsNullOrEmpty(plan.InfeasibleReason)
                        ? "infeasible"
                        : plan.InfeasibleReason,
                    availableSeconds = plan.RefusalInfo.AvailableSeconds
                };
            }

            return new PoweredPlan
            {
                feasible = true,
                flightDays = plan.FlightTimeDays,
                deltaVMps = plan.DeltaVMps
            };
        }

        private static PoweredSegment Sprint(double distanceM, double levelG)
        {
            double acceleration = levelG * StandardGravityMps2;
            return new PoweredSegment
            {
                days = 2.0 * Math.Sqrt(distanceM / acceleration) / JulianDate.SecondsPerDay,
                deltaVMps = 2.0 * Math.Sqrt(acceleration * distanceM),
                source = "ideal"
            };
        }

        private static double DistanceM(SolarSystemModel model, Vector3d departurePosition,
            string targetId)
        {
            BodyRuntime target = model.Get(targetId)
                ?? throw new ArgumentException($"No body '{targetId}'.");
            model.ComputeState(target, EpochJulianDate, out Vector3d targetPosition, out _);
            return (targetPosition - departurePosition).Magnitude;
        }

        private static string PlanetId(SolarSystemModel model, string value)
        {
            BodyRuntime body = model.Get(value.Trim().ToLowerInvariant())
                ?? throw new ArgumentException($"No body '{value}'.");
            return body.Id;
        }

        private static string FormatProgress(PoweredRow row)
        {
            string verdict;
            if (row.today == null)
                verdict = "not planned";
            else if (!row.today.feasible)
                verdict = "refused (" + row.today.refusal + ")";
            else
                verdict = $"{row.today.flightDays:F2} d, "
                          + $"{row.today.deltaVMps / 1000.0:F0} km/s";
            return $"{row.fromName} → {row.toName} at {row.levelG:0.#} g: {verdict}";
        }

        private static string ToMarkdown(PoweredRun run)
        {
            var text = new StringBuilder();
            text.AppendLine("# Powered route comparison");
            text.AppendLine();
            text.AppendLine("Recorded " + run.recordedAt + ", " + run.runtime + " "
                + run.configuration + ", JD "
                + run.epochJulianDate.ToString("F1", CultureInfo.InvariantCulture)
                + " (the matrix epoch). All eight major planets, every ordered pair "
                + "except self: 56 pairs at 0.3 g and 1.0 g, **112 rows**.");
            text.AppendLine();
            text.AppendLine("**Model.** " + run.model);
            text.AppendLine();
            text.AppendLine("**Columns.** *Today* is the row's `PlanFastest` — the "
                + "nav minimum, not the trip the plot opens at. *Spiral + coast* is "
                + "Today's own plan when it already flies a spiral (`source: shipped`), "
                + "and otherwise the ideal bang-coast-bang at Today's time "
                + "(`source: ideal`); the Model has the formula. *Sprint* is always the "
                + "ideal zero-coast floor. Phase 3's Sprint row flies the nav minimum "
                + "already in the Today column, so this column is the separate two-body "
                + "floor, not a second shipped route. *Source* describes the Spiral + "
                + "coast cell. *Refusal* is the class a refused Today carries (`Thrust`, "
                + "`ShortWayGeometry`, `TimeBudget`, `Approach`, `BrakeDirection` or "
                + "`Climb`). *Verdict* is one of: `refused` — Today refused, the class "
                + "stands; `keep today` — Today feasible and the ideal spiral + coast "
                + "delta-v is at least 90% of Today's, so there is no delta-v headroom at "
                + "Today's time; the Sprint column carries the faster floor — it ignores "
                + "both wells, so it can also be cheaper; it is not a route (a shipped cell "
                + "is keep today by construction, because it is Today's own plan); "
                + "`coast wins` — Today feasible and the ideal spiral + coast "
                + "delta-v is below 90% of Today's, so the floor shows headroom (Source "
                + "`ideal` marks it as not a shipped route); `sprint only` — Today "
                + "refused, but the ideal sprint time is shorter than the duration the "
                + "refusal names (`RefusalInfo.AvailableSeconds`) — a floor, not an "
                + "offered row. A floor is not a claim: a `coast wins` cell is an ideal "
                + "to investigate, not a route that flies.");
            text.AppendLine();
            if (!run.planned)
            {
                text.AppendLine("**Skeleton run.** No plan was built: the Today and "
                    + "Spiral + coast columns are empty by construction.");
                text.AppendLine();
            }

            text.AppendLine("| Route | Level | Today (d / km/s) | Spiral + coast (d / km/s) "
                + "| Sprint (d / km/s) | Source | Refusal | Verdict |");
            text.AppendLine("|---|---:|---:|---:|---:|---|---|---|");
            bool anyFloor = false;
            foreach (PoweredRow row in run.rows)
            {
                string today = row.today != null && row.today.feasible
                    ? Segment(row.today.flightDays.Value, row.today.deltaVMps.Value)
                    : "—";
                string spiral = row.spiralCoast != null
                    ? Segment(row.spiralCoast.days, row.spiralCoast.deltaVMps)
                    : "—";
                if (row.note != null)
                {
                    spiral += "*";
                    anyFloor = true;
                }

                string source = row.source ?? "—";
                string refusal = row.today != null && !row.today.feasible
                    ? row.today.refusal
                    : "—";
                string verdict = row.today == null
                    ? "not planned"
                    : (row.verdict ?? (row.today.feasible ? "keep today" : "refused"));

                text.AppendLine("| " + row.fromName + " → " + row.toName + " | "
                    + row.levelG.ToString("0.#", CultureInfo.InvariantCulture) + " g | "
                    + today + " | " + spiral + " | "
                    + Segment(row.sprint.days, row.sprint.deltaVMps) + " | "
                    + source + " | " + refusal + " | " + verdict + " |");
            }

            text.AppendLine();
            if (anyFloor)
            {
                text.AppendLine("`*` Today's time is below the sprint's straight-line "
                    + "floor at that level, so there is no coast phase to place and the "
                    + "ideal spiral + coast does not apply; the note in the JSON names "
                    + "the floor and the verdict is `keep today` because the floor "
                    + "cannot show headroom over a plan already faster than it.");
                text.AppendLine();
            }

            if (!run.planned)
            {
                text.AppendLine(run.rows.Count + " rows: skeleton, not planned.");
                text.AppendLine();
            }
            else
            {
                int plotted = 0;
                var verdicts = new SortedDictionary<string, int>(StringComparer.Ordinal);
                var sources = new SortedDictionary<string, int>(StringComparer.Ordinal);
                foreach (PoweredRow row in run.rows)
                {
                    if (row.today != null && row.today.feasible) plotted++;
                    string verdict = row.verdict ?? "not planned";
                    verdicts[verdict] = verdicts.TryGetValue(verdict, out int v) ? v + 1 : 1;
                    string source = row.source ?? "—";
                    sources[source] = sources.TryGetValue(source, out int s) ? s + 1 : 1;
                }

                text.AppendLine(run.rows.Count + " rows: " + plotted + " plot today and "
                    + (run.rows.Count - plotted) + " refuse.");
                text.Append("Verdicts: ");
                text.Append(JoinCounts(verdicts));
                text.AppendLine(".");
                text.Append("Spiral + coast sources: ");
                text.Append(JoinCounts(sources));
                text.AppendLine(".");
                text.AppendLine();
            }
            text.AppendLine("Spiral stop anchor: Jupiter's conic parking orbit at "
                + run.spiralStop.levelG.ToString("0.###", CultureInfo.InvariantCulture)
                + " g to v∞ = " + run.spiralStop.vInfinityMps.ToString("F0",
                    CultureInfo.InvariantCulture) + " m/s is "
                + run.spiralStop.durationHours.ToString("F3", CultureInfo.InvariantCulture)
                + " h and " + (run.spiralStop.deltaVMps / 1000.0).ToString("F1",
                    CultureInfo.InvariantCulture) + " km/s.");
            text.AppendLine();

            return text.ToString();
        }

        private static string JoinCounts(SortedDictionary<string, int> counts)
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> pair in counts)
                parts.Add(pair.Key + " " + pair.Value.ToString(CultureInfo.InvariantCulture));
            return string.Join(", ", parts);
        }

        private static string Segment(double days, double deltaVMps) =>
            days.ToString("F2", CultureInfo.InvariantCulture) + " / "
            + (deltaVMps / 1000.0).ToString("F0", CultureInfo.InvariantCulture);
    }

    internal sealed class PoweredRun
    {
        public string model { get; set; }
        public double epochJulianDate { get; set; }
        public string recordedAt { get; set; }
        public string runtime { get; set; }
        public string configuration { get; set; }
        public bool planned { get; set; }
        public List<double> levels { get; set; }
        public int rowCount { get; set; }
        public SpiralStopReport spiralStop { get; set; }
        public List<PoweredRow> rows { get; set; }
    }

    internal sealed class PoweredRow
    {
        public string from { get; set; }
        public string fromName { get; set; }
        public string to { get; set; }
        public string toName { get; set; }
        public double levelG { get; set; }
        public double distanceM { get; set; }
        public PoweredPlan today { get; set; }
        public PoweredSegment spiralCoast { get; set; }
        public PoweredSegment sprint { get; set; }
        public string source { get; set; }
        public string verdict { get; set; }
        public string note { get; set; }
    }

    internal sealed class PoweredPlan
    {
        public bool feasible { get; set; }
        public double? flightDays { get; set; }
        public double? deltaVMps { get; set; }
        public string refusal { get; set; }
        public string reason { get; set; }
        public double? availableSeconds { get; set; }
    }

    internal sealed class PoweredSegment
    {
        public double days { get; set; }
        public double deltaVMps { get; set; }
        public string source { get; set; }
    }

    internal sealed class SpiralStopReport
    {
        public double levelG { get; set; }
        public double vInfinityMps { get; set; }
        public double startRadiusM { get; set; }
        public double durationHours { get; set; }
        public double deltaVMps { get; set; }
        public double endRadiusM { get; set; }
        public double endSpeedMps { get; set; }
        public double endSpecificEnergyM2S2 { get; set; }
    }
}
