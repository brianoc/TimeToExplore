# Handoff

**Active plan: spiral departure and the powered route (2026-11-28).** The plan
is [Spiral departure and the powered route](Docs/production/spiral-route-plan.md),
merged to `main` locally. Work runs on `work/spiral-route`, one phase per
commit.

## Done

- **Phase 0 — the comparison instrument (2026-11-29).** `tools/dotnet-bench.sh
  --powered` writes `build/powered-comparison.json` and `.md` with **112 rows**
  (56 ordered pairs × 0.3 g and 1 g), plus `--spiral-stop` for the Phase 1
  anchor. No production code changed. The artefact directory is gitignored.
- **Phase 1 — the spiral departure (2026-11-29).** On a `Thrust` refusal the
  planner burns prograde at the plan's level until the specific energy reaches
  the split's `v∞²/2`, then coasts a two-body conic to the `1.02 × SOI`
  handover. `UseSpiralDeparture` is the test seam. Concept: [The spiral
  departure](Docs/simulation/spiral-departure.md).
- **Phase 2 — the powered route (2026-11-29).** A plotted planet crossing now
  offers a fourth row, **Powered**, built on selection at the current default
  plan's trip time. `TripPlanner.PlanPowered` is the short-coast seam with a
  line-of-sight direction seed: one accelerate burn, one coast, one brake, then
  the existing capture. `RouteKind.Powered` and `RouteFamily` carry the row,
  and the family is part of the candidate's cache geometry. The default plot
  and selection do not move. Concepts: [The flight
  session](Docs/technical/flight-session.md#the-route-list) and [the powered
  route](Docs/simulation/burn-coast-burn.md#the-powered-route-2026-11-29).

## Next

**Phase 3 — the sprint (optional).** `PlanPowered` at the minimum time as a
second row, **Sprint**, beside Powered: five rows maximum, Fastest, Cheapest,
Powered, Sprint, Next window. Phase 2 is green, so the sprint is unblocked.
Then Phase 4 (the 112-row table, `Docs/simulation/powered-route.md`, `ADR-031`,
and clearing this handoff).

**Carry these Phase 2 limits into Phase 3 and the person's decision:**

- A **long powered coast refuses**: the short-coast seam does not build the
  planetocentric approach, so a coast that ends inside the target's handover
  ceiling is refused with `Approach`. `Jupiter → Earth` at 0.3 g and 200 d puts
  the brake's start 285,440 km from Earth, inside the 943,144 km ceiling.
- At **1 g** the `Jupiter → Earth` build refuses at every measured duration. The
  plan reports the generic line-of-sight seam sentence (`powered route: … no
  seam`, class `ShortWayGeometry`); the trace's cause is the burn-only seed
  missing its 1 m/s chain gate, and the plan cannot carry it. Jupiter's
  published level is 0.3 g.
- At a fixed total the refined seam can land on the coast profile's own
  trajectory: Gateway → Mars 0.3 g is **723,079.7 m/s on both rows at 8.55 d**,
  and **722,616.4 m/s on both at the plot's default 8.55319 d**. The row is a
  comparison at the time on screen, not a new time; the sprint is where the
  family is meant to differ.
- **A refused powered selection does not publish.** It keeps the refusal on its
  row, records the failure text, returns the selection to the row whose plan is
  still on screen (Fastest when no row holds it), and leaves the preview and the
  route line unchanged. A **refused powered retime** keeps the previous plan too,
  records the failure, and caches nothing; a **refused rebuild** keeps the
  powered row and its previous plan. A retime refusal is gated in the worker, so
  a row selected while it builds cannot make it publishable. A **feasible**
  rebuild keeps the coast window measured at the old level and style, so the
  slider's advertised range is frozen at that window.

## Phase 2 measurements

| Case | Value |
|---|---|
| Matrix, `tools/dotnet-bench.sh --matrix --runs 1` | **40 plots / 16 refusals** (unchanged from Phase 1) |
| Jupiter → Earth, powered, 0.3 g, 52.76016 d | **933,417.0 m/s**, 8 arcs, peak 2.9420 m/s² |
| The same plan's arcs | spiral 122.7 min / 21.664 km/s · escape 34.4985 d · accelerate 1.7328 d / 440.450 km/s · coast 14.5488 d · brake 1.8371 d / 466.978 km/s · capture 0.0577 d / 4.284 km/s |
| Gateway → Mars, default plot (Fastest row) | **8.55319 d / 722.6 km/s**, window minimum 6.66965 d |
| Gateway → Mars, powered at the default time | **8.55319 d / 722,616.4 m/s**, the same as the coast plan's own seam at that time |
| Jupiter → Earth, powered, 0.3 g, 200 d | refused `Approach`, brake starts 285,440 km out |
| Jupiter → Earth, powered, 1 g | refused `ShortWayGeometry` with the generic seam sentence (the trace shows the seed missing its gate) |

The builder anchors are
`BurnCoastBurnTripPlannerTests.APoweredJupiterEarthBuildPlotsTheAccelerateCoastDecelerate`,
`APoweredBuildAtTwoHundredDaysRefusesTheCoastInsideTheCeiling` and
`APoweredJupiterEarthBuildAtOneGRefusesWithoutASeam`. The row and selection
anchors are the new tests in `FlightSessionTests` (including
`ARefusedPoweredBuildReturnsToTheRowThePlayerCameFrom`,
`APoweredRetimeThatRefusesKeepsThePublishedPlanAndCachesNothing`,
`ARefusedPoweredRebuildKeepsTheRowAndItsPreviousPlan` and
`APoweredRetimeRefusalDoesNotPublishOverANewSelection`), `TripPlannerTests` and
`SolarSystemHudTests`; `RouteListCaptureTests` asserts four rows.

## Verify

- Phase 2 gate: `PYTHON=$PWD/.venv/bin/python tools/check.sh --changed` — every
  selected category and the PlayMode suite passed with 0 failed and 0 skipped.
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1`
- One fixture: `tools/check.sh --tests deep --filter FlightSessionTests`

## Traps

- **The route family is part of the cache key.** `RouteGeometry` carries
  `RouteFamily` beside the coast branch and the second-burn sense, so a coast
  plan and a powered plan at the same duration never read each other. Powered
  retime, prefetch and rebuild call `PlanPowered` directly (no pin, no window).
- **The default plot and selection did not move.** `Plot` still publishes the
  start trip and selects `Fastest`; `RouteOptions` adds Powered only on a
  feasible planet crossing, after Cheapest and before Next window. The matrix
  staying at 40 / 16 is the proof.
- **Four rows are the panel's new maximum.** `MaxRouteRows = 4`; the panel grows
  by the list's height, and the PlayMode capture test asserts four rows for
  Mars. A refused route (Saturn) has three and Next window is index 2.
- **The direction seed only changes the seam's start.** Existing
  `BuildShortCoast` callers pass `seedDirection: null` and keep the burn-only
  ray, so their plans are unchanged. A refused powered build must not replace
  the preview: `TryApplyCompletedPreview` returns false for it.
- **Only feasible powered plans reach the cache from a row build**, and the
  selection checks `cached.IsFeasible`, so a refusal cannot be republished as a
  route by a second click.
