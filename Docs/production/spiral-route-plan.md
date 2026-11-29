---
type: Plan
title: "Spiral departure and the powered route"
description: A light phased plan to replace the burn-to-ceiling powered climb with a prograde spiral departure, add a brachistochrone-with-coast route, and finish with a table of flight times and delta-v against today's plans.
tags: [plan, planning, navigation, departure, spiral, brachistochrone, routes, performance]
status: done
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T23:30:00Z }
---

# Goal

Add two things the current profile cannot do:

1. A **prograde spiral departure** for a body whose gravity exceeds the drive.
   Burn along the velocity until the ship has the departure split's `v∞`, then
   coast a departure-body conic to the `1.02 × SOI` handover. This replaces the
   burn-to-ceiling powered climb, which spends ~960 km/s to cross Jupiter's
   0.32 AU sphere of influence.
2. A **brachistochrone-with-coast route** — the powered transfer: accelerate at
   the plan's level along the line of sight, coast at the peak, decelerate onto
   the target, then the existing capture. This is a new route row, not a new
   default.

The change is refusal-gated. No plan that works today moves, **apart from the
three Jupiter 1 g cells the powered climb opened** — Mercury 7.70427 d, Venus
45.52876 d, Earth 85.47083 d — which are re-baselined on purpose and recorded
before and after. That gating discipline comes from [the route-options
plan](/production/route-options-plan.md), which used it for the long-way
branch; the working agreement itself does not require it.

The plan ends with a **table of flight times and delta-v** for all 56 ordered
pairs at 0.3 g and 1 g, comparing today's plan, the spiral + coast, and the
sprint. The person asked for that table; it is the acceptance evidence.

# The evidence we start from

Measured in this session with `tools/dotnet-bench.sh`, plain .NET 10, JD
2461359.5. The spiral and sprint columns are two-body, straight-line ideals;
Phase 0 replaces them with a real instrument.

| Case | Today (Δv; time in Case) | Spiral + coast | Sprint (minimum time) |
|---|---|---|---|
| Jupiter → Earth, 85.5 d, 1 g | 1,979 km/s | ~214 km/s at 85.5 d | 6.6 d / 5,567 km/s |
| Jupiter → Mars, 71 d, 1 g | 1,973 km/s | ~190 km/s at 71 d | 10.4 d / 2,642 km/s |
| Neptune → Venus, 185.8 d, 1 g | 981 km/s | ~552 km/s at 185.8 d | 15.5 d / 13,168 km/s |
| Venus → Uranus, 692.4 d, 1 g | 135 km/s | ~94 km/s at 692 d | 12.4 d / 10,477 km/s |
| Earth → Mars, 6.67 d, 0.3 g | 1,538 km/s | — | 5.99 d / 1,522 km/s |
| Earth → Venus, 3.93 d, 0.3 g | 842 km/s | — | 3.00 d / 763 km/s |
| Earth → Uranus, 37.0 d, 0.3 g | 2,005 km/s | — | 22.4 d / 5,700 km/s |

"Today" is a fixed-duration probe at the listed time, not the matrix's
`PlanFastest` cell. Where the matrix refuses, the probe is the nearest
measurable plan; Jupiter → Mars's matrix cell refuses today on trip time, while
the 71 d probe plots.

The pattern: the inner routes are close to the sprint's floor — Earth → Mars is
11% above it, Earth → Venus 31% — so the sprint is a small gain there; Earth →
Uranus, at 65%, is the outlier. The outer routes are 6.8–56× slower than the
floor and their delta-v is dominated by the departure well. The spiral + coast
is cheaper at the same time on every outer route measured.

The spiral's numbers at Jupiter, 1 g, from the 80,400 km parking orbit:

* Escape energy (v∞ = 0): 0.48 h of thrust, 16.7 km/s.
* v∞ = 16 km/s: 0.55 h, 19.1 km/s, at ~93,600 km.
* Local gravity at that stop is 14.5 m/s², still above the 9.7 m/s² drive. The
  spiral escapes because `v²/r` does the lifting; it never out-thrusts gravity.
* At 0.3 g the same stop is 2.05 h and 21.8 km/s. The 1 g gate on the powered
  climb is scope, not physics.

# Decisions (front-loaded)

These are the defaults. The caretaker asks them once at the start and proceeds
with the default if the person is not there.

