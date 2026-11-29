---
type: Decision Record
title: "ADR-031: the spiral departure, the powered route, and the sprint"
description: "Replace the burn-to-ceiling powered climb with a prograde spiral on the Thrust refusal, remove the 1 g level gate and accept the 23-cell re-baseline, add Powered and Sprint as comparison rows, and accept the 112-row flight-time and delta-v table as the evidence. Supersedes ADR-030 in part."
tags: [decision, simulation, navigation, departure, spiral, brachistochrone, routes, performance]
status: accepted
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-29T08:30:00Z }
---

# Context

> **Superseded in part by [ADR-032](/decisions/adr-032-departure-choice.md).**
> Decisions 4 and 5's **Powered** and **Sprint rows** are gone: the route list is
> now the departure choice, **Ballistic / Spiral / Next window**, and no row
> selects `PlanPowered` or `PlanSprint`. The spiral, the no-gate decision, the
> 112-row table and both builders stand; the builders remain the measurement
> family.

Jupiter's conic parking orbit sits at **80,400 km** in **19.6 m/s²** of gravity
against a **9.7 m/s²** drive, so the ballistic quintic break can never cross
([ADR-030](/decisions/adr-030-powered-climb.md)). ADR-030 answered with one
finite burn to the `1.02 × SOI` ceiling, gated to a `Thrust` refusal, a drive
weaker than local gravity, and a **1 g level**. It plotted the Jupiter cells, but
it spent about **960 km/s** crossing the sphere of influence, and its level gate
left every 0.3 g attempt on the measured 1 g retry.

Two gaps remained. The climb was the only second departure model, and it was
expensive by construction. And the player had no comparison against the
burn–coast–burn profile: no powered transfer at the time on screen, and no
minimum-time row.

# Decision

1. **The spiral replaces the burn-to-ceiling climb on the `Thrust` refusal
   path.** The ship burns prograde at the plan's level until the specific energy
   relative to the departure body reaches the departure split's `v∞²/2`, then
   coasts a two-body conic to the `1.02 × SOI` handover. The stop is an energy,
   not a radius. Only the refusal path changes; a body the break can lift keeps
   the shipped departure. `UseSpiralDeparture` is the test seam that switches the
   second model off to measure the ballistic refusal. See [the spiral
   departure](/simulation/spiral-departure.md).

2. **There is no 1 g gate.** The spiral runs at the plan's level, 0.3 g
   included. The gate was scope, not physics: a prograde spiral escapes because
   `v²/r` lifts it, never because the drive out-thrusts gravity. At Jupiter the
   burn ends near 93,300 km where local gravity is still about **14.5 m/s²**,
   above the 9.7 m/s² drive.

