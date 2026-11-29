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
- **Phase 2 — the powered route (2026-11-29).** A plotted planet crossing
  offers a fourth row, **Powered**, built on selection at the current default
  plan's trip time. `TripPlanner.PlanPowered` is the short-coast seam with a
  line-of-sight direction seed: one accelerate burn, one coast, one brake, then
  the existing capture. `RouteKind.Powered` and `RouteFamily` carry the row,
  and the family is part of the candidate's cache geometry. The default plot
  and selection do not move. Concepts: [The flight
  session](Docs/technical/flight-session.md#the-route-list) and [the powered
  route](Docs/simulation/burn-coast-burn.md#the-powered-route-2026-11-29).
- **Phase 3 — the sprint (2026-11-29).** A fifth row, **Sprint**, sits directly
  below Powered: the powered family at the nav computer's **minimum** time,
  which is the full-blast zero-coast crossing the plot already solved as the
  fastest row's floor. `TripPlanner.PlanSprint` is `PlanFastest`, so the plan's
  time is an output. `SelectSprintRoute` publishes the window's `PlanFastest`
  at once with no build; the retime and rebuild paths call
  `PlanSprint`. The row carries no duration and writes no retime slot, and a
  sprint selection disarms the prefetch. A station is refused with its own
  capture-chain sentence; a refused route refuses the sprint with the fastest
  plan's class, so the row is never offered there. Concepts: [The flight
  session](Docs/technical/flight-session.md#the-route-list) and [the
  sprint](Docs/simulation/burn-coast-burn.md#the-sprint-2026-11-29).

## Next

**Phase 4 — the table and the docs.** Run the Phase 0 instrument across all 56
pairs at 0.3 g and 1 g — the 112 rows — with the sprint column now saying
`shipped` where `PlanSprint` plots, write the table to
`Docs/technical/planning-performance.md` and the chat, add
`Docs/simulation/powered-route.md`, add
`Docs/decisions/adr-031-spiral-and-powered-route.md`, mark ADR-030 superseded
in part, and clear this handoff.

**Carry these limits into Phase 4:**

- A **long powered coast refuses**: the short-coast seam does not build the
  planetocentric approach, so a coast that ends inside the target's handover
  ceiling is refused with `Approach`. `Jupiter → Earth` at 0.3 g and 200 d puts
  the brake's start 285,440 km from Earth, inside the 943,144 km ceiling.
- At **1 g** the `Jupiter → Earth` powered build refuses at every measured
  duration, with the generic line-of-sight seam sentence (`ShortWayGeometry`).
  Jupiter's published level is 0.3 g.
- **The sprint row is offered where the fastest plan is feasible on a
  heliocentric crossing.** A station is refused by the sprint itself, and a
  refused geometry (Gateway → Saturn at 0.3 g, `ShortWayGeometry` at 47.6°)
  carries the fastest plan's class and reason, so the row never appears there.
  The builder refuses exactly where `PlanFastest` refuses — except at a station,
  where `PlanFastest` returns the feasible coast floor and the sprint refuses
  because there is no capture chain to brake onto.
- **A refused powered selection does not publish.** It keeps the refusal on its
  row, records the failure text, returns the selection to the row whose plan is
  still on screen (Fastest when no row holds it), and leaves the preview
  unchanged. A **refused retime** keeps the previous plan and caches nothing; a
  **refused rebuild** keeps the row and its previous plan.

## Phase 3 measurements

| Case | Value |
|---|---|
| Matrix, `tools/dotnet-bench.sh --matrix --runs 1` | **40 plots / 16 refusals** (unchanged) |
| Jupiter → Earth, sprint, 0.3 g | **24.67357 d / 2,872,478.5 m/s**, 7 arcs, peak 2.9420 m/s², no cruise coast |
| The same plan's arcs | spiral 0.1534 d / 38.999 km/s · escape 13.3322 d · accelerate 5.4481 d / 1,384.837 km/s · brake 5.6822 d / 1,444.337 km/s · capture 0.0577 d |
| Gateway → Mars, sprint, 0.3 g | **6.66965 d / 1,538,095.1 m/s**, 7 arcs, no cruise coast |
| Gateway → Mars, fastest row's start trip | 8.55319 d — the row the sprint is compared against |
| Gateway → Uranus, sprint, 0.3 g | **37.00540 d / 2,004.9 m/s**, 8 arcs — the coast floor, with a 28.26 d cruise coast |
| Mars → Earth, sprint, 0.3 g | 6.58733 d / 1,547,751.5 m/s |
| Jupiter → Mars, sprint, 0.3 g | 62.11638 d / 452,153.4 m/s |
| Gateway → Saturn, sprint, 0.3 g | refused `ShortWayGeometry`; the row is not offered |

The builder anchors are
`BurnCoastBurnTripPlannerTests.ASprintJupiterEarthIsTheNavMinimum`,
`ASprintKeepsTheCoastFloorWhereThatIsTheNavMinimum`,
`ASprintToAStationRefusesWithoutACaptureChain` and
`ASprintRefusesExactlyWhereTheFastestPlanDoes`. The row and selection anchors
are
`FlightSessionTests.SelectingTheSprintRoutePublishesTheWindowMinimumWithoutABuild`,
`ASprintRetimeIgnoresTheDurationAndKeepsTheMinimum`,
`ASprintRetimeThroughTheWorkerPublishesTheNavMinimum`, plus the updated
`TheDefaultRouteIsThePlottedFastest` and `TheNextWindowRouteIsShownAndNeverSelected`,
`TripPlannerTests`, `SolarSystemHudTests`
(`ClickingSprintPublishesTheNavMinimum`) and `RouteListCaptureTests`, which
asserts five rows.

## Verify

- Phase 3 gate: `PYTHON=$PWD/.venv/bin/python tools/check.sh --changed` — every
  selected category and the PlayMode suite passed with 0 failed and 0 skipped.
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1` — 40 plots / 16 refusals.
- One fixture: `tools/check.sh --tests deep --filter FlightSessionTests`

## Traps

- **The sprint is `PlanFastest`, not `PlanBurnOnly`.** The parabolic burn-only
  crossing is the minimum-*energy* zero-coast plan (Jupiter → Earth 179.4 d);
  the sprint is the minimum-*time* one. Do not "fix" it back to the parabolic
  builder.
- **The route family is part of the cache key.** `RouteGeometry` carries
  `RouteFamily` beside the coast branch and the second-burn sense, so a coast, a
  powered and a sprint plan never read each other. Powered retime, prefetch and
  rebuild call `PlanPowered`; sprint calls `PlanSprint`, which ignores the
  duration.
- **The sprint has no duration slot.** Do not cache it in `_retimedPlans`: every
  entry there is keyed by a requested flight time, and the sprint's time is an
  output. A sprint selection also disarms the prefetch; re-arming it would queue
  the same plan a dozen times.
- **The default plot and selection did not move.** `Plot` still publishes the
  start trip and selects `Fastest`; `RouteOptions` adds Powered and Sprint only
  on a feasible planet crossing, after Cheapest and before Next window. The
  matrix staying at 40 / 16 is the proof.
- **Five rows are the panel's new maximum.** `MaxRouteRows = 5`; the panel grows
  by the list's height. A refused route (Saturn) keeps three rows and Next
  window at index 2; a feasible crossing puts Next window at index 4.
- **The sprint publishes without a build.** The window's `PlanFastest` is
  already in hand, so `SelectSprintRoute` sets it as the preview directly; a
  `RouteBuilds` increment on a sprint selection would mean the fast path was
  lost.
- **The Editor and the .NET harness disagree on Uranus's near-floor basin.**
  The EditMode fixture certifies the coast floor at **37.00540 d**; the .NET
  harness finds **32.14971 d** ([the Unity 7
  experiment](Docs/technical/unity-7-coreclr.md)). The sprint test pins the
  Editor's value; Phase 4's table must name which instrument measured it.
