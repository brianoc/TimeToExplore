# Handoff

**Active plan: spiral departure and the powered route (2026-11-28).** The plan
is [Spiral departure and the powered route](Docs/production/spiral-route-plan.md),
merged to `main` locally. Work runs on `work/spiral-route`, one phase per
commit.

## Done

- **Phase 0 — the comparison instrument (2026-11-29).** `tools/dotnet-bench.sh
  --powered` writes `build/powered-comparison.json` and `.md` with **112 rows**
  (56 ordered pairs × 0.3 g and 1 g); the first full run has **52 rows plotting
  today and 60 refused**. `--spiral-stop` prints the Phase 1 anchor. No
  production code changed. The artefact directory is gitignored.
- The plan, its front-loaded decisions, the index link and the log entry are on
  `main`.

## Decisions taken by default (the person was away)

- The spiral **replaces** the burn-to-ceiling climb on the `Thrust` refusal
  path; the three Jupiter 1 g cells are re-baselined on purpose.
- **No 1 g gate.** The spiral runs at the plan's level, 0.3 g included.
- The powered route is a **new "Powered" row at the default plan's trip time**,
  not a new default.
- The **"Sprint" row ships only if Phase 2 is green**; otherwise it is deferred
  with the reason recorded.
- **Geometry refusals are out of scope.** Report refused cells; do not claim
  them.
- The existing approach and **capture chain is reused** after the powered
  deceleration.

## Next

**Phase 1 — the spiral departure.** On a `Thrust` refusal, spiral prograde at
the plan's level until the split's `v∞²/2`, coast the departure-body conic to
the `1.02 × SOI` handover, then run the existing departure burn and coast.
Remove the 1 g gate and the burn-to-ceiling climb; keep `UseSpiralDeparture` as
the test seam. Re-baseline the three Jupiter cells and rewrite the Jupiter plot
test as a spiral anchor. Then Phase 2 (the powered row), Phase 3 (the sprint,
optional), Phase 4 (the table and the docs).

## Baselines before Phase 1

Measured on `main` at JD 2461359.5 with conic capture; these are the numbers
Phase 1 must move only where the plan says.

| Case | Before |
|---|---|
| Matrix, `tools/dotnet-bench.sh --matrix --runs 1` | **39 plots / 17 refusals** |
| Jupiter → Mercury, 1 g retry | 7.704265841748565 d / 3,432,977.7 m/s |
| Jupiter → Venus, 1 g retry | 45.52876395592466 d / 1,994,305.3 m/s |
| Jupiter → Earth, 1 g retry | 85.47083062771708 d / 1,978,828.8 m/s |
| Jupiter → Earth, 200 d at 1 g probe | 1,936,522.2 m/s |

## Phase 0 anchors measured

- Spiral stop at Jupiter, 1 g, v∞ = 16 km/s: **0.54 h / 19.06 km/s** to 93,304
  km. The plan's hand-worked value is 0.55 h / 19.1 km/s.
- `Jupiter → Earth`, 1 g: today 85.47 d / 1,978.8 km/s; ideal spiral + coast
  214.3 km/s; ideal sprint 6.57 d / 5,567 km/s.
- `Neptune → Venus`, 1 g: today 185.81 d / 981.5 km/s; ideal spiral + coast
  551.7 km/s; sprint 15.54 d / 13,168 km/s.
- `Venus → Uranus`, 1 g: today 692.36 d / 135.0 km/s; ideal spiral + coast
  93.6 km/s; sprint 12.37 d / 10,478 km/s.
- `Earth → Mars`, 0.3 g: sprint 5.99 d / 1,523 km/s.
- `Jupiter → Mars`, 0.3 g: today refuses `Thrust`; sprint 10.40 d / 2,642 km/s.

## Verify

- Fast gate: `PYTHON=$PWD/.venv/bin/python tools/check.sh --fast`
- Full comparison (~minutes): `tools/dotnet-bench.sh --powered`
- Skeleton only (quick): `tools/dotnet-bench.sh --powered --powered-plan false`
- Spiral anchor: `tools/dotnet-bench.sh --spiral-stop`
- Phase 1 gate: `PYTHON=… tools/check.sh --changed --deep`, plus
  `tools/dotnet-bench.sh --matrix --runs 1`.

## Traps

- The spiral stops on an **energy**, not a radius; the conic starts from that
  state. The 0.3 g stop is higher and slower.
- The 34 d SOI coast means the heliocentric leg starts at the exit, not the
  burn. Phase 1 keeps the existing departure date and measures the error.
- The powered report's ideal columns are **straight-line two-body**: no
  departure well, no capture. They are floors to compare against, not routes.
  A refused Today row has no spiral + coast time; a feasible Today faster than
  the sprint floor leaves the spiral + coast cell empty (`—*`) and the note
  names the floor.
- Only the three Jupiter cells the powered climb opened may move at 1 g; their
  published level may move to 0.3 g. Every matrix cell outside the Jupiter row
  must not move, and the Jupiter 0.3 g cells may flip.
- A fourth route row changes the panel height and the layout tests.