| Question | Default | Why |
|---|---|---|
| Does the spiral replace the burn-to-ceiling climb, or sit beside it? | **Replace it on the `Thrust` refusal path.** The three Jupiter 1 g cells are re-baselined and the table records before/after. | Keeping both doubles the departure models for no player-visible gain. |
| What level does the new family run at? | **The plan's level, 0.3 g included.** No 1 g gate. | The spiral is physical at any positive thrust; the gate was a scope choice. |
| New row or new default? | **A new "Powered" row.** The default plot and selection do not move. | The person agreed it is not a direct replacement. |
| Which trip time does the Powered row build? | **The current default plan's trip time.** | The row is a comparison at the time the player already sees; it does not invent a new duration. |
| What shape is the sprint? | **A second row, "Sprint", at the minimum time.** Five rows maximum: Fastest, Cheapest, Powered, Sprint, Next window. | One row is one plan; a variant switch hides the comparison. |
| How much of the sprint? | **Coast version first (Phase 2); the minimum-time sprint only if Phase 3 is green.** | The coast version is the cheaper win; the sprint is the optional fast end. |
| Geometry refusals? | **Out of scope.** The table reports any refused cell the powered family would plot, but no code claims it. | The person deferred them. |
| Arrival? | **Reuse the existing approach and capture chain.** The powered deceleration ends at the target's handover. | The capture is not the problem this plan solves. |

# Phases

## Phase 0 — the comparison instrument

**Goal:** replace the hand-worked numbers with a repeatable table before any
production code changes.

* Add a `--powered` compare mode to `tools/dotnet-bench` (or a small Python
  tool beside it) that, for every ordered pair and both levels, prints:
  today's plan (time, Δv, level, verdict), the ideal spiral + coast at today's
  time, and the ideal sprint (minimum time, Δv).
* Write `build/powered-comparison.json` and `.md` (now
  `build/powered-comparison-final.json` and `.md`).
* No production code, no plan moves.

**Tests:** pin the hand-worked anchors — Jupiter → Earth, 200 d at 1 g today is
1,936,522.2 m/s; the spiral stop is 0.55 h / 19.1 km/s at v∞ = 16; the sprint
at 0.3 g over 3.97 AU is ~10.4 d / 2,642 km/s. A test that the tool writes 112
rows (56 pairs × 2 levels).

**Gate:** `tools/check.sh --fast`.

**Exit:** the table has 112 rows (56 pairs × 2 levels) and reproduces the
anchors within the ideal model.

## Phase 1 — the spiral departure

**Goal:** make the `Thrust` refusal fly without the burn-to-ceiling climb.

* On a `Thrust` refusal, spiral prograde at the plan's level until the specific
  energy reaches the split's `v∞²/2`, then coast a departure-body conic from
  that state to the `1.02 × SOI` handover, then run the existing departure
  burn and coast.
* Remove the 1 g gate; the spiral runs at 0.3 g.
* Keep the ballistic path untouched. Only the refusal path changes.
* Remove the burn-to-ceiling climb; rename the switch to `UseSpiralDeparture`
  and keep it as the test seam so the ballistic refusal stays pinned. The
  spiral is the only second departure model. Rewrite the Jupiter plot test as
  a spiral anchor; delete the tests that only pin the old climb's arc and
  ceiling.
* Record the three Jupiter cells the powered climb opened at 1 g — their
  before/after and the level they publish at, which may move to 0.3 g — in the
  handoff and the comparison table.

**Tests:** the spiral's energy stop; `Jupiter → Earth` 200 d at 1 g plots with a
departure Δv under 100 km/s; the same route at 0.3 g plots; the three Jupiter
cells' new numbers; a test that a non-Jupiter cell's 1 g plan does not move.

**Gate:** `tools/check.sh --changed --deep` plus the matrix.

**Exit:** the three Jupiter cells the powered climb opened are re-baselined and
cheaper, and their published level may move to 0.3 g; the 0.3 g Jupiter cells
plot where the conic geometry allows; every matrix cell outside the Jupiter row
is unchanged, and the plot count may rise as those cells flip.

**Outcome (2026-11-29):** Phase 1 shipped the no-1 g-gate decision, so the
**23 non-Jupiter cells** (Venus 5, Saturn 6, Uranus 5, Neptune 7) that used to
refuse at 0.3 g and plot on the 1 g retry were re-baselined at 0.3 g; their 1 g
plans are unchanged. The plan's "no 1 g gate" and "every cell outside the
Jupiter row is unchanged" cannot both hold, and the no-gate decision wins. The
conflict and the measured cells are recorded in [the log](/log.md) and the
handoff. Jupiter → Saturn and Uranus also moved from short-way geometry to a
trip-time refusal.

**Trap:** the spiral stops on an energy, not a radius. The conic starts from
that state. The 0.3 g stop is higher and slower.

