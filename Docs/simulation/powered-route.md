---
type: Design Document
title: The powered route and the sprint
description: The two comparison rows on a plotted crossing — the powered transfer at the default trip time and the sprint at the nav computer's minimum — their builders, the reused departure and capture chain, the measured numbers, and the limits of the first slice.
tags: [simulation, navigation, routes, brachistochrone, sprint, powered, planning]
status: accepted
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-29T08:30:00Z }
---

# The family

A plotted planet crossing offers two rows beside the shipped fastest and
cheapest plans, and neither is a new default. **Powered** is the brachistochrone
with a coast, built at the **trip time the plot already shows**. **Sprint** is
the powered family at the nav computer's **minimum**, which is the full-blast
zero-coast crossing `PlanFastest` searches. The plot still publishes the start
trip and selects Fastest, so a player who ignores the list sees the same plan,
cost, and camera as before
([the flight session](/technical/flight-session.md#the-route-list)).

The rows are a comparison, not a replacement. A route whose fastest plan already
works keeps its measured answer; the family exists to show what continuous
thrust at the plan's level would cost, and where the minimum-time end sits.

# The builders

`TripPlanner.PlanPowered(ship, target, durationSeconds)` is the **short-coast
seam** with its direction seed replaced by the line of sight to the target's
arrival position. The plan accelerates at the plan's level along that line,
coasts at the peak, flips once, and brakes. The seam solve still refines the
attitude, because the coast has to meet the capture chain; that refinement is
the first slice, not an optimal steering law. The builder returns its refusal
when the seam does not close, and refuses a station, which has no capture chain.

`TripPlanner.PlanSprint(ship, target)` is `PlanFastest`, the nav computer's
minimum. The plan's time is therefore an **output**, not a slider duration. On a
route where no full-blast candidate beats the coast floor — Gateway → Uranus at
0.3 g — `PlanFastest` returns that floor, and the floor is the sprint's plan, so
the row keeps its cruise coast.

`RouteKind.Powered` and `RouteKind.Sprint` carry the rows, and `RouteFamily`
carries the geometry. The family is part of the candidate's cache key beside the
coast branch and the second-burn sense, so a coast plan, a powered plan and a
sprint plan at the same duration never read each other. The sprint has no
duration key at all and writes no retime slot.

# The departure and the capture chain

The family reuses the profile's own ends. The departure is whichever model the
planner selected for the row — the short quintic break and ballistic escape, or
the [spiral departure](/simulation/spiral-departure.md) out of a giant's well —
and the arrival is the existing planetocentric approach, brake, and conic or
hybrid capture
([burn–coast–burn](/simulation/burn-coast-burn.md#the-profiles-arc-chain),
[full-field burns](/simulation/powered-leg-floor.md)). Only the heliocentric
middle changes: one accelerate burn, a coast, and one brake in place of the
Lambert coast.

That reuse is why the limits below are about the seam and the ends, not about
the capture.

# Measured at the epoch

JD 2461359.5, conic capture, in the plain .NET 10 Release harness unless a row
says **Editor**. The Editor's numbers are the ones that ship; the .NET harness
is the repeatable instrument.

| Case | Plan | Result |
|---|---|---|
| Jupiter → Earth, 0.3 g, **Powered** at the default **52.76016 d** | 8 arcs, peak 2.9420 m/s² | **933,417.0 m/s** |
| Jupiter → Earth, 0.3 g, **Sprint** | 7 arcs, no cruise coast | **24.67357 d / 2,872,478.5 m/s** |
| Gateway → Mars, 0.3 g, **Sprint** | against the **8.55319 d** start trip | **6.66965 d / 1,538,095.1 m/s** |
| Gateway → Uranus, 0.3 g, **Sprint** (Editor) | the coast floor, 8 arcs | **37.00540 d / 2,004.9 km/s**, 28.26 d cruise coast |
| Mars → Earth, 0.3 g, **Sprint** | 7 arcs | 6.58733 d / 1,547,751.5 m/s |
| Jupiter → Mars, 0.3 g, **Sprint** | 7 arcs | 62.11638 d / 452,153.4 m/s |

The Jupiter → Earth powered plan's arcs are a **122.7 min / 21.66 km/s**
spiral, a **34.50 d** escape, a **1.73 d / 440.45 km/s** accelerate burn, a
**14.55 d** coast, a **1.84 d / 466.98 km/s** brake, and the capture chain. The
sprint on the same route spends **39.0 km/s** in its spiral, **13.33 d** in the
escape conic, **1,384.8 km/s** accelerating, and **1,444.3 km/s** braking; the
burns meet at the flip, so there is no cruise coast.

# Five rows, and what a refusal does

The list is Fastest, Cheapest, Powered, Sprint, Next window — five rows at most.
The powered family is offered only on a feasible planet crossing, so a refused
route keeps three rows and a station offers neither comparison row.

* A **refused selection** does not publish. The row keeps its refusal so it stays
  readable, the failure text is recorded, and the selection returns to the row
  whose plan is still on screen — Fastest when no row holds it — with the route
  line unchanged.
* A **refused retime** keeps the published plan, records the failure, and caches
  nothing, so a later ask builds and reports it again.
* A **refused rebuild** — an arrival-style or burn-level change on the powered
  row — keeps the row and its previous plan; only the failure is recorded.
* A **feasible powered rebuild** keeps the coast window measured at the old level
  and style, so the slider's advertised range is **frozen at that window**.

The sprint publishes the window's `PlanFastest` at once and builds nothing. A
sprint selection disarms the prefetch, because every neighbour would be the same
minimum.

# Limits

* **A long powered coast refuses.** The short-coast seam does not build the
  planetocentric approach, so a coast that ends inside the target's handover
  ceiling is refused with `Approach`. Jupiter → Earth at 0.3 g and **200 d**
  would start the brake **285,440 km** from Earth, inside the **943,144 km**
  ceiling.
* **The 1 g seam refuses on Jupiter → Earth.** At 1 g the powered build refuses
  at every measured duration with the generic line-of-sight seam sentence and
  class `ShortWayGeometry`; the trace shows the burn-only seed missing its
  1 m/s chain gate, but the plan cannot carry that reason. Jupiter publishes at
  0.3 g.
* **The sprint is the nav minimum, not the ideal floor.** The table's separate
  Sprint column is the two-body zero-coast floor and ignores both wells; it is
  not a second shipped route.
* **The near-floor basin differs by runtime.** The table's Earth → Uranus at
  0.3 g is the .NET harness's **32.14971 d / 2,432 km/s**; the Editor certifies
  the coast floor at **37.00540 d / 2,004.9 km/s**. Both are certified full-field
  plans; the basin is a scatter, and the **Editor's number ships**
  ([the Unity 7 experiment](/technical/unity-7-coreclr.md)).
* **One level, one fixed direction.** The first slice accelerates along the
  line of sight and flips once. A steering law that turned earlier would spend
  less; that is future work.

# Evidence

The acceptance table — 56 ordered pairs at 0.3 g and 1 g, **112 rows** — is in
[Planning performance](/technical/planning-performance.md#the-powered-route-table-2026-11-29).
It measured **80 rows that plot today and 32 that refuse**, with **45
`coast wins`, 35 `keep today`, 25 `refused` and 7 `sprint only`**; the spiral +
coast cell is shipped on **31** rows and ideal on **49**. The decision is
[ADR-031](/decisions/adr-031-spiral-and-powered-route.md).
