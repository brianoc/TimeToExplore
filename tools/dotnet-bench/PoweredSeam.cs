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
    /// The powered-seam probe: for every crossing the ballistic matrix refuses
    /// on short-way geometry, build <see cref="TripPlanner.PlanPowered"/> at a
    /// sweep of trip times, to see whether the line-of-sight crossing closes
    /// where the Lambert short way does not.
    ///
    /// The sweep is a multiple of the ideal zero-coast floor
    /// (<c>2 sqrt(D/a)</c>), because a refused crossing has no default trip
    /// time to borrow. The floor ignores both wells, so 1x is not a candidate;
    /// the plot's opening trip at Jupiter -> Earth sits at about 4.4x its
    /// floor. The sweep stops at 12x because the brake starts inside the
    /// target's handover ceiling on a long coast, so longer is not monotone.
    ///
    /// This is a measurement instrument, not a route. It changes no production
    /// code and claims no cell: a feasible build here is evidence for a
    /// follow-up, not a shipped plan.
    /// </summary>
    internal static class PoweredSeamProbe
    {
        private const double EpochJulianDate = 2461359.5;
        private const double StandardGravityMps2 = 9.80665;

        /// <summary>The cells the 2026-11-29 matrix refuses on short-way
        /// geometry, all at 0.3 g. The five `TimeBudget` cells are deliberately
        /// absent: they fail on the departure's time, not on the Lambert
        /// geometry, and are a separate problem.</summary>
        private static readonly (string From, string To)[] Cells =
        {
            ("mercury", "saturn"),
            ("mercury", "uranus"),
            ("mercury", "neptune"),
            ("venus", "saturn"),
            ("venus", "neptune"),
            ("earth", "saturn"),
            ("earth", "neptune"),
            ("mars", "saturn"),
            ("mars", "uranus"),
            ("mars", "neptune"),
            ("jupiter", "neptune")
        };

        /// <summary>Multiples of the ideal zero-coast floor to build at.</summary>
        private static readonly double[] Multiples =
            { 1.0, 1.5, 2.0, 2.5, 3.0, 4.0, 6.0, 8.0, 12.0 };

        private const double LevelG = 0.3;

        internal static int Run(string dataPath, string outputPath,
            string fromFilter, string toFilter, bool trace,
            IReadOnlyList<double> multiples)
        {
            if (multiples == null || multiples.Count == 0) multiples = Multiples;

            var model = new SolarSystemModel();
            model.Load(File.ReadAllText(dataPath));

            var planner = new TripPlanner(model, new GravityField(model))
            {
                ArrivalStyle = CaptureStyle.Conic,
                BurnLevelG = LevelG
            };

            string fromId = string.IsNullOrEmpty(fromFilter) ? null : PlanetId(model, fromFilter);
            string toId = string.IsNullOrEmpty(toFilter) ? null : PlanetId(model, toFilter);

            var report = new SeamReport
            {
                recordedAt = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm zzz",
                    CultureInfo.InvariantCulture),
                runtime = ".NET " + Environment.Version + " (CoreCLR)",
                configuration = AppContext.BaseDirectory.Contains("/Debug/",
                    StringComparison.Ordinal) ? "Debug" : "Release",
                epochJulianDate = EpochJulianDate,
                levelG = LevelG,
                multiples = new List<double>(multiples),
                cells = new List<SeamCell>()
            };

            foreach ((string fromKey, string toKey) in Cells)
            {
                if (fromId != null && fromKey != fromId) continue;
                if (toId != null && toKey != toId) continue;
                SeamCell cell = Measure(model, planner, fromKey, toKey, trace, multiples);
                report.cells.Add(cell);
                Console.Error.WriteLine(FormatProgress(cell));
            }

            string json = JsonSerializer.Serialize(report, new JsonSerializerOptions
            {
                WriteIndented = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.Never
            });
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");
            File.WriteAllText(outputPath, json);
            Console.Error.WriteLine("Wrote " + outputPath);

            string markdown = ToMarkdown(report);
            string markdownPath = Path.ChangeExtension(outputPath, ".md");
            File.WriteAllText(markdownPath, markdown);
            Console.Error.WriteLine("Wrote " + markdownPath);
            Console.WriteLine(markdown);

            return 0;
        }

        private static SeamCell Measure(SolarSystemModel model, TripPlanner planner,
            string fromId, string toId, bool trace, IReadOnlyList<double> multiples)
        {
            string departureId = DepartureIdFor(fromId);
            ShipState departure = BenchInputs.DepartureState(model, departureId,
                EpochJulianDate);
            BodyRuntime from = model.Get(fromId) ?? throw new ArgumentException(
                $"No body '{fromId}'.");
            BodyRuntime to = model.Get(toId) ?? throw new ArgumentException(
                $"No body '{toId}'.");

            model.ComputeState(to, EpochJulianDate, out Vector3d targetPosition, out _);
            double distanceM = (targetPosition - departure.PositionM).Magnitude;
            double floorSeconds = 2.0 * Math.Sqrt(distanceM
                / (LevelG * StandardGravityMps2));

            var cell = new SeamCell
            {
                from = fromId,
                fromName = from.Name,
                to = toId,
                toName = to.Name,
                distanceM = distanceM,
                floorDays = floorSeconds / JulianDate.SecondsPerDay,
                samples = new List<SeamSample>()
            };

            foreach (double multiple in multiples)
            {
                double seconds = multiple * floorSeconds;

                // The plan's refusal sentence says only that the seam is
                // absent; the seed's own sentence is the diagnosis. Keep it
                // when the seed is the cause, so the JSON records why.
                string seedReason = null;
                planner.Trace = line =>
                {
                    if (line.Contains("burn-only seed is not available",
                            StringComparison.Ordinal))
                        seedReason = line;
                    if (trace) Console.Error.WriteLine(line);
                };

                long started = Environment.TickCount64;
                TrajectoryPlan plan = planner.PlanPowered(departure, toId, seconds);
                long elapsed = Environment.TickCount64 - started;

                var sample = new SeamSample
                {
                    multiple = multiple,
                    days = seconds / JulianDate.SecondsPerDay,
                    feasible = plan.IsFeasible,
                    buildMs = elapsed
                };

                sample.refusal = plan.Refusal.ToString();
                sample.reason = plan.InfeasibleReason;
                if (plan.IsFeasible)
                {
                    sample.flightDays = plan.FlightTimeDays;
                    sample.deltaVMps = plan.DeltaVMps;
                    sample.arcs = plan.Arcs.Count;
                }
                else
                {
                    sample.availableSeconds = plan.RefusalInfo.AvailableSeconds;
                    sample.seedReason = seedReason;
                }

                cell.samples.Add(sample);
            }

            foreach (SeamSample sample in cell.samples)
            {
                if (!sample.feasible) continue;
                cell.firstFeasibleMultiple ??= sample.multiple;
                if (cell.lowestDeltaVMps is null || sample.deltaVMps < cell.lowestDeltaVMps)
                {
                    cell.lowestDeltaVMps = sample.deltaVMps;
                    cell.lowestDeltaVMultiple = sample.multiple;
                }
            }

            cell.plots = cell.firstFeasibleMultiple.HasValue;
            return cell;
        }

        private static string PlanetId(SolarSystemModel model, string value)
        {
            BodyRuntime body = model.Get(value.Trim().ToLowerInvariant())
                ?? throw new ArgumentException($"No body '{value}'.");
            return body.Id;
        }

        private static string DepartureIdFor(string bodyId) =>
            bodyId == "earth" ? "gateway" : bodyId;

        private static string FormatProgress(SeamCell cell)
        {
            if (!cell.plots)
            {
                string classes = string.Join("/", UniqueClasses(cell));
                return $"{cell.fromName} → {cell.toName}: no seam at "
                    + string.Join(", ", MultiplesString(cell)) + $" ({classes})";
            }

            return $"{cell.fromName} → {cell.toName}: plots from "
                + cell.firstFeasibleMultiple.Value.ToString("0.#", CultureInfo.InvariantCulture)
                + "x, cheapest "
                + (cell.lowestDeltaVMps.Value / 1000.0).ToString("F0",
                    CultureInfo.InvariantCulture)
                + " km/s at "
                + cell.lowestDeltaVMultiple.Value.ToString("0.#", CultureInfo.InvariantCulture)
                + "x";
        }

        private static IEnumerable<string> MultiplesString(SeamCell cell)
        {
            foreach (SeamSample sample in cell.samples)
                yield return sample.multiple.ToString("0.#", CultureInfo.InvariantCulture) + "x";
        }

        private static IEnumerable<string> UniqueClasses(SeamCell cell)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (SeamSample sample in cell.samples)
            {
                if (sample.refusal != null && seen.Add(sample.refusal))
                    yield return sample.refusal;
            }
        }

        private static string ToMarkdown(SeamReport report)
        {
            var text = new StringBuilder();
            text.AppendLine("# Powered-seam probe");
            text.AppendLine();
            text.AppendLine("Recorded " + report.recordedAt + ", " + report.runtime + " "
                + report.configuration + ", JD "
                + report.epochJulianDate.ToString("F1", CultureInfo.InvariantCulture)
                + ", " + report.levelG.ToString("0.#", CultureInfo.InvariantCulture)
                + " g. The eleven crossings the ballistic matrix refuses on "
                + "`ShortWayGeometry`, each built with `TripPlanner.PlanPowered` at "
                + "the ideal zero-coast floor times the listed multiple. A refused "
                + "crossing has no default trip time, so the floor is the only "
                + "duration available without inventing one.");
            text.AppendLine();
            text.AppendLine("This probe changes no production code and claims no cell. "
                + "A feasible build is evidence for a follow-up, not a shipped route.");
            text.AppendLine();
            text.AppendLine("| Route | Floor (d) | "
                + string.Join(" | ", MultiplesHeaders(report.multiples)) + " | Plots |");
            text.Append("|---|---:|");
            for (int i = 0; i < report.multiples.Count; i++) text.Append("---:|");
            text.AppendLine("---|");

            foreach (SeamCell cell in report.cells)
            {
                text.Append("| " + cell.fromName + " → " + cell.toName + " | "
                    + cell.floorDays.ToString("F2", CultureInfo.InvariantCulture) + " | ");
                foreach (SeamSample sample in cell.samples)
                {
                    text.Append(sample.feasible
                        ? "**" + sample.deltaVMps.Value.ToString("F0",
                            CultureInfo.InvariantCulture) + "** | "
                        : "— | ");
                }

                text.AppendLine(cell.plots ? "yes |" : "no |");
            }

            text.AppendLine();
            text.AppendLine("A cell is the **delta-v in m/s** of the feasible powered "
                + "build at that multiple; `—` is a refusal. The full refusal class and "
                + "sentence for every point are in the JSON.");
            text.AppendLine();

            int plots = 0;
            foreach (SeamCell cell in report.cells)
                if (cell.plots) plots++;

            text.AppendLine(report.cells.Count
                + (report.cells.Count == 1 ? " cell: " : " cells: ") + plots
                + " close at some multiple and " + (report.cells.Count - plots)
                + " refuse at every one.");
            text.AppendLine();
            return text.ToString();
        }

        private static IEnumerable<string> MultiplesHeaders(IReadOnlyList<double> multiples)
        {
            foreach (double multiple in multiples)
                yield return multiple.ToString("0.#", CultureInfo.InvariantCulture) + "×";
        }
    }

    internal sealed class SeamReport
    {
        public string recordedAt { get; set; }
        public string runtime { get; set; }
        public string configuration { get; set; }
        public double epochJulianDate { get; set; }
        public double levelG { get; set; }
        public List<double> multiples { get; set; }
        public List<SeamCell> cells { get; set; }
    }

    internal sealed class SeamCell
    {
        public string from { get; set; }
        public string fromName { get; set; }
        public string to { get; set; }
        public string toName { get; set; }
        public double distanceM { get; set; }
        public double floorDays { get; set; }
        public bool plots { get; set; }
        public double? firstFeasibleMultiple { get; set; }
        public double? lowestDeltaVMps { get; set; }
        public double? lowestDeltaVMultiple { get; set; }
        public List<SeamSample> samples { get; set; }
    }

    internal sealed class SeamSample
    {
        public double multiple { get; set; }
        public double days { get; set; }
        public bool feasible { get; set; }
        public double? flightDays { get; set; }
        public double? deltaVMps { get; set; }
        public int? arcs { get; set; }
        public string refusal { get; set; }
        public string reason { get; set; }
        public string seedReason { get; set; }
        public double? availableSeconds { get; set; }
        public long buildMs { get; set; }
    }
}