## Phase 2 — the powered route

**Goal:** add the brachistochrone-with-coast as a route row.

* `TripPlanner.PlanPowered` at **the current default plan's trip time**:
  accelerate at the plan's level along the line of sight to the lead point,
  coast, decelerate, then the existing capture. The first slice uses a fixed
  inertial direction and one flip; the steering law can come later.
* `RouteKind.Powered`; `TripPlanner.RouteOptions` adds the row when feasible;
  `FlightSession` builds it on selection; the HUD shows a fourth row with time
  and Δv.
* The default plot and selection do not move.

**Tests:** the builder's geometry on a known pair; the row appears for
Jupiter → Earth; the default is unchanged; selecting the row builds and
publishes; the panel layout still fits four rows.

**Gate:** `tools/check.sh --changed`.

**Exit:** the powered row shows the coast numbers on Jupiter → Earth, the
default plot is byte-identical, and the tests pass.

**Trap:** the route list is three rows today. A fourth row changes the panel
height and the layout tests; grow the panel, do not overlap the footer.

**Outcome (2026-11-29):** Phase 2 shipped the **Powered** row at the current
default plan's trip time. `TripPlanner.PlanPowered` is the short-coast seam with
a line-of-sight direction seed, so it reuses the departure climb and the conic
capture; `RouteKind.Powered` and `RouteFamily` carry the row, and the family is
part of the candidate's cache geometry. Measured at the epoch, Jupiter → Earth at
0.3 g and **52.76016 d** (the trip time a plot opens at) is **933,417.0 m/s** in
eight arcs; Gateway → Mars at the default **8.55319 d** is **722,616.4 m/s** on
both the coast and powered rows. The plot and selection did not move: the matrix
stays **40 plots / 16 refusals**, and the plot still publishes the start trip and
selects Fastest. Two limits are measured and tested at the epoch: a 200 d build
at 0.3 g refuses `Approach` because the short-coast seam has no planetocentric
approach (the brake would start 285,440 km from Earth, inside the 943,144 km
ceiling), and a 200 d build at 1 g refuses with the generic line-of-sight seam
sentence (`ShortWayGeometry`); the trace's cause is the burn-only seed missing
the chain gate, which the plan cannot carry. A refused selection returns to the
row whose plan is still on screen (Fastest when no row holds it) with the preview
unchanged; a refused retime keeps the published plan and caches nothing; a
refused rebuild keeps the row and its previous plan. A feasible powered rebuild
keeps the coast window measured at the old level and style, so the slider's
advertised range is frozen at that window.

## Phase 3 — the sprint (optional)

**Goal:** the minimum-time end of the powered family.

* `PlanPowered` at the minimum time, as a **second row, "Sprint"**, beside
  "Powered". Five rows maximum: Fastest, Cheapest, Powered, Sprint, Next
  window.
* Only if Phase 2 is green. If it is not, defer and record the reason in the
  handoff.

**Tests:** the sprint's time and Δv on the anchors; the default still does not
move; the five-row layout.

**Gate:** `tools/check.sh --changed`.

**Exit:** the sprint numbers are in the table and the row is selectable.

**Outcome (2026-11-29):** Phase 3 shipped the **Sprint** row as the nav
computer's **minimum**, not the parabolic crossing: `TripPlanner.PlanSprint` is
`PlanFastest`, the full-blast zero-coast crossing, so the plan's time is an
output and the row has no duration. The plot already solves that plan as the
fastest row's floor, so selecting Sprint publishes it at once with no build,
while the Fastest row still publishes the start trip. Measured at the epoch,
Jupiter → Earth at 0.3 g is **24.67357 d / 2,872,478.5 m/s** in seven arcs with
no cruise coast, Gateway → Mars at 0.3 g is **6.66965 d / 1,538,095 m/s**
against the 8.55319 d start trip, and Gateway → Uranus at 0.3 g is the coast
floor, **37.00540 d / 2,004.9 km/s** in eight arcs with a 28.26 d cruise coast. The
row is offered where the fastest plan is feasible on a heliocentric crossing: a
station is refused by the sprint itself, and a refused geometry carries the
fastest plan's class, so the row never appears there. The default plot
and selection did not move: the matrix stays **40 plots / 16 refusals**, and the
plot still publishes the start trip and selects Fastest. The ideal two-body
sprint column stays the separate zero-coast floor, not the production route. A
first attempt used the parabolic `PlanBurnOnly` (Jupiter → Earth 179.40 d); that
is the minimum-*energy* crossing, and the row was corrected to the minimum-time
one the plan asks for.

## Phase 4 — the table and the docs

