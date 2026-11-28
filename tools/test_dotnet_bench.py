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
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ROUTES = ROOT / "TimeToExplore/Assets/Scripts/Simulation/BenchmarkRoutes.cs"
HARNESS = ROOT / "tools/dotnet-bench/Program.cs"
MATRIX = ROOT / "tools/dotnet-bench/Matrix.cs"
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

    def test_a_jupiter_departure_refuses_on_the_break_not_the_trip_cap(self) -> None:
        """At 0.3 g the powered climb's level gate keeps the ballistic departure,
        and the conic parking orbit sits inside the drive's gravity ceiling, so
        the break never falls below the commanded level. The refusal names a
        break inside the parking orbit, not the whole trip."""
        output = probe_output("Jupiter", "Earth", 200, 0.3)
        lines = LINE.findall(output)
        self.assertEqual(len(lines), 2)
        for refusal, angle, available, climb in lines:
            self.assertEqual(refusal, "Thrust")
            self.assertEqual(angle, "-")
            self.assertNotEqual(available, "-", "the refusal names its time")
            self.assertNotEqual(climb, "-", "and the time the climb needed")
        self.assertEqual(output.count("stays above the 2.942 m/s² drive"), 2)
        self.assertEqual(output.count("of Jupiter's parking orbit"), 2)
        self.assertNotIn("break alone needs", output)

    def test_a_jupiter_departure_plots_at_one_g(self) -> None:
        """The powered climb's exit measurement: at 1 g the second departure
        model flies one finite burn through the sphere of influence and both the
        coast and full probes plot."""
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


if __name__ == "__main__":
    unittest.main()
