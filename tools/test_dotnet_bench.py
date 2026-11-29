"""Guards the plain .NET benchmark harness against route drift.

The harness in tools/dotnet-bench duplicates the six routes the Editor
benchmark defines, because it compiles without UnityEditor. A duplicated list
is only honest while it matches, so the tooling suite fails when it does not.
The plot matrix has the same problem with the catalogue's eight planets.
"""

from __future__ import annotations

import json
import os
import re
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ROUTES = ROOT / "TimeToExplore/Assets/Scripts/Simulation/BenchmarkRoutes.cs"
HARNESS = ROOT / "tools/dotnet-bench/Program.cs"
MATRIX = ROOT / "tools/dotnet-bench/Matrix.cs"
POWERED = ROOT / "tools/dotnet-bench/Powered.cs"
POWERED_SEAM = ROOT / "tools/dotnet-bench/PoweredSeam.cs"
SCRIPT = ROOT / "tools/dotnet-bench.sh"
CATALOGUE = ROOT / "TimeToExplore/Assets/Resources/solar_system.json"

MAJOR_PLANETS = [
    "mercury", "venus", "earth", "mars",
    "jupiter", "saturn", "uranus", "neptune",
]


def matrix_planet_ids() -> list[str]:
    text = MATRIX.read_text(encoding="utf-8")
    block = re.search(r"Planets =\s*\{(.*?)\};", text, re.S)
    if block is None:
        return []
    return re.findall(r'\("([a-z]+)",', block.group(1))


def powered_planet_ids() -> list[str]:
    text = POWERED.read_text(encoding="utf-8")
    block = re.search(r"Planets =\s*\{(.*?)\};", text, re.S)
    if block is None:
        return []
    return re.findall(r'\("([a-z]+)",', block.group(1))


def route_ids(path: Path, constructor: str) -> list[str]:
    text = path.read_text(encoding="utf-8")
    pattern = re.compile(rf'new {constructor}\(\s*"([^"]+)"')
    return pattern.findall(text)


class DotnetBenchRouteTests(unittest.TestCase):
    def test_routes_match_the_editor_benchmark(self) -> None:
        editor = route_ids(ROUTES, "BenchmarkRoute")
        harness = route_ids(HARNESS, "Route")
        self.assertTrue(editor, "no routes found in the shared benchmark routes")
        self.assertEqual(editor, harness)

    def test_every_route_has_a_target(self) -> None:
        for route in route_ids(HARNESS, "Route"):
            self.assertTrue(route)

    def test_the_harness_refuses_an_unknown_configuration(self) -> None:
        result = subprocess.run(
            ["bash", str(SCRIPT), "--configuration", "Nonsense"],
            capture_output=True,
            text=True,
            check=False,
        )
        self.assertEqual(result.returncode, 2)
        self.assertIn("Debug or Release", result.stderr)


class DotnetBenchMatrixTests(unittest.TestCase):
    def test_the_matrix_covers_every_major_planet(self) -> None:
        self.assertEqual(matrix_planet_ids(), MAJOR_PLANETS)

    def test_every_matrix_planet_is_a_catalogue_planet(self) -> None:
        catalogue = json.loads(CATALOGUE.read_text(encoding="utf-8"))
        planets = {
            body["id"] for body in catalogue["bodies"] if body.get("kind") == "planet"
        }
        self.assertEqual(planets, set(MAJOR_PLANETS))

    def test_the_matrix_is_wired_into_the_script(self) -> None:
        script = SCRIPT.read_text(encoding="utf-8")
        self.assertIn("--matrix", script)
        self.assertIn("--markdown", script)
        self.assertIn("--runs", script)


class DotnetBenchPoweredWiringTests(unittest.TestCase):
    """The powered comparison is a tooling path, so its wiring and its planet
    list are checked without running the planner."""

    def test_the_powered_mode_is_wired_into_the_script(self) -> None:
        script = SCRIPT.read_text(encoding="utf-8")
        for option in (
            "--powered",
            "--powered-plan",
            "--powered-from",
            "--powered-to",
            "--powered-level",
            "--spiral-stop",
        ):
            self.assertIn(option, script)
        self.assertIn("build/powered-comparison-final.json", script)
        self.assertIn("build/powered-comparison-final.md", script)

    def test_the_powered_planets_match_the_matrix(self) -> None:
        self.assertEqual(powered_planet_ids(), MAJOR_PLANETS)
        self.assertEqual(powered_planet_ids(), matrix_planet_ids())


