---
type: Decision Record
title: "ADR-030: the powered climb for a giant-planet departure"
description: "Jupiter's conic parking orbit sits in twice the 1 g drive's gravity, so the ballistic break can never cross. A second departure model — one prograde finite burn through the sphere of influence — plots it, gated on an honest thrust refusal, a drive weaker than the local gravity, and a 1 g level. No other plot moves. Superseded in part on 2026-11-29: the spiral replaced it and the 1 g gate is gone."
tags: [decision, simulation, navigation, departure, trajectory, propulsion, giant-planets]
status: superseded in part by ADR-031
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T12:00:00Z }
---

> **Superseded in part by [ADR-031](/decisions/adr-031-spiral-and-powered-route.md)
> (2026-11-29).** The [spiral
> departure](/simulation/spiral-departure.md) replaced the powered climb on the
> `Thrust` refusal path, and the 1 g gate is gone. This decision stays as the
> record of what was chosen then; the climb itself no longer flies.

# Context

Every go-to plan leaves a planet with a **short quintic break** and a
**ballistic escape conic** out to the handover ceiling
([ADR-019](/decisions/adr-019-station-calls-and-departure.md),
[ADR-022](/decisions/adr-022-departure-split.md)). The break is a three-second
to half-hour burn at the commanded level; the free climb does the rest.