**Goal:** the acceptance evidence the person asked for.

* Run the Phase 0 instrument across all 56 pairs at 0.3 g and 1 g — **112 rows**
  — and write the table to `Docs/technical/planning-performance.md` and the
  chat:

  | Route | Level | Today (d / km/s) | Spiral + coast (d / km/s) | Sprint (d / km/s) | Source | Refusal | Verdict |
  |---|---|---|---|---|---|---|---|

  **Source** describes the Spiral + coast column: `shipped` when the cell comes
  from the production builder, `ideal` when it is the two-body floor. **Today**
  is `—` when the plan refuses, with the class in **Refusal**. **Verdict** is
  one of `keep today`, `coast wins`, `sprint only`, `refused`.
  The sprint column is ideal unless Phase 3 shipped; the table says which.
  Refused cells carry their class; cells the powered family would plot are
  marked, not claimed.
* Add the concepts: `Docs/simulation/spiral-departure.md` and
  `Docs/simulation/powered-route.md`; update `powered-climb.md` (superseded on
  the refusal path), `burn-coast-burn.md`, `technical/flight-session.md`,
  `technical/testing.md`, `Docs/index.md` and `Docs/log.md`.
* Add `Docs/decisions/adr-031-spiral-and-powered-route.md` (next free number)
  and mark [ADR-030](/decisions/adr-030-powered-climb.md) superseded in part by
  ADR-031.
* Clear `HANDOFF.md` to the no-active-handoff stub.

**Gate:** `tools/check.sh --fast`, the matrix, and a review of the table.

**Exit:** the table is in the docs and in the chat, the docs are consistent, and
the handoff is cleared.

**Outcome (2026-11-29):** Phase 4 shipped the **112-row acceptance table** in
[the powered-route table](/technical/planning-performance.md#the-powered-route-table-2026-11-29),
written by the extended `tools/dotnet-bench.sh --powered` to
`build/powered-comparison-final.json` and `.md`. The columns are Route, Level,
Today, Spiral + coast, Sprint, Source, Refusal and Verdict; Today is
`PlanFastest` at the row's level, Spiral + coast is Today's own plan when it
already flies a `FlightPhase.Climb` arc (`shipped`) and the ideal
bang-coast-bang otherwise (`ideal`), and Sprint is the ideal zero-coast floor.
Of the 112 rows, **80 plot today and 32 refuse**; the verdicts are **45
`coast wins`, 35 `keep today`, 25 `refused` and 7 `sprint only`**, and the
spiral + coast cell is **shipped on 31** rows and **ideal on 49**. The inner
routes sit near the sprint floor (Gateway → Mars **6.67 d** against **5.99 d**,
11% above; Gateway → Venus **3.93** against **3.01**, 31% above), while the
outer routes are dominated by the departure well (Venus → Uranus **947.53 d**
against **22.58 d**, 42× slower). The refused cells are **25
`ShortWayGeometry`** and **7 `TimeBudget`** (the latter marked `sprint only`);
no row refuses `Thrust` or `Approach` at the nav minimum. The **23-cell
conflict** Phase 1 recorded is visible as the shipped 0.3 g rows: the no-1 g-gate
decision re-baselined Venus 5, Saturn 6, Uranus 5 and Neptune 7, and the plan's
"no gate" and "every cell outside Jupiter unchanged" clauses cannot both hold;
the no-gate decision wins. Added [the powered route](/simulation/powered-route.md)
and [ADR-031](/decisions/adr-031-spiral-and-powered-route.md), marked ADR-030
superseded in part, updated the index, log, powered-climb, burn–coast–burn,
flight-session and testing concepts, and cleared the handoff. The matrix stayed
**40 plots / 16 refusals**.

# How the caretaker runs it

* One sub-agent per phase, in order. Each phase is one commit containing its
  code, tests, concept updates, `Docs/log.md` entry and handoff update.
* Every commit goes to a fresh-context reviewer before it exists; the commit
  carries a `Review:` line. The caretaker checks the line before the next step.
* Ask the front-loaded questions once at the start. If there is no answer, use
  the defaults and say so in the handoff.
* Stop after two failures on the same step, leaving the command and the failure
  in the handoff.
* Stop for a design decision this plan does not settle.
* Phase 4 is the only step that clears the handoff.

# Out of scope

* The 17 geometry refusals. The powered family may plot some of them; report
  it, do not claim it.
* An optimal steering law. The first slice is fixed direction, one flip.
* A fuel or propellant limit. The current model has none; the table reports
  Δv, not affordability.
* Changing the default plot or the existing fastest/cheapest rows.