class DotnetBenchPoweredSeamWiringTests(unittest.TestCase):
    """The powered-seam probe is a tooling path: its wiring and its cell list
    are checked without running the planner, so a drift fails the fast gates."""

    def test_the_seam_mode_is_wired_into_the_script(self) -> None:
        script = SCRIPT.read_text(encoding="utf-8")
        for option in ("--powered-seam-from", "--powered-seam-to"):
            self.assertIn(option, script)
        self.assertIn("build/powered-seam-probe.json", script)
        # The dispatch, not just the header comment or the default path.
        self.assertIn('--powered-seam --out "$OUT"', script)

    def test_the_probe_covers_the_short_way_refusals(self) -> None:
        cells = seam_cells()
        self.assertEqual(len(cells), 11, "the 2026-11-29 short-way refusals")
        self.assertEqual(len(set(cells)), 11, "no duplicated crossing")
        for body in {body for pair in cells for body in pair}:
            self.assertIn(body, MAJOR_PLANETS)
        # The five TimeBudget cells are a different fault: the departure's
        # time, not the Lambert geometry. They stay out of this probe.
        for pair in (
            ("jupiter", "saturn"),
            ("jupiter", "uranus"),
            ("saturn", "neptune"),
            ("uranus", "saturn"),
            ("uranus", "neptune"),
        ):
            self.assertNotIn(pair, cells)

    def test_the_default_sweep_is_the_nine_multiples(self) -> None:
        self.assertEqual(
            seam_default_multiples(),
            [1.0, 1.5, 2.0, 2.5, 3.0, 4.0, 6.0, 8.0, 12.0],
        )


DOTNET = os.environ.get("DOTNET", "dotnet")
LINE = re.compile(
    r"class: (\w+), transfer angle (\d+\.\d+ rad|-), "
    r"available (\d+ s|-), climb (\d+ s|-)"
)
SENSE = re.compile(r"second burn (Brake|Accelerate)")


def number(value: str) -> float:
    return float(value.split()[0])


def probe_output(from_id: str, to_id: str, days: float, level: float) -> str:
    """Run one probe and return its whole output."""
    result = subprocess.run(
        [
            "bash",
            str(SCRIPT),
            "--probe-from", from_id,
            "--probe-to", to_id,
            "--probe-days", str(days),
            "--probe-level", str(level),
        ],
        capture_output=True,
        text=True,
        check=False,
        timeout=180,
    )
    # A refused probe exits 1; that is its verdict, not a harness error.
    if result.returncode not in (0, 1):
        raise AssertionError(result.stderr)
    return result.stdout


def probe(from_id: str, to_id: str, days: float, level: float) -> list[tuple]:
    """Run one probe and return its (class, angle, available, climb) lines."""
    return LINE.findall(probe_output(from_id, to_id, days, level))


def powered_output(*args: str) -> tuple[dict, str]:
    """Run the powered comparison into a temporary directory and return its
    JSON and Markdown. The temporary files never land in build/."""
    with tempfile.TemporaryDirectory() as directory:
        output = Path(directory) / "powered.json"
        markdown = Path(directory) / "powered.md"
        result = subprocess.run(
            [
                "bash", str(SCRIPT), "--powered", *args,
                "--out", str(output), "--markdown", str(markdown),
            ],
            capture_output=True,
            text=True,
            check=False,
            timeout=600,
        )
        if result.returncode != 0:
            raise AssertionError(result.stderr[-3000:])
        return (
            json.loads(output.read_text(encoding="utf-8")),
            markdown.read_text(encoding="utf-8"),
        )