3. **Accept the 23-cell re-baseline.** Removing the gate moves the 0.3 g attempts
   on the **Venus (5), Saturn (6), Uranus (5) and Neptune (7)** rows — 23 cells
   that used to refuse at 0.3 g and plot on the 1 g retry. Their 1 g plans stay
   unchanged; only the published 0.3 g cell moves, and not uniformly: the new
   floors span **3.50 d** (Venus → Earth) to **947.53 d** (Venus → Uranus).
   This contradicts the plan's clause that every cell outside the Jupiter row is
   unchanged. The no-gate decision wins; the conflict and the cells are recorded
   in [the table](/technical/planning-performance.md#the-powered-route-table-2026-11-29)
   and [the log](/log.md).

4. **Powered is a comparison row at the time on screen.** `PlanPowered` is the
   short-coast seam seeded on the line of sight to the target's arrival position:
   one accelerate burn, a coast, one flip, one brake, then the profile's existing
   departure and capture chain. It is built at the current default plan's trip
   time, not a duration of its own. It is not a new default.

5. **Sprint is the nav minimum.** `PlanSprint` is `PlanFastest`, the full-blast
   zero-coast crossing, so its time is an output and the row has no duration.
   The plot already solved that plan as the fastest row's floor, so selecting
   Sprint publishes it without a build. Where no full-blast candidate beats the
   coast floor — Gateway → Uranus at 0.3 g — the floor is the nav minimum and the
   row keeps its cruise coast. The row is not the ideal two-body sprint in the
   evidence table; that column is a floor, not a route.

6. **The 112-row table is the acceptance evidence.** Every ordered pair of the
   eight major planets, except self, at 0.3 g and 1 g, with today's
   `PlanFastest`, the shipped or ideal spiral + coast, the ideal sprint, and a
   conservative verdict. It is in [Planning
   performance](/technical/planning-performance.md#the-powered-route-table-2026-11-29).

7. **The measured limits stand.** A powered coast that ends inside the target's
   handover ceiling refuses `Approach` (Jupiter → Earth, 0.3 g, 200 d: the brake
   starts 285,440 km from Earth inside the 943,144 km ceiling). At 1 g the
   Jupiter → Earth powered build refuses with the generic line-of-sight seam
   class at every measured duration; Jupiter publishes at 0.3 g. A feasible
   powered rebuild keeps the coast window measured at the old level and style, so
   the slider's advertised range is frozen at that window.

# Alternatives considered

**Keep the powered climb beside the spiral.** Rejected: two second-departure
models for one refusal path doubles the departure surface for no player-visible
gain. The climb's arc, report row and tests were removed; its history stays in
[the powered climb](/simulation/powered-climb.md) and ADR-030.

**Keep the 1 g gate to protect the other rows.** Rejected: the gate was scope,
and the 23 moved cells are measured and deliberate. Keeping it would leave the
0.3 g rows on a 1 g plan the player did not ask for.

**One row with a variant switch instead of Powered and Sprint.** Rejected: one
row is one plan. A switch hides the comparison the person asked for, and the
sprint's time is an output rather than a duration the slider can hold.

**Use the parabolic burn-only crossing for the sprint.** Rejected: that is the
minimum-*energy* zero-coast crossing (Jupiter → Earth 179.40 d). The sprint is
the minimum-*time* one; the first attempt was corrected.

**Claim the ideal sprint floor as a shipped route.** Rejected: the floor ignores
both gravity wells and carries no capture. The table marks it `ideal` and does
not claim a plan.

**Fix the 25 short-way geometry refusals here.** Out of scope, as the plan
recorded. The table reports them; no code claims them.

# Consequences

**The spiral is cheaper and flies lower.** `Jupiter → Earth` at 200 d and 1 g
goes from the climb's **1,936,522.2 m/s** to **95,853.6 m/s** in nine arcs, with
a **1,966.2 s / 19.1 km/s** burn to about 93,300 km and a **34.06 d** conic
coast. At 0.3 g the same probe plots **104,125.6 m/s** with a **7,393.8 s
(2.05 h) / 21.8 km/s** burn.

**The Jupiter cells changed trade, not just level.** The three old 1 g cells now
publish at 0.3 g: Mercury **47.41733 d / 1,998,843.9 m/s**, Venus **24.46555 d /
2,819,626.0**, Earth **24.67357 d / 2,872,478.5**. Mercury is slower but
cheaper; Venus and Earth are faster and cost **0.8–0.9 Mm/s** more. Jupiter →
Mars flips to **62.11638 d / 452,153.4 m/s**.

**The matrix is 40 plots / 16 refusals.** It was 39 / 17 before Phase 1. The
default plot and selection do not move; the plot still publishes the start trip
and selects Fastest.

**The powered family's numbers.** `Jupiter → Earth` at 0.3 g and the default
**52.76016 d** is **933,417.0 m/s** in eight arcs; the same route's sprint is
**24.67357 d / 2,872,478.5 m/s** in seven arcs with no cruise coast. Gateway →
Mars at 0.3 g is **6.66965 d / 1,538,095.1 m/s** against the 8.55319 d start
trip. Gateway → Uranus at 0.3 g keeps the coast floor at **37.00540 d /
2,004.9 km/s** with a 28.26 d cruise coast (Editor).

**The table's verdicts are conservative.** 80 of 112 rows plot today and 32
refuse; **45 `coast wins`, 35 `keep today`, 25 `refused`, 7 `sprint only`**. The
spiral + coast cell is shipped on 31 rows and ideal on 49. A `coast wins` cell
is an ideal to investigate, not a route that flies.

**The runtime divergence remains a property.** The table's Earth → Uranus at
0.3 g is the .NET harness's **32.14971 d / 2,432 km/s**; the Editor certifies
the coast floor at **37.00540 d / 2,004.9 km/s**. Both are certified full-field
plans; the near-floor basin is a scatter. The Editor's number ships.

# Acceptance

`BurnCoastBurnTripPlannerTests` pins the spiral's energy stop and 200 d plot,
the re-baselined Jupiter cells, the ballistic refusal with the seam off, the
powered builder's 933,417.0 m/s plan and its two limits, and the sprint's nav
minimum, coast-floor fallback, station refusal and refused-route class. The
five-row session and HUD tests in this ADR were removed with the rows by
[ADR-032](/decisions/adr-032-departure-choice.md); the builders' plan-level tests
remain. `tools/test_dotnet_bench.py` pins the 112-row final table's eight
columns, the Earth → Mars ideal anchor, the Jupiter → Earth shipped anchor, and
the spiral stop. The acceptance run is
`tools/dotnet-bench.sh --powered` into `build/powered-comparison-final.json` and
`.md`; the matrix stays **40 plots / 16 refusals**.

The reasoning is in [the powered route](/simulation/powered-route.md) and [the
spiral departure](/simulation/spiral-departure.md). ADR-030 is superseded in
part by this decision.