At Jupiter it never crosses. The conic parking orbit is at **80,400 km**, where
the body's gravity is **19.6 m/s²**; the 1 g drive commands **9.7 m/s²**. The
quintic's peak cannot fall below the gravity it must cancel, so the break solve
walks to its cap and returns no crossing. Phase 4 measured this and stopped at
its exit: the honest refusal is now a `CoastRefusal.Thrust` with the break
bounded to half the parking period, not a `Climb` with the whole trip. The
diagnosis proved the split grid is not the lever: the base 16 km/s already fits
the 200 d escape conic in about 34 d, and a larger excess raises the break's
speed change and its peak
([Planning performance](/technical/planning-performance.md#the-jupiter-departure-diagnosed-and-the-grid-is-not-the-lever-2026-11-28)).

The route-options plan anticipated this moment. Its Phase 4 exit allowed either
a plotting Jupiter departure or a recorded decision that a powered climb is
required. The decision is now made: **build the powered climb**.

# Decision

1. **A second departure model runs beside the ballistic one.** A body whose
   local gravity at the ship's parking radius exceeds the drive gets one
   **finite burn**, prograde along the instantaneous velocity, integrated
   through the summed field, from the parking state to the departure handover
   ceiling (`1.02 × SOI`). That one arc replaces the quintic break and the
   escape conic. Its end state is the departure burn's start state, so the rest
   of the profile — the pinned departure burn, the Lambert coast, the approach,
   the brake, and the capture chain — is unchanged.

2. **The duration is the radius crossing.** The burn's only unknown is how long
   it runs. The seed is the kinematic two-phase estimate (thrust to escape,
   then accelerate out); the correction reads the end state's outward speed.
   The crossing is a band, so the solve accepts the first crossing inside 0.2%
   of the ceiling and never short of it.

3. **The selection is refusal-gated and measured.** The powered climb is tried
   only when the ballistic build refused for want of thrust, the drive is weaker
   than the local gravity at the parking radius, and the level is at least 1 g.
   Every body the break can lift never enters the second model. The successful
   short-way path, the split's base grid, the Phase 1 second burn and the Phase 2
   geometry seed are untouched.

4. **The 1 g gate is scope, not physics.** At 0.3 g the spiral would also fly,
   but the 0.3 g matrix reached Venus, Saturn, Uranus and Neptune with its
   measured 1 g retry. Taking the powered climb there would move those plots,
   which Phase 4b forbids. Jupiter stayed refused at 0.3 g until Phase 1 removed
   the gate. Lowering the gate was a later re-baseline of those rows.

5. **The climb is its own flight phase.** `FlightPhase.Climb` names it for the
   legend, the flight report and the tests. The report's drive row says
   **Powered climb** at the commanded level; the phase label says **Climb**. The
   autopilot needs no new path: it flies the `FiniteBurnArc` it already handles.

# Alternatives considered

**Extend the split grid and cost it with the climb time.** The Phase 4 plan's
first choice. Rejected by measurement: at 200 d the base 16 km/s already fits
the escape conic, and the break fails before the conic is reached. A larger
excess raises the break's speed change and its peak, so a longer grid cannot
make a break cross a gravity well that is twice the drive.

**Clamp the break solve to a fraction of the parking period.** Rejected: honest
forced breaks sweep several turns — **2.478 turns** at the Mars 54.32 d floor
and **10.44 turns** in the matrix — so a half-period solve cap moves an existing
floor, and a cap above 10.44 turns does not stop the wrapping. The shipped
cap bounds only the **reported** duration of a failed solve; a solved break is
never shortened.

**A drive-ceiling parking orbit for giant-planet departures.** `ParkingOrbit`
can push a body's orbit out until the local gravity falls to 40% of the drive.
At Jupiter that is **177,950 km** and about **4 m/s²**. Rejected for this phase:
it changes where every Jupiter capture parks, not only how a departure climbs,
and it would move the conic-parking fixtures and every arrival anchor. It is a
separate decision about arrival, not the smallest fix for the departure.

**Keep the refusal and report the decision.** The plan's own exit allows it, but
it leaves a torch ship unable to leave the largest planet in the system. The
powered climb is the physical model for that ship, and it now plots a certified
plan.

# Consequences

**Measured at the epoch (JD 2461359.5), Jupiter → Earth at 1 g, 200 d, conic
capture, from the conic parking orbit:**

| Quantity | Before | After |
|---|---|---|
| Verdict | `Thrust`, bounded 0.07364 d break | **feasible**, 200.00000 d |
| Delta-v | — | **1,936,522.2 m/s** |
| Peak | — | **9.7000 m/s²** |
| Arcs | — | **8** |
| Clearance | — | **319 km** |
| Climb | — | **98,986.4 s (1.1457 d)** to the 49,169,399 km ceiling |

**The matrix.** `tools/dotnet-bench.sh --matrix --runs 1` goes from **36 plots /
20 refusals** to **39 plots / 17 refusals**. Three cells flip, all Jupiter
departures at their 1 g retry: Jupiter → Mercury, Venus and Earth. Jupiter
→ Saturn, Uranus and Neptune still refuse on the coast's short-way geometry, not
the departure, and Jupiter → Mars on the trip time. **No other cell moves**: the
other seven departure bodies keep their level and plans, and the 1 g retries that
plotted before are unchanged.

**Cost.** The powered climb is expensive by design. The spiral thrusts for the
whole climb; the measured Jupiter → Earth plan spends about **960 km/s** in the
climb alone, against a ballistic escape that would spend far less if it could
fly. The profile trades fuel for the ability to leave at all, the same trade the
fast end already makes. Planning time grows only on the Jupiter cells; the
climb solve is cached per build and reused by the skeleton and every pin pass.

**The refusal is preserved.** The ballistic build still refuses exactly where it
did, and an internal `UseSpiralDeparture` seam (then `UsePoweredClimb`) lets a
test or a diagnostic measure it. The refusal sentence and the class are
unchanged.

**0.3 g stayed a `Thrust` refusal until Phase 1 removed the gate.** The matrix's
Jupiter row plotted because its 1 g retry succeeded.

# Acceptance

`BurnCoastBurnTripPlannerTests.AJupiterDepartureAtOneGPlotsACertifiedSpiralDeparture`
now pins the spiral replacement: the plot, the 200 d time, the energy stop, the
conic ceiling, the report words and the closed chain. The climb's historical plot
test was `AJupiterDepartureAtOneGPlotsACertifiedPoweredClimb` and no longer
exists. `TheBallisticDepartureStillRefusesAtJupiter` pins the old refusal with
the second model off; `ADriveThatCanLiftKeepsTheBallisticDeparture` and
`AStationDepartureKeepsTheBallisticClimb` pin the boundary. The existing
fixed-duration and floor tests are the regression fence: they must not move.
`tools/test_dotnet_bench.py` pins both Jupiter probe verdicts.

The model it chose is recorded in [The powered climb](/simulation/powered-climb.md);
its departure profile was replaced by the [spiral
departure](/simulation/spiral-departure.md) in [Burn–coast–burn](/simulation/burn-coast-burn.md#the-spiral-departure-2026-11-29),
and the climb's measurement is in [Planning
performance](/technical/planning-performance.md#the-powered-climb-2026-11-28).