@unittest.skipUnless(shutil.which(DOTNET), "the .NET SDK is not installed")
class DotnetBenchProbeTests(unittest.TestCase):
    """The probe prints the typed refusal beside the human sentence."""

    def test_the_script_passes_the_probe_through(self) -> None:
        script = SCRIPT.read_text(encoding="utf-8")
        self.assertIn("--probe-from", script)
        self.assertIn("--probe-days", script)

    def test_a_geometry_refusal_prints_its_class_and_angle(self) -> None:
        lines = probe("Mars", "Earth", 54, 0.3)
        self.assertEqual(len(lines), 2, "the coast and full probes both print")
        for refusal, angle, available, climb in lines:
            self.assertEqual(refusal, "ShortWayGeometry")
            self.assertNotEqual(angle, "-", "the geometry refusal carries its angle")
            self.assertGreater(number(angle), 0.0)
            self.assertEqual(available, "-")
            self.assertEqual(climb, "-")

    def test_a_jupiter_departure_plots_at_point_three_g(self) -> None:
        """The spiral has no level gate: at 0.3 g the second departure model
        flies the prograde burn and conic coast, so both probes plot. The
        ballistic refusal is pinned in the Unity suite with the seam off."""
        output = probe_output("Jupiter", "Earth", 200, 0.3)
        lines = LINE.findall(output)
        self.assertEqual(len(lines), 2)
        for refusal, angle, available, climb in lines:
            self.assertEqual(refusal, "None")
            self.assertEqual(angle, "-")
            self.assertEqual(available, "-")
            self.assertEqual(climb, "-")
        self.assertEqual(output.count("feasible True"), 2)
        self.assertNotIn("stays above", output)

    def test_a_jupiter_departure_plots_at_one_g(self) -> None:
        """The spiral's exit measurement: at 1 g the second departure
        model flies a prograde finite burn to the split's energy and a conic
        coast, so both the coast and full probes plot."""
        output = probe_output("Jupiter", "Earth", 200, 1.0)
        lines = LINE.findall(output)
        self.assertEqual(len(lines), 2, "the coast and full probes both print")
        for refusal, angle, available, climb in lines:
            self.assertEqual(refusal, "None")
            self.assertEqual(angle, "-")
            self.assertEqual(available, "-")
            self.assertEqual(climb, "-")
        self.assertEqual(output.count("feasible True"), 2)
        self.assertNotIn("stays above", output)

    def test_a_feasible_plan_prints_none(self) -> None:
        lines = probe("Earth", "Mars", 90, 0.3)
        self.assertEqual(len(lines), 2)
        for refusal, angle, available, climb in lines:
            self.assertEqual(refusal, "None")
            self.assertEqual(angle, "-")

    def test_a_brake_direction_refusal_is_closed_by_the_accelerating_variant(self) -> None:
        """The coast path still refuses; the full build takes the prograde
        second-burn basin and plots. The sense names which burn was flown."""
        for to_id, days in (("Venus", 35), ("Earth", 60)):
            output = probe_output("Mercury", to_id, days, 0.3)
            lines = LINE.findall(output)
            self.assertEqual(len(lines), 2, "the coast and full probes both print")
            self.assertEqual(lines[0][0], "BrakeDirection",
                             "the coast path still refuses; it is unchanged")
            self.assertEqual(lines[1][0], "None", "the full build plots")
            self.assertEqual(SENSE.findall(output), ["Brake", "Accelerate"])
            self.assertEqual(output.count("feasible True"), 1,
                             "only the full build plots")


def seam_cells() -> list[tuple[str, str]]:
    text = POWERED_SEAM.read_text(encoding="utf-8")
    block = re.search(r"Cells =\s*\{(.*?)\};", text, re.S)
    if block is None:
        return []
    return re.findall(r'\("([a-z]+)",\s*"([a-z]+)"\)', block.group(1))


def seam_default_multiples() -> list[float]:
    text = POWERED_SEAM.read_text(encoding="utf-8")
    block = re.search(r"Multiples =\s*\{([^}]*)\}", text, re.S)
    if block is None:
        return []
    return [float(value) for value in re.findall(r"([\d.]+)", block.group(1))]


def seam_output(*args: str) -> dict:
    """Run the powered-seam probe into a temporary directory and return its
    JSON. The temporary file never lands in build/."""
    with tempfile.TemporaryDirectory() as directory:
        output = Path(directory) / "seam.json"
        result = subprocess.run(
            [
                "bash", str(SCRIPT), "--powered-seam", *args,
                "--out", str(output),
            ],
            capture_output=True,
            text=True,
            check=False,
            timeout=600,
        )
        if result.returncode != 0:
            raise AssertionError(result.stderr[-3000:])
        return json.loads(output.read_text(encoding="utf-8"))


@unittest.skipUnless(shutil.which(DOTNET), "the .NET SDK is not installed")
class DotnetBenchPoweredTests(unittest.TestCase):
    """The powered comparison writes the row set the plan asks for, and its
    hand-worked anchors survive the real planner and the real model."""

    def test_the_skeleton_writes_every_pair_at_both_levels(self) -> None:
        data, markdown = powered_output("--powered-plan", "false")
        rows = data["rows"]
        self.assertEqual(data["rowCount"], 112)
        self.assertEqual(len(rows), 112)
        pairs = {(row["from"], row["to"]) for row in rows}
        self.assertEqual(len(pairs), 56, "every ordered pair, no self pair")
        keys = {(row["from"], row["to"], row["levelG"]) for row in rows}
        self.assertEqual(len(keys), 112, "one row per pair and level")
        self.assertEqual({row["levelG"] for row in rows}, {0.3, 1.0})
        self.assertEqual(data["levels"], [0.3, 1.0])
        for row in rows:
            self.assertNotEqual(row["from"], row["to"])
            self.assertIsNone(row["today"], "the skeleton builds no plan")
            self.assertIsNone(row["spiralCoast"], "no Today time, no spiral")
            self.assertIsNotNone(row["sprint"], "the sprint needs only the distance")
            self.assertEqual(row["sprint"]["source"], "ideal")
            self.assertGreater(row["distanceM"], 0.0)
        self.assertIn("Spiral + coast", markdown)
        self.assertIn("112 rows", markdown)
        table_rows = [
            line for line in markdown.splitlines()
            if line.startswith("| ") and " g | " in line
        ]
        self.assertEqual(len(table_rows), 112, "the table writes every row")

    def test_the_final_table_has_the_eight_columns(self) -> None:
        _, markdown = powered_output("--powered-plan", "false")
        header = (
            "| Route | Level | Today (d / km/s) | Spiral + coast (d / km/s) "
            "| Sprint (d / km/s) | Source | Refusal | Verdict |"
        )
        self.assertIn(header, markdown)
        table_rows = [
            line for line in markdown.splitlines()
            if line.startswith("| ") and " g | " in line
        ]
        self.assertEqual(len(table_rows), 112)
        for line in table_rows:
            self.assertEqual(len(line.split("|")), 10,
                             f"eight columns: {line}")

    def test_the_earth_mars_row_is_the_ideal_coast_floor(self) -> None:
        """The table's one anchor: Gateway → Mars at 0.3 g plots today on the
        ballistic departure, so Spiral + coast is the ideal bang-coast-bang at
        today's time, the sprint is the zero-coast floor, and the floor shows
        real headroom at the same time."""
        data, markdown = powered_output(
            "--powered-from", "Earth",
            "--powered-to", "Mars",
            "--powered-level", "0.3",
        )
        self.assertEqual(data["rowCount"], 1)
        row = data["rows"][0]
        self.assertTrue(row["today"]["feasible"])
        self.assertIsNone(row["today"]["refusal"])
        self.assertAlmostEqual(row["today"]["flightDays"], 6.67, delta=0.05)
        self.assertAlmostEqual(row["today"]["deltaVMps"], 1_538_000, delta=2_000)
        self.assertEqual(row["source"], "ideal")
        self.assertEqual(row["spiralCoast"]["source"], "ideal")
        self.assertEqual(row["spiralCoast"]["days"], row["today"]["flightDays"])
        self.assertAlmostEqual(
            row["spiralCoast"]["deltaVMps"], 951_000, delta=2_000
        )
        self.assertAlmostEqual(row["sprint"]["days"], 5.99, delta=0.05)
        self.assertAlmostEqual(row["sprint"]["deltaVMps"], 1_523_000, delta=3_000)
        self.assertEqual(row["sprint"]["source"], "ideal")
        self.assertEqual(row["verdict"], "coast wins")
        self.assertIn("| Earth → Mars |", markdown)
        self.assertIn("| ideal | — | coast wins |", markdown)

    def test_one_row_reproduces_the_jupiter_mars_sprint(self) -> None:
        data, _ = powered_output(
            "--powered-from", "Jupiter",
            "--powered-to", "Mars",
            "--powered-level", "0.3",
        )
        self.assertEqual(data["rowCount"], 1)
        row = data["rows"][0]
        self.assertEqual((row["from"], row["to"], row["levelG"]),
                         ("jupiter", "mars", 0.3))
        self.assertEqual(data["levels"], [0.3])
        self.assertTrue(row["today"]["feasible"],
                        "the spiral departure plots Jupiter at 0.3 g")
        self.assertIsNone(row["today"]["refusal"])
        self.assertAlmostEqual(row["today"]["flightDays"], 62.11, delta=0.05)
        self.assertAlmostEqual(row["today"]["deltaVMps"], 452_300, delta=1_000)
        self.assertIsNotNone(row["spiralCoast"],
                             "a plotted Today has a spiral + coast time")
        self.assertAlmostEqual(row["sprint"]["days"], 10.4, delta=0.1)
        self.assertAlmostEqual(row["sprint"]["deltaVMps"], 2_642_000, delta=5_000)

    def test_one_row_reproduces_the_jupiter_earth_spiral(self) -> None:
        data, _ = powered_output(
            "--powered-from", "Jupiter",
            "--powered-to", "Earth",
            "--powered-level", "1",
        )
        self.assertEqual(data["rowCount"], 1)
        row = data["rows"][0]
        self.assertEqual(data["levels"], [1.0])
        self.assertTrue(row["today"]["feasible"])
        self.assertAlmostEqual(row["today"]["flightDays"], 84.74, delta=0.05)
        self.assertAlmostEqual(row["today"]["deltaVMps"], 290_300, delta=2_000)
        self.assertEqual(row["source"], "shipped",
                         "today already flies the spiral on this row")
        self.assertEqual(row["spiralCoast"]["source"], "shipped")
        self.assertAlmostEqual(
            row["spiralCoast"]["deltaVMps"], row["today"]["deltaVMps"], delta=1.0
        )
        self.assertEqual(row["spiralCoast"]["days"], row["today"]["flightDays"])
        self.assertEqual(row["verdict"], "keep today")
        self.assertAlmostEqual(row["sprint"]["days"], 6.57, delta=0.05)
        self.assertAlmostEqual(
            row["sprint"]["deltaVMps"], 5_567_000, delta=5_000
        )

    def test_the_spiral_stop_anchor(self) -> None:
        result = subprocess.run(
            ["bash", str(SCRIPT), "--spiral-stop"],
            capture_output=True,
            text=True,
            check=False,
            timeout=180,
        )
        self.assertEqual(result.returncode, 0, result.stderr[-2000:])
        match = re.search(r"hours ([\d.]+), delta-v ([\d,]+) m/s", result.stdout)
        self.assertIsNotNone(match, result.stdout)
        self.assertAlmostEqual(float(match.group(1)), 0.55, delta=0.03)
        self.assertAlmostEqual(
            float(match.group(2).replace(",", "")), 19_100, delta=400
        )

    def test_the_jupiter_one_g_probe_delta_v_anchor(self) -> None:
        output = probe_output("Jupiter", "Earth", 200, 1.0)
        match = re.search(r"delta-v ([\d.]+) m/s", output)
        self.assertIsNotNone(match, output)
        self.assertAlmostEqual(float(match.group(1)), 95_854, delta=1_000)


@unittest.skipUnless(shutil.which(DOTNET), "the .NET SDK is not installed")
class DotnetBenchPoweredSeamTests(unittest.TestCase):
    """The probe's two verdicts: a long haul has no seam at any multiple, and a
    Saturn crossing closes only on a narrow band before the approach ceiling
    refuses. These pin the finding, not a route."""

    def test_a_short_way_crossing_has_no_seam_at_any_sampled_multiple(self) -> None:
        data = seam_output(
            "--powered-seam-from", "Mercury",
            "--powered-seam-to", "Saturn",
            "--powered-seam-multiples", "2,3",
        )
        self.assertEqual(len(data["cells"]), 1)
        cell = data["cells"][0]
        self.assertFalse(cell["plots"])
        self.assertEqual(
            [sample["multiple"] for sample in cell["samples"]],
            [2.0, 3.0],
        )
        for sample in cell["samples"]:
            self.assertFalse(sample["feasible"])
            self.assertEqual(sample["refusal"], "ShortWayGeometry")
            self.assertIn("no seam", sample["reason"])
            self.assertIn("burn-only seed is not available", sample["seedReason"],
                          "the plan's generic sentence hides the seed wall")
            self.assertIn("does not close on the capture entry", sample["seedReason"])

    def test_a_saturn_crossing_closes_on_a_narrow_band(self) -> None:
        data = seam_output(
            "--powered-seam-from", "Earth",
            "--powered-seam-to", "Saturn",
            "--powered-seam-multiples", "1.5,2,2.5,3",
        )
        self.assertEqual(len(data["cells"]), 1)
        cell = data["cells"][0]
        self.assertTrue(cell["plots"])
        by_multiple = {sample["multiple"]: sample for sample in cell["samples"]}
        for multiple in (1.5, 2.0, 2.5):
            self.assertTrue(by_multiple[multiple]["feasible"],
                            f"the band includes {multiple}x")
        self.assertFalse(by_multiple[3.0]["feasible"],
                         "the approach ceiling closes the band above 2.5x")
        self.assertEqual(by_multiple[3.0]["refusal"], "Approach")
        self.assertAlmostEqual(
            by_multiple[2.0]["deltaVMps"], 1_932_959, delta=5_000
        )
        self.assertEqual(cell["firstFeasibleMultiple"], 1.5)


if __name__ == "__main__":
    unittest.main()
