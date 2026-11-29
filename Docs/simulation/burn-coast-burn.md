---
type: Design Document
title: Burn–coast–burn trips
description: The shipped trip profile that burns hard, coasts fast, and brakes into orbit, built from the four existing arc ingredients.
tags: [simulation, navigation, trajectory, propulsion, planning]
status: accepted
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T12:00:00Z }
---

# The trip

Leave a planet, cross to another, and park there — or arrive at a station and
hold at its hold point. The ship:

1. breaks out of its parking orbit and climbs ballistically to escape,
2. burns hard for a while and builds speed,
3. coasts with the drive off, still travelling fast,
4. flips and burns hard to slow down — or, when the coast arrives slower than the
   target's frame, to **add** speed: the second burn may accelerate, and the
   variant is automatic ([the second burn may
   accelerate](#the-second-burn-may-accelerate)),
5. drops into the target's parking orbit, or matches the station's velocity at
   its hold point.

This is the standard **burn–coast–burn** profile, sometimes called a
brachistochrone with a coast. It is not exotic physics. It is the profile most
torch-ship fiction uses: the ship burns hard, coasts fast, and brakes into
orbit. It is the planner's only route; the old all-torch quintic cruise and the
plain Lambert coast were retired once this profile landed.

# Four ingredients, not four journeys

The route colours once made three fixed recipes — all-quintic, conic arrival,
and hybrid arrival — look like three separate kinds of trip. They are really
three **arc shapes**, plus one solver, and a trip can mix them. The nav
computer now asks one question for a planet:

* the **`ARRIVAL`** row chooses the capture — **Conic** or the hybrid
  **X g burn**.

A station has no capture to choose; its plan ends on a hold point.

The crossing is always the profile. It is built from the same ingredients:

| Ingredient | What it is | Drive | Best at |
|---|---|---|---|
| **Quintic** | a powered arc matching position, velocity, and acceleration at both ends; the thrust can point anywhere | continuous | the exact, fiddly ends: the short break out of a parking orbit and a gentle capture |
| **Conic** | a Keplerian free-fall arc | zero | the coast, and the ballistic escape climb out of the departure well |
| **Fixed burn** | a powered arc at a constant commanded acceleration | fixed, e.g. 1 g | the long, visible "burn hard" legs |
| **Lambert** | not an arc: a solver that picks the conic connecting two positions in a chosen time | — | choosing the coast so it arrives on time |

**Lambert is not a slow mode.** It is the coast solver. The player chooses a
trip time; Lambert returns the coast that fits it; the burns supply the speed.
Thirty days to Mars is a fast coast. Two hundred and fifty-nine days is a slow,
cheap one. Same solver, different input.

# The profile's arc chain

```text
leave orbit     escape        burn hard         coast        approach        brake         enter orbit
[ quintic ]  →  [ conic ]  →  [ fixed burn ] → [ conic ]  →  [ conic ]   →  [ fixed burn ] →  [ capture ]
    gold          blue             red           blue          blue             red          blue/gold
```

Every arc type already existed. The planner emits this recipe as its only
crossing for a **planet** destination: there is no profile selector and no
zero-thrust version. A trip that
starts inside the target's sphere of influence has no crossing to plan and is a
single quintic capture instead.

The **escape** is the ballistic planetocentric leg out of the departure body's
well: a `ConicArc` about the departure body from the parking radius to the
handover ceiling (`1.02 × SOI`). It exists because the break is now a short burn,
not a multi-day powered hover: the break raises the ship onto its own prograde
escape state and the free climb does the rest. A long trip gets the minimum-energy
parabolic climb; a trip that leaves the departure less than that gets a hyperbolic
excess speed so the conic still reaches the ceiling in the time available. The
coast absorbs whatever time is left, so the total trip time stays the caller's
input. A fast trip therefore costs more, not less: a larger excess speed raises the
break's delta-v and lengthens its commanded-level burn.

The **approach** is the planetocentric leg of the final approach: a `ConicArc`
about the target from the handover band's ceiling (`1.02 × SOI`) down to where the
brake begins. It exists because the brake's start is the coast's end, and on a
long trip that end sits deep inside the target's sphere where a Sun-only conic is
a poor model. Its entry state at the ceiling is the coast's arrival state, so the
seam is a state and not a model change; its duration is the free fall's own, so it
is hours at a fast arrival and days at a slow one. A fast trip, whose brake starts
outside the ceiling, has no approach leg and keeps the seven-arc shape
([the arrival leg](/simulation/powered-leg-floor.md#the-arrival-leg-a-planetocentric-approach)).

The capture is deliberately the conic or hybrid capture, not a quintic: a
quintic capture cannot command less thrust than the parking orbit's own gravity,
so it has to park high around the giants. The conic/hybrid capture gets low and
cheap ([ADR-014](/decisions/adr-014-keplerian-coast.md),
[ADR-015](/decisions/adr-015-fixed-thrust-burns.md)). A quintic departure is
fine and is the right tool for the exact orbital break. The quintic capture
survives only for a trip that starts inside the target's sphere of influence,
where there is no crossing at all.

## The station terminal

A **station** target takes the same departure and coast and then ends before the
capture: break → escape (only if the ship starts inside a planet's sphere) →
departure burn → coast → **velocity match** → **hold point**. The target is a
massless point, so there is no sphere of influence, handover band, parking orbit,
planetocentric approach or capture chain. The terminal condition is
`SolarSystemModel.ComputeState(station, arrivalJd)` offset 500 m astern along the
station's own velocity (`TripPlanner.StationHoldDistanceM`), with the ship's
velocity matched to the station's. Because a rendezvous may **add** speed as well
as shed it, the final burn is a match and not the planet arrival's retrograde
brake; the planet path's retrograde-only refusal is dropped for a station.

A station outside every sphere — Helios Watch, Nyx Anchor, Ares Junction and the
Jovian Transfer Yard — has no departure or escape arc at all: its plan starts
with a finite burn on the ship's own heliocentric state, and the measured three-arc
Ares Junction → Gateway trip is the reference. Gateway and Titan Reach are inside
a sphere, so they keep the break and the climb and still end on the point target;
the climb's excess is the departure split's choice, not a forced parabola.
Docking is not implemented; the plan ends at the hold point
([ADR-019](/decisions/adr-019-station-calls-and-departure.md)).

**A station with a departure body takes the split.** The station cost enters at
the **hold state** at the arrival date, so there is no capture chain to price and
no chain duration to subtract; the break, the departure burn and the velocity
match are the same three terms as the planet cost, with the same grid, the same
600 s brake seed and one refinement round. The split is chosen once per build and
held through the pin and settle passes, and `PlanStationFloor`'s probes go
through `Build`, so the bracket, the bisection and the certificate share it
([ADR-023](/decisions/adr-023-station-departure-split.md)). From a **Mars 300 km
equatorial orbit** to Gateway at 0.3 g and the epoch, the coast floor is
**54.36495 d / 98.4091 km/s** at a 16 km/s excess, five arcs, against 59.57357 d
/ 76.494 km/s with the unforced parabolic climb; the trip-time window is
**54.36–163.09 d**. The floor is **faster but costlier** — the shortest trip takes
the grid's cap, the same fast-end trade every planet floor took — while every
fixed duration gets cheaper. Gateway → Ares Junction at 60 / 90 / 120 / 160 days
is **67.8154 / 38.9403 / 24.7331 / 15.0673 km/s** (chosen v∞ 2.0 / 1.0 / 0.0 /
0.5), against 71.9303 / 39.3398 / 24.7331 / 15.1026; Mars 300 km → Gateway at
120 days is **24.3137** against 25.6479. A station whose parent is the departure
body — Helios Watch and Nyx Anchor from a ship inside Earth's sphere — never
climbs, because `FindDepartureBody` skips the target's parent; widening that
rule is separate work.

# Speed is the input

A straight-line kinematic estimate, ignoring gravity, for Earth–Mars at closest
approach (0.52 AU). It is a rule of thumb, not a plan:

| Total time | Burn at each end (1 g) | Peak speed | Total delta-v |
|---|---:|---:|---:|
| 2.5 d (no coast) | 1.25 d | 1,080 km/s | 2,160 km/s |
| 30 d | 50 min | 30 km/s | 60 km/s |
| 90 d | 17 min | 10 km/s | 20 km/s |
| 259 d | 6 min | 3.5 km/s | 7 km/s |

The coast is what makes the trip cheap. The faster the chosen time, the longer
the burns and the more delta-v they cost. Thirty kilometres per second is about
Earth's orbital speed: a genuinely fast interplanetary hop, not a drift.

# Why this is the right shape

- It reuses the arc types, the autopilot, the capture chain, the route colours,
  and the flight report. Nothing about the physics is new.
- It is deterministic and testable at each step, unlike a full optimal-control
  solve.
- It gives the time/delta-v trade a single player control.
- The original design already sketches this as the eventual answer; this is the
  tractable first version, not a detour.

The cost: it is not fuel-optimal, and the seams between a shaped arc, a fixed
burn, and a coast need care. That is an acceptable trade for a first flyable
profile.

# What shipped

1. **The Lambert solver.** In Core as `LambertSolver.SolveShortWay` (zero-rev,
   prograde, short-way). It returns `v₁`, `v₂`, and the swept transfer angle, and
   reports a rejected geometry through `HasSolution == false` rather than
   throwing. A short arc that runs clockwise about the ecliptic pole is the
   retrograde branch, which is not implemented, so those dates are rejected as
   well; the Mars→Earth return at the epoch is one.
2. **The reference coast.** `TripPlanner` builds a private coast skeleton: the
   physical departure (the short break and the escape conic) out to the handover
   ceiling, a heliocentric `ConicArc`, and the existing conic or hybrid capture.
   The skeleton supplies the capture chain, the handover the brake spends, and a
   first guess at the departure direction and the burn's size. It is a search
   input, never a plan the planner returns, and it enters at the arrival handover
   floor.
3. **The departure and the burns.** The profile is a short quintic break → a
   ballistic escape conic → departure burn → Lambert coast → planetocentric
   approach → brake → conic or hybrid capture. The break ends at the parking
   radius on the ship's own prograde tangent at the planetocentric escape speed,
   and the escape conic carries that state to the departure ceiling
   (`1.02 × SOI`). The departure burn starts at the conic's ceiling **state**, and
   its thrust direction (two angles) and duration are solved together against the
   coast: the burn is integrated forward through the summed gravity field, the
   Lambert coast from its end to the arrival handover, and the direction and
   duration are driven until the burn's end velocity is the coast's departure
   velocity. The break's duration is its own commanded-level solve, `T_break` at
   the peak the fixed burns command, never a share of the trip. The coast ends on
   the target's handover ceiling and the approach — a `ConicArc` about the target,
   built backwards from the brake's own start state — covers the deep part of the
   final approach; the brake then starts where the approach ends and spends the
   rest of the handover the coast skeleton would have made an impulse. Every seam
   is continuous and the arrival is exact. A **station** plan replaces the final
   approach/brake/capture with one velocity match onto the 500 m hold point
   ([the station terminal](#the-station-terminal)).
4. **The controls.** The nav computer's `ARRIVAL` row chooses **Conic** or the
   hybrid **X g burn**; the trip-time slider is the profile's speed control; the
   burn-level slider is the level the break, the departure burn, the brake, and
   the hybrid capture are planned at. Its floor is **0.05 g**: the profile is two
   real burns around a coast, so it has no zero-thrust version. The slider's
   window runs from the **full-blast minimum** — the time-optimal zero-coast
   crossing ([ADR-025](/decisions/adr-025-full-blast-route.md)) — to **three
   times the coast floor**, so only the fast end moves (see [the trip-time
   window](#the-trip-time-window)).

Measured at the epoch with the physical departure, the split-aware climb, and
the full-blast search, the slider **starts** at **3.22822 days** to Mercury at
1 g, **3.93440** to Venus at 0.3 g, **3.71822** to Mars at 1 g, **6.66965** to
Mars at 0.3 g, and **12.71122** to Jupiter at 0.3 g. Uranus at 0.3 g keeps its
coast floor, **37.00540 d**, because no full-blast crossing is shorter. The
window **ends** at three times the **coast** floor, unchanged by the full-blast
route: Mercury **11.02847** (1 g) and **18.966** (0.3 g), Mars **12.70028**
(1 g) and **21.50253** (0.3 g), Venus **12.62702**, Jupiter **27.582** (1 g) and
**40.74894** (0.3 g), and Uranus **84.54626** (1 g) and **111.01619** (0.3 g).
The coast floor remains the fixed-duration anchor: its 16 km/s excess at the
fast end is chosen by cost, not by time, and a little excess at periapsis buys a
much longer coast. The planner accepts much longer trips, in synodic bands, but
they are outside the slider (see
[ADR-022](/decisions/adr-022-departure-split.md)). The 90-day Mars plan in the
table below is a valid direct build outside this window, as it was before.

# The physical departure

The departure is a **short break and a ballistic climb**, not a powered well
crossing. The break's end is the parking radius on the ship's own prograde
tangent, at the planetocentric escape speed `√(2μ/r₀ + v∞²)`; the escape conic
starts there and ends on the handover band's **ceiling** (`1.02 × SOI`) at the
local escape speed along its own asymptote. The ceiling is the clearance sphere
the profile always used; a burn may start lower inside the band, because it is
integrated through the summed field
([full-field burns and the powered-leg floor](/simulation/powered-leg-floor.md)).
The old chain pinned the break's end to a radial ray on that ceiling; that end is
now a **state**, the conic's own ceiling state, and the departure burn's start
position is fixed by it. The old chain solved the coast's start and integrated the
burn backwards, so at fast trip times the burn began 4.7 SOI out at 32 km/s and the
break was fitted to that hard backwards solve.

The escape state is the **ship's own prograde tangent**, not the outbound
asymptote the crossing needs. A station's orbital direction has no relation to the
transfer, so the old profile pinned the break to a radial ray chosen by the coast
solver; that ray is 99–118° from the ship's velocity at a Mars 300 km orbit and
166.6° at Gateway, and a quintic to a fixed radial state flew a huge out-and-back
loop. The new break ends at the parking radius on the ship's own prograde tangent
at the planetocentric escape speed, advanced by the phase the ship sweeps during
the burn. That phase is negligible at Gateway (the Earth-relative angular rate is
3.4 × 10⁻⁶ rad/s, so a 928-second break sweeps 0.003 rad) and real from a Mars
300 km orbit (9.2 × 10⁻⁴ rad/s × 1,832 s = 1.69 rad, 97°): the burn really does
carry the ship a quarter-orbit round before it is fast enough to leave.

The break's duration is its own solve. It seeds at `|Δv| / a`, where `Δv` is the
speed change to the prograde escape state (`√(2μ/r₀ + v∞²) − v_circ`), and the
quintic's peak commanded thrust falls as the duration grows, so the solve grows
or shrinks from the seed and bisects until the peak is
`FixedBurnAccelerationMps2` — 9.70 m/s² at 1 g, 2.9467 at 0.3 g. Nothing about the
trip enters except the available-time cap, and at the documented trip times the
cap is not binding. Measured at the epoch: **928 s / 1.404 km/s** at Gateway and
**1,832 s / 2.854 km/s** from a Mars 300 km orbit, both peaking at the commanded
level. The integral is larger than the speed change because the quintic still
cancels the station's motion and carries the phase.

The **escape conic** is built from that endpoint: a Keplerian state whose
periapsis is the parking radius, so it never dips into the planet. Its duration is
the conic's own radius crossing, not a share of the trip. On the **unforced**
climb a long trip takes the minimum-energy **parabolic** branch — 10.74066 days
from Gateway's 308,455 km radius to Earth's 943,144 km ceiling, and 12.02249 days
from a Mars 300 km orbit to 588,786 km — and a trip that leaves the departure less
than that gets a hyperbolic excess. The split replaces that rule: it chooses the
excess by cost at **every** duration, so a 90-day Mars trip takes a 1 km/s conic
and finishes the climb in 7.405 days instead of the 10.741-day parabola
([ADR-022](/decisions/adr-022-departure-split.md)). The flight time falls
monotonically as `v∞` rises, so the conic reaches the ceiling in the time left
after the break and the other legs. A larger `v∞` raises the periapsis speed, so
the break's commanded-level duration and delta-v grow with it. If the break and
even the fastest climb cannot fit the time available, the trip is refused with the
numbers rather than stretched; that is why the old 8-day Mercury, 10-day Mars and
35-day Uranus anchors are now below the floor.

The departure burn starts at the conic's ceiling **state**. Its free variables are
its thrust direction (two angles) and its duration: three equations (the burn's
end velocity is the coast's departure velocity) in three unknowns, with the burn
integrated forward through the summed field and the Lambert coast running from its
end to the brake's start. The burn's position is no longer a free ray on the
sphere. The burn's speed and the coast's departure speed still set its delta-v,
so the level still scales its duration as `1/level`.

Measured at the epoch (2026-11-15) from Gateway to **Mars at 90 days and 0.3 g**,
conic capture. This is a direct `PlanAtDuration` build outside the nav computer's
window:

| Arc | Duration | Peak (m/s²) | Δv (km/s) | Note |
|---|---:|---:|---:|---|
| Break (quintic) | 1,309 s | 2.9467 | 1.982 | ends at 308,455 km on the prograde tangent, v∞ 1 km/s |
| Escape (conic) | 7.40498 d | 0.0016 | 0.162 | v∞ 1 km/s, periapsis 308,455 km |
| Departure burn | 77.7 min | 2.9420 | 13.709 | starts at the 943,144 km ceiling state |
| Coast (conic) | 82.15790 d | 0.0005 | 0.045 | heliocentric Lambert |
| Approach (conic) | 5.84 h | 0.0000 | 0.000 | 588,786 km ceiling to the brake's start |
| Brake | 108.2 min | 2.9420 | 19.108 | retrograde, ends at the chain entry |
| Capture chain | 0.0494 d | — | 3.458 + 0.076 | 6,033 km entry, 814.8 s fall |
| **Total** | **90.00000 d** | **2.9467** | **38.541** | 9 arcs, exact arrival |

The split chooses a **1 km/s** excess at 90 days, so the climb takes **7.405
days** where the parabolic climb took 10.741; the fixed 90-day trip leaves the
coast 3.3 days longer and the two fixed burns shrink from 14.040/19.699 to
13.709/19.108 km/s. The step-2 anchor was 38.968; the split re-baselines it to
**38.541** ([ADR-022](/decisions/adr-022-departure-split.md)).

Measured at the epoch from a **Mars 300 km equatorial orbit** at 0.3 g. The split
chooses 2 km/s at 60 days and 1 at 90 and 120, so the break is 4.996 / 3.115 km/s
and the escape 3.19 / 5.65 days. The capture chain is independent of the
departure, so its entry and fall are the same as the Gateway plans':

| Target | Days | Break (d) | Break Δv (km/s) | Departure burn (d) | Departure Δv (km/s) | Coast (d) | Brake (min) | Brake Δv (km/s) | Total Δv (km/s) | Arcs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Earth | 60 | 0.0405 | 4.996 | 0.0932 | 23.689 | 56.2565 | 231.3 | 40.832 | **73.819** | 9 |
| Earth | 90 | 0.0232 | 3.115 | 0.0446 | 11.345 | 83.6798 | 162.8 | 28.741 | **47.517** | 9 |
| Earth | 120 | 0.0232 | 3.115 | 0.0275 | 6.999 | 113.3821 | 113.6 | 20.060 | **34.509** | 9 |
| Moon | 60 | 0.0405 | 4.996 | 0.0932 | 23.694 | 56.4549 | 245.7 | 43.372 | **75.967** | 8 |
| Moon | 90 | 0.0232 | 3.115 | 0.0445 | 11.323 | 84.1176 | 163.4 | 28.851 | **47.223** | 8 |
| Moon | 120 | 0.0232 | 3.115 | 0.0274 | 6.974 | 114.1421 | 108.4 | 19.127 | **33.185** | 9 |

The old totals were 81.0 / 49.9 / 35.8 km/s to Earth and 83.2 / 49.6 / 34.5 to
the Moon; the split's short climb buys the difference and the trade stays
monotone: a longer trip spends less. The Earth chain enters at
18,404 km and falls 2,048.7 s; the Moon chain at 2,042 km and 169.3 s. Every seam
closes inside **1.3 m and 2.5 × 10⁻⁴ m/s**, and the arrival is exact.

The **fixed-duration anchors are re-baselined again** by the split. The step-2
set was Mars 0.3 g 90 d 38.9678, 20 d 495.9818 and 18 d 706.0906, Mercury 1 g
16 d 869.0568, and Uranus 1 g 60 d 1,329.6508 and 400 d 183.9153. The measured
split-aware references at the epoch are:

| Target | Level | Days | Total Δv (km/s) | Note |
|---|---|---:|---:|---|
| Mars | 0.3 g | 8 | 817.1658 | v∞ 16 km/s |
| Mars | 0.3 g | 18 | 276.0994 | v∞ 10 |
| Mars | 0.3 g | 20 | 244.9177 | v∞ 8 |
| Mars | 0.3 g | 30 | 154.9093 | v∞ 6 |
| Mars | 0.3 g | 90 | 38.5411 | v∞ 1, the table above |
| Mercury | 1 g | 8 | 526.7435 | the old refused time, now buildable |
| Mercury | 1 g | 16 | 282.7939 | v∞ 8 |
| Uranus | 1 g | 35 | 1,951.8556 | the old refused time, now buildable |
| Uranus | 1 g | 60 | 1,110.4293 | v∞ 13 |
| Uranus | 1 g | 400 | 178.7042 | v∞ 3 |

The three times the physical departure put below its floor — Mercury 1 g 8 d,
Mars 0.3 g 10 d and Uranus 1 g 35 d — are **buildable again**: the split's short
climb frees the coast. A request below the split-aware floor is still refused
with its departure time. A **0.3 g drive cannot lift a 400 km Earth orbit at
all** with the short break (local gravity 8.7 m/s² against 2.94 m/s² of thrust);
the same orbit at 1 g builds a 30–120-day trip. The short break is a real burn,
and a drive weaker than the local gravity cannot fly it.

Measured at the epoch from Gateway at 1 g and 400 days to **Uranus**. The middle
column is the sphere-of-influence entry the profile used before the floor; the
right column is the floor entry with the planetocentric approach and the physical
departure:

| Quantity | Sphere-of-influence entry (before) | Floor entry, planetocentric approach |
|---|---:|---:|
| Capture entry radius | 51,760,023 km | **38,643 km** |
| Inbound fall | 117.13 days | **31 min** |
| Capture Δv (periapsis) | 6.37 km/s | 6.37 km/s |
| Departure burn / brake | 118.8 / 112.7 km/s | **86.3 / 80.6 km/s** |
| Coast | 277.3 days | 388.8 days |
| Escape | — | **3.27 days, 308,455 → 943,144 km (v∞ 3 km/s)** |
| Approach | — | **7.62 days, 52.8 million km → 361,329 km** |
| Total | 242.1 km/s | **178.7 km/s** |
| Brake start radius | 51.96 million km (1.004 SOI) | **361,329 km (0.0070 SOI)** |
| Profile floor | 150.73 days | **28.18209 days** (1 g) |

The brake starts 0.0070 spheres out because the approach, not the coast, now
flies most of the deep approach. Those numbers are in
[the arrival leg](/simulation/powered-leg-floor.md#the-arrival-leg-a-planetocentric-approach).

**A slow crossing closes cheaply.** A 200-day Mars build at 0.3 g is an
**11.1 km/s** plan with the same 6,032.7 km entry; its last 27.2 hours are a
planetocentric approach, and the coast no longer commands solar tide to hold a
heliocentric conic deep in the well. The slow end is set by the coast: at 305 days
the prograde short-way Lambert transfer has no solution (175.6°). The acceleration
branch is still in the solver; it did not trigger at Mars between 20 and 200 days
after this change.

The **break Δv** is the integrated thrust over the quintic, not the speed change at
the boundary. The quintic still cancels the station's motion and carries the
swept phase, so the break spends **2.0–30.7 km/s** across the split's chosen
excess speeds even though it ends at the escape speed the conic carries. The
parabolic break at 90 days is 1.98 km/s; the floor's 16 km/s climb is 30.7. What
the physical departure removes is the multi-day hover: the old Mars break's
267–355 km/s and the old Gateway break's 8.8 km/s are gone.

# The burn-only crossing

The profile's two burns can be placed **back to back**, with no coast between
them: the departure burn ends where the brake begins, and the flip is a seam
rather than a phase. That is the **burn-only crossing** — the brachistochrone
with the coast taken out. It is the fastest shape this profile can fly at a
given level, and the most expensive.

The crossing's total is an **output**, so there is no requested duration to trade
an excess speed against. It can still choose the climb: the **full-blast** route
takes the excess that minimises its own total, and `PlanFastest` returns it when
it beats the coast floor
([ADR-025](/decisions/adr-025-full-blast-route.md)). The older drag on the
crossing was the minimum-energy (parabolic) climb; that shape is now the longer
plan at every measured route and survives as the research entry point and the
short coast's seed. `Plan()` stays on the coast path, and `PlanAtDuration` uses
the short coast for a duration the coast path refuses for being squeezed.

The seam is solved as one system. The departure climb — the short break and the
escape conic — is fixed by the crossing's available time; the departure burn
starts at the conic's ceiling **state** and integrates forward through the summed
field; the brake integrates **backward** from the capture chain's entry. The
unknowns are the departure burn's thrust direction (two angles), its duration, the
brake's direction (two angles), and the brake's duration: six unknowns for the six
seam components, the forward burn's end position and velocity against the backward
brake's start. The solver is a damped Newton with a finite-difference Jacobian,
seeded by the reference coast's departure direction, the chain's arrival
direction, and a half-and-half kinematic split
(`t_burn = t_brake = sqrt(distance / acceleration)`). A point at the chain gate
(1 km, 1 m/s) is accepted; a failure reports the residual it reached rather than
calling it a solution.

**The total time is an output.** With no coast to absorb a slider value, a
burn-only crossing is one duration per geometry and level: it is the sum of the
solved burn and brake plus the break and capture. The crossing therefore has two
entry points:

* `PlanBurnOnly(ship, target, arrivalJulianDate)` builds the capture chain once
  at the **fixed date** the caller supplies — its handover floor, plane, and
  fall. This is the step-2 measurement below.
* `PlanBurnOnly(ship, target)` **solves the arrival date**: the capture chain is
  rebuilt at `t0 + total`, the seam is solved there, and the plan's own total
  (break + departure burn + brake + capture) becomes the next date. The loop
  stops when the two agree within **2 s**; a pass that overshoots and reverses
  the previous step is halved, so a two-point ring decays instead of ringing. It
  is capped at **12 passes** and grows a seed that is below the crossing's own
  minimum in **1.5×** steps first, because the split's coast floor can be far
  shorter than the crossing. A loop that hits the cap is reported **infeasible**
  with the last step it took — a moving-target plan that never converged is never
  returned as a solution.

The chain's handover is then placed where the solved brake actually ends, so the
converged plan is continuous in **date** as well as state: its arrival date is
the date its chain was built at, within the loop's tolerance. Building the chain
at the plan's own arrival date reproduces the same total, which is the
self-consistency the tests assert.

Measured at the epoch from Gateway to **Mercury at 1 g**, the *parabolic*
moving-target loop settles on a total of **13.86287 days** (2,588.5 km/s, seven
arcs): break → escape → departure burn → brake → the conic capture, with **no
Cruise coast**. The rebuilt plan's worst seam is **58 m and 0.401 m/s** (the
brake rebuilt forward against the chain's entry), inside the profile's 1 km /
1 m/s gate. The brake starts far outside Mercury's 114,658 km ceiling, so the
fast case needs no planetocentric approach. It is the longer plan at the current
epoch; the full-blast search takes a 48 km/s excess instead and reaches
**3.22822 days**, so `Begin` at the 1 g minimum flies that crossing.

## The nav computer's minimum

`TripPlanner.PlanFastest(ship, target)` builds the coast floor, then searches the
**full-blast** crossing on a five-point excess grid: `48 km/s × √level ×
{0.6, 0.8, 1.0, 1.25, 1.6}`. Each grid point is one fixed-date crossing at the
floor's arrival date, so the totals compare; the shortest is re-solved through
the moving target so its chain belongs to the date it reaches. The search runs
as a two-body probe at a looser gate and the winner is rebuilt certified
([ADR-025](/decisions/adr-025-full-blast-route.md)), the same search-then-certify
split the floor uses. `FlightSession`'s preview window uses the result for its
minimum, and `Begin` flies that plan. Measured at the epoch from Gateway:

| Target | Level | Full blast | Excess | Δv | Coast floor |
|---|---|---:|---:|---:|---:|
| Mercury | 1 g | **3.22822 d** | 48 km/s | 2,408.2 km/s | 3.67616 d |
| Venus | 0.3 g | **3.93440 d** | 26.3 km/s | 841.6 km/s | 4.20901 d |
| Mars | 1 g | **3.71822 d** | 48 km/s | 2,813.2 km/s | 4.23343 d |
| Mars | 0.3 g | **6.66965 d** | 26.3 km/s | 1,538.1 km/s | 7.16751 d |
| Jupiter | 0.3 g | **12.71122 d** | 26.3 km/s | 3,053.5 km/s | 13.58298 d |
| Uranus | 0.3 g | 37.00540 d | — | 2,004.9 km/s | 37.00540 d |

The full-blast plan is seven arcs and has **no cruise coast**. When no candidate
is shorter or feasible, the coast floor is returned: Uranus at 0.3 g is the
measured case. The slider's right end stays three times the **coast** floor —
Mercury **11.03 d** (1 g) and 18.97 (0.3 g), Mars **12.70** (1 g) and **21.50**
(0.3 g), Venus **12.63**, Jupiter 27.58 and **40.75**, and Uranus **84.55**
(1 g) and **111.02** (0.3 g) — so only the left end moves.

## The gap

The short coast fills the range between the **shorter full-blast minimum and the
later coast floor**. The range is real: at Mars 0.3 g the full-blast minimum is
6.66965 d and the coast floor 7.16751 d, and `PlanAtDuration` builds every
duration across it as a short coast. When the split's 16 km/s climb is too long
for the requested time — at Mercury 1 g a 3.45-day request cannot afford its
0.64-day climb — the branch retries the full-blast grid's excesses and uses the
first shorter climb that fits. The window therefore has no dead slider step.

## The short coast

The short-coast crossing is the burn-only seam with a **heliocentric conic coast
of duration `c` between the departure burn and the brake**. It is not a Lambert
solve: the coast is the conic the forward burn's end state defines, propagated
for `c` about the Sun, and its end state must equal the backward brake's start
state. The requested total `T` is an input, and the brake's duration is
`T − break − escape − burn − c − capture`. That leaves six unknowns — the
departure burn's thrust direction (two angles), its duration, the coast's
duration, and the brake's direction (two angles) — against the six seam
components. At `c = 0` the conic is a point and the system is the burn-only seam
again, so the family is continuous by construction.

`PlanAtDuration` hands a coast refusal to this branch when the trip time
squeezes the coast path — the departure burn cannot be placed or the chain does
not close — or when the break is over-thrust, and it also tries the branch on a
Lambert geometry refusal. Only a **feasible** short coast replaces the coast's
answer: a refusal the branch cannot build keeps the coast's own reason (no
prograde short-way transfer), so the slow end is still the coast. `Plan()`, its
floor search, and every fixed-duration anchor never take this branch, and a
request below the full-blast minimum keeps the coast path's refusal. At the
minimum itself the branch returns the **burn-only plan**: the coast is zero, and
the moving-target loop's own two-second date tolerance is enough to leave a
rebuilt brake marginally outside the chain gate, so the advertised minimum is
returned as the plan it is.

The branch is **active** at the current epoch: Mars 0.3 g's 6.67–7.17 d range is
built as a short coast, and so are the equivalent ranges at Mercury and Jupiter.
When the split's own climb cannot fit a duration just above the minimum, the
branch rebuilds the seed with the full-blast grid's excesses and takes the first
shorter climb; everything else about the solve is unchanged. It is still a
fallback, not the default: a request above the coast floor is a normal coast
plan, and a request the coast path builds is never sent here. The tests cover a
duration at the minimum, across the gap, and at the coast floor.

Two smaller consequences are deliberate. The crossing always ends on the
**conic** capture chain (`AppendConicCapture`), so the `ARRIVAL` row does not
change a burn-only plan's shape. And `FlightSession.Begin` solves its base plan
with `PlanFastest`; since the minimum is now the full-blast crossing, beginning
at it flies the no-coast plan the preview drew. A preview that sat at its
minimum flies the fresh minimum, because the clock may have moved and the old
number can sit a few seconds above the new minimum.

The burn-only crossing's total is an output, so its climb uses the time left
after the solved burn and brake; the plan reports whether the available-time cap
bound rather than claiming a break it could not fit.

# Fuel versus delta-v

The short coast and the profile's fast end are argued in delta-v, but the nav
computer quotes **propellant**. Its `Fuel` row is the rocket equation at the
design exhaust velocity, `v_e = 10,000 km/s`, against the ship's 1,000 t dry mass
([the fuel readout](/simulation/flight-model.md#the-fuel-readout)):

```text
m_p = m_dry (exp(delta-v / v_e) - 1)      PropellantFraction = m_p / m_0
```

`TrajectoryPlan.PropellantKg` and `PropellantFraction` are that readout, and
`TheFastPlansSpendMorePropellantNotLess` prints the table from the plans
themselves rather than recomputing it by hand. The exponential is the reason to
measure in propellant: it exaggerates each delta-v difference. At 1,000 t dry,
1,070 km/s is about 113 t, 2,134 km/s about 238 t, and 2,483 km/s about 297 t.

## The new family

The coast floor and a trip at twice its duration, in the same order as
[the nav computer's minimum](#the-nav-computers-minimum). The short-coast
midpoints are gone: the gap they filled is empty.

| Target | Level | Plan | Trip (d) | Delta-v (km/s) | Propellant (t) | Share |
|---|---|---|---|---|---|---|
| Mercury | 1 g | coast floor | 3.67616 | 1,649.4 | 179.3 | 15.21% |
| Mercury | 1 g | double the floor | 7.35231 | 573.3 | 59.0 | 5.57% |
| Mars | 0.3 g | coast floor | 7.16751 | 1,070.1 | 112.9 | 10.15% |
| Mars | 0.3 g | double the floor | 14.33502 | 360.5 | 36.7 | 3.54% |
| Jupiter | 0.3 g | coast floor | 13.58298 | 2,133.8 | 237.9 | 19.22% |
| Jupiter | 0.3 g | double the floor | 27.16596 | 727.6 | 75.5 | 7.02% |

Propellant falls monotonically as the trip lengthens, in the same order as
delta-v. The measured rate is about **1.4 t per hour** at Mercury, **0.44 t per
hour** at Mars and **0.50 t per hour** at Jupiter.

At a **fixed trip time** the same ordering appears from the other side. Measured
at the epoch from Gateway at 0.3 g:

| Mars trip (d) | Delta-v (km/s) | Propellant (t) | Share of departure mass |
|---:|---:|---:|---:|
| 20 | 244.92 | 24.8 | 2.42% |
| 30 | 154.91 | 15.6 | 1.54% |
| 90 | 38.54 | 3.9 | 0.38% |
| 200 | 11.1 | 1.1 | 0.11% |

A fast trip is not just a shorter one: the 20-day crossing is a large burn at both
ends, while the 200-day crossing is almost all coast. The monotone trade is the
point, and the slider walks along it one buildable duration at a time.

## The answer

**The fast plans use more propellant, not less.** The full-blast minimum is the
fastest plan the profile flies, and it is the expensive end: Mars 0.3 g's
6.67-day minimum is **166.3 t**, the coast floor's 7.17 days is **112.9 t**, and
a 21.5-day trip at the window's right end is **20 t**. The full blast buys
0.5 day over the coast floor for about 53 t. The trade the profile exposes is
unchanged in shape: a coast minute is a minute of free travel, and thrusting
through it is what makes the fast end expensive.

The fuel readout is still a **readout, not a budget**: the ship has no finite
tank, its mass does not change in flight, and no plan is refused for fuel. These
figures describe what a future tank would have to hold
([ADR-016](/decisions/adr-016-fuel-readout.md)).

# The burns in the summed field

The two fixed burns are integrated through the **summed gravity field**, not a
single body's. `FiniteBurnArc` takes an optional `IGravityField`; with one it runs
the RK4 in absolute heliocentric coordinates and decomposes the table back into
the reference body's frame. The Sun named on the departure burn and the brake is
then a label — the phase, the frame the arc is reported in, and the ephemeris
that decomposes the state — not the physics. One burn arc may cross a sphere of
influence; it is never split at the boundary. The full design and its boundaries
are in
[full-field burns and the powered-leg floor](/simulation/powered-leg-floor.md).

Two things stay as they were. The **attitude** is the profile's: the break follows
the ship's own prograde direction, the departure burn holds its solved thrust
direction, the brake holds the handover change, and a prograde/retrograde burn
follows the velocity relative to the reference body. And the floor probes keep the
**two-body burn** as their search model; every fixed burn in the plan that is
reported and flown is the full-field one, including the hybrid capture's injection
arc.

Measured at the epoch, the change is real in the arcs and almost invisible in the
reported numbers. At the 90-day Mars plan's mid-burn the summed field is
**4.4 × 10⁻⁴ m/s²** away from the Sun's rail at the departure burn and
**1.2 × 10⁻⁴ m/s²** at the brake; a short 120 s burn 4,000 km above Mars ends
**0.17 m** from its two-body counterpart. But a fixed-direction burn's delta-v is
`a T` and `T` is set by the velocity change the chain needs, so the departure
solve absorbs the field difference into the burn's thrust direction and the path,
not the spend. The numbers moved with the physical departure, not because of the
field: 1,649.4 km/s at the 3.67616-day Mercury floor, 282.8 at 16, 38.54 at Mars
90 days, and floors of 3.68 and 7.17 days. The seams close to 3.2 m and
1.3 × 10⁻³ m/s at the 14.1-day Mercury trip; the Mars 90-day flight arrives
exactly (0.0 m and 7.3 × 10⁻⁶ m/s from the reference state).

The cost is planning time, not delta-v: a full-field step evaluates the summed
field over the catalogue, and the active set refreshes every eighth step, so a
certified build is still several times the two-body build it replaced
([planning performance](/technical/planning-performance.md); step 7 measured the
2.2–3.7× cut from the cadence and the looser pin).

# The burns are gated on body clearance

The profile used to refuse a departure burn that crossed the departure sphere of
influence. That rule is gone: crossing a sphere is a supported case now, because
the burn integrates the summed field. What replaces it is a **body clearance**
gate. `TripPlanner.FixedBurnClearsBody` samples a fixed arc against a body and
returns the closest radius from its centre; the plan holds the departure burn
clear of the departure body, and the brake and the hybrid capture's injection
burn clear of the target, by 100 km above the surface — the same clearance the
hybrid capture keeps. A violation names the arc, the body, and how close it came.
Measured at the epoch: a 3-hour 1 g burn started 1.5 Earth spheres out and pushed
straight at the planet crosses the 924,651 km sphere while clearing the planet by
821,258 km, and is accepted; a 30-second burn 60 km up, thrusting at the surface,
grazes to 6,422.3 km (51.3 km altitude) against a 6,471 km clearance, and is
refused. The 90-day Mars
build's departure burn starts on the climb's ceiling and moves outward, so it
stays outside the sphere — a consequence of the endpoint, not the rule
([the handover band](/simulation/powered-leg-floor.md#the-body-clearance-gate)).

# The break search

The break's duration is found by a **two-tier** solve. The search itself measures
the quintic against the departure body alone, in that body's frame: the break's
meaningful field is its own central body, and the full catalogue at every sample
is what made the old search cost 4.88 ms per probe. The quintic is still built
with **full-field endpoint accelerations**, exactly as the final plan builds it,
so the search and the plan share one curve; only the along-arc gravity
subtraction is reduced. That choice keeps the final plans closest to the
pre-two-tier plans, which the measured anchors confirm.

The plan that leaves the planner is always rebuilt and measured with the full
field. The fast estimate is a search input only. When the fast peak comes within
**5%** of the search's drive limit — `MaxAccelerationMps2 * ThrustMargin`, 9.7
m/s² at 1 g — the probe is certified with the full field instead. The
certification prepares the field once at the break's start, where the departure
body and its moons are strongest, and evaluates that selected set at the same 64
samples `Measure` uses. The break only climbs outward, so the prepared set stays
a superset of the bodies that matter along it; this is the full field the plan
reports, without recomputing every catalogue ephemeris per sample. A fast
estimate can therefore never talk an over-thrust break past the drive.

The constant is `TripPlanner.BreakScreenMargin`. It is a guard, not a licence:
inside the band the full field decides, and the returned plan's peak is still the
full-field number.

Measured at the epoch, Mercury at 1 g, conic capture, on a throwaway profiling
copy (never committed):

| Quantity | Step 1 | After step 2 |
|---|---:|---:|
| One `Plan()` | 12.0 s | **1.5 s** |
| One fixed-duration `PlanAtDuration` | 105 ms | **95 ms** |
| One Mars 0.3 g `Plan()` | — | **0.85 s** |
| First selection, Mercury (Plan + window + retime) | — | **1.5 s** |
| First selection, Mars (Plan + window + retime) | — | **0.93 s** |
| Repeat selection, same date/target/level/style | — | **under 0.1 ms** |
| Slider retime | 105 ms | **93–99 ms** |

The break-search cost fell by **8.1×** in step 1. Step 2 cut the rest by
searching the floor on the same fast model and settling the departure solve on a
physical tolerance instead of a fixed pass count. The physical departure adds one
conic solve and a one-dimensional break bisection per pass; the cost table below
is the previous profile's measurement and was not re-profiled in step 1. The fast
peak tracks the full-field peak closely because the break is short and the
departure body dominates; inside the 5% screen the full field decides, which is
why the near-limit reports are 9.7000 m/s² at 1 g and 2.9467 at 0.3 g.

# The break cap and the Jupiter diagnosis (2026-11-28)

The break solve grows its duration until the quintic's peak falls to the
commanded acceleration. When no duration crosses, it returns the **trip cap** it
was given, and the refusal then reports the whole trip as the break. That
happened for every Jupiter departure: at 200 d the break came back at
**17,272,610 s (1,357 turns)** of the parking orbit, and at 400 d at
**34,552,610 s (2,715 turns)**, so the message read “the break alone needs
399.91 d” rather than naming a break.

The plan for Phase 4 proposed capping the solve at a fraction of the parking
period. Measurement says that is wrong for existing plans. **An honest forced
break sweeps more than one turn**: the Mars 54.32469 d floor's 13 km/s climb
breaks for **18,306 s, 2.478 turns**, and the matrix's longest existing climb
breaks for **10.44 turns**. A half-period cap moves the Mars floor; a cap above
10.44 turns does not prevent wrapping. Wrapping is not what fails: with
`BreakEndpoint`'s rotation forced to zero, Jupiter still returns the trip cap,
because the conic parking orbit at **80,400 km** sits in **19.6 m/s²** of gravity
against a **9.7 m/s²** drive. No break duration can bring that quintic below the
drive, so the grid cannot fix it either: 16 km/s already fits Jupiter → Earth's
200 d escape conic at about 34 d, and a larger excess raises the break's speed
change and its peak.

What shipped is narrower and preserves every plan:

* the solve keeps its whole-trip cap, so an honest break of any length is
  returned unchanged;
* when the solve never crosses, the build **refuses** and reports a break
  bounded to **half the ship's parking period** (`BreakPeriodFraction = 0.5`).
  Jupiter's Jupiter → Earth 200 d reason now says the break stays above the
  9.700 m/s² drive after **0.07364 d**, not 199.91 d;
* the split's rank-only cost rejects a candidate whose break did not cross, so
  the search cannot choose a v∞ whose break is unflyable. This is what keeps
  the bounded refusal from turning into a plan that quietly flies a shortened
  break.

The `CoastRefusal` is **`Thrust`**, not `Climb`: the trip has time for the climb;
the drive cannot fly the break.

# The spiral departure (2026-11-29)

A giant planet is the one departure the ballistic model cannot fly. Jupiter's
conic parking orbit sits at **80,400 km** in **19.6 m/s²** of gravity against a
**9.7 m/s²** drive, so no quintic break can bring its peak under the level. The
second departure model is the **spiral departure**: a prograde finite burn at the
commanded level until the specific energy reaches the split's `v∞²/2`, then a
two-body conic coast from that state to the handover ceiling (`1.02 × SOI`). The
coast's ceiling state is the departure burn's start state, exactly as the escape
conic's is on the ballistic path; the departure burn, the coast, the approach,
the brake and the capture are the ones the profile always flies.

The spiral is **refusal-gated**: it runs only after the ballistic build refuses
for want of thrust and only when the drive is weaker than the local gravity at
the parking radius. There is **no 1 g gate**; it runs at the plan's level, 0.3 g
included. Every body the break can lift keeps the shipped departure unchanged.
The burn is a `FiniteBurnArc` under `FlightPhase.Climb` and the coast a
`ConicArc` under `FlightPhase.Escape`, so the legend draws a fixed burn and a
coast, the flight report adds a **Spiral departure** row, and the autopilot flies
them with no new path. Because a finite burn's measured peak is its commanded
acceleration, the spiral's peak is the level by construction.

Measured at the epoch from Jupiter's conic parking orbit at 1 g, `Jupiter →
Earth` at 200 d plots **200.00000 d, 95,853.6 m/s, 9.7000 m/s² peak, 9 arcs,
319 km**, with the spiral burn at **1,966.2 s (0.55 h) / 19.1 km/s** ending at
about **93,300 km**, and a **34.1 d** conic coast to the 49.2-million-km ceiling.
At 0.3 g the same route plots **104,125.6 m/s** with a **2.05 h / 21.8 km/s**
burn. Before the change the same 1 g probe spent 1,936,522.2 m/s, of which the
burn-to-ceiling climb was about 960 km/s. The model, its gates and its limits
are in [The spiral departure](/simulation/spiral-departure.md); the superseded
climb is [The powered climb](/simulation/powered-climb.md).

# The powered route (2026-11-29)

The **powered route** is the brachistochrone with a coast, added as a fourth
route row at the trip time the nav computer already shows. It is not a new
default: `Plot` still publishes the fastest row's start trip. The profile
accelerates at the plan's level along the **line of sight to the target's
arrival position**, coasts at the peak, flips once, and brakes onto the capture
chain. The build is the **short-coast seam** with its direction seed replaced by
that line of sight (`BuildShortCoast`'s `seedDirection`): one accelerate burn,
one flip, one brake, the profile's own departure climb, and the conic or hybrid
capture where the brake starts clear of it. The seam solve still refines the
attitude, because the coast has to meet the capture chain; that refinement is
the first slice, not an optimal steering law.

`RouteKind.Powered` and `RouteFamily.Powered` carry the row. The family is part
of the candidate's cache geometry beside the coast branch and the second-burn
sense, so a coast plan and a powered plan at the same duration never read each
other. `TripPlanner.PlanPowered(ship, target, durationSeconds)` is the builder;
a station is refused with a reason (it has no capture chain), and a seam that
does not close returns its refusal rather than a fake plan.

Measured at the epoch from Jupiter's conic parking orbit to **Earth at 0.3 g and
52.76016 d**, the trip time a plot opens at (the default preview time):

| Arc | Duration | Δv (km/s) | Drive |
|---|---:|---:|---|
| Spiral departure (finite burn) | 0.0852 d (122.7 min) | 21.664 | prograde about Jupiter |
| Escape (conic) | 34.4985 d | 0.038 | off |
| Cruise accelerate (finite burn) | 1.7328 d (2,495.2 min) | 440.450 | along the line of sight |
| Cruise coast (conic) | 14.5488 d | 0.003 | off |
| Brake (finite burn) | 1.8371 d (2,645.5 min) | 466.978 | retrograde |
| Capture chain (three conics) | 0.0577 d | 4.284 | off |
| **Total** | **52.76016 d** | **933.417** | 8 arcs, peak 2.9420 m/s² |

The first slice has two measured limits, both at the epoch. A **long coast** is
refused, not stitched: at 200 d and 0.3 g the brake would start 285,440 km from
Earth, inside the 943,144 km handover ceiling, and the short-coast seam does not
build the planetocentric approach leg. At **1 g** the `Jupiter → Earth` build
refuses at every measured duration; the plan can only report the generic
line-of-sight seam sentence (`powered route: … no seam`, class
`ShortWayGeometry`), because the seam builder returns no plan and no reason. The
trace shows the burn-only seed missing its 1 m/s chain gate by about 1.4 m/s,
but that cause is not carried on the plan and is not what the test asserts.
Jupiter's published level is 0.3 g. Where the coast profile builds the same
total, the refined seam lands on the same trajectory: Gateway → Mars at a fixed
**8.55 d** is **723,079.7 m/s** on both rows, and at the plot's default
**8.55319 d** both read **722,616.4 m/s**. The row is a comparison at the time on
screen, and the sprint is where the family is meant to change the answer. A
feasible rebuild of the powered row — an arrival-style or burn-level change —
keeps the coast window the plot measured at the old level and style, so the
slider's advertised range stays frozen at that window. The full model, its
selection rules and its limits are in [the powered route](/simulation/powered-route.md);
the decision is [ADR-031](/decisions/adr-031-spiral-and-powered-route.md).

## The sprint (2026-11-29)

The **sprint** is the powered route at its **minimum time**, which is the nav
computer's minimum: the **full-blast zero-coast crossing** that `PlanFastest`
searches, not the parabolic zero-coast crossing. `TripPlanner.PlanSprint` is
that builder, so its time is an **output** and the row has no duration: the
slider's duration is ignored and nothing is cached under one. On a route where
no full-blast candidate beats the coast floor — Gateway → Uranus at 0.3 g —
`PlanFastest` returns that floor, and the floor is the row's definition; the
sprint then keeps its cruise coast.

It is the fifth route row, directly below Powered. The plot already solved its
plan as the fastest row's floor, so selecting it publishes that plan and costs
no build; the Fastest row keeps the start trip, eight slider steps above the
floor, which is why the two rows differ.

Measured at the epoch from Jupiter's conic parking orbit to Earth at 0.3 g, the
sprint is **24.67357 d / 2,872,478.5 m/s** in seven arcs: spiral 0.1534 d /
39.0 km/s (the full-blast excess), escape conic 13.3322 d, accelerate 5.4481 d
/ 1,384.8 km/s, brake 5.6822 d / 1,444.3 km/s, then the capture chain. This
route's minimum has **no cruise coast**: the burns meet at the flip. Gateway →
Mars at 0.3 g is **6.66965 d / 1,538,095 m/s** against the 8.55319 d start trip
the fastest row publishes. Where the coast floor is the minimum, the sprint
keeps its coast: Gateway → Uranus at 0.3 g is **37.00540 d / 2,004.9 km/s**
in eight arcs with a 28.26 d cruise coast. The ideal two-body sprint in
[the plan's evidence table](/production/spiral-route-plan.md#the-evidence-we-start-from)
(Jupiter → Earth 6.6 d / 5,567 km/s) is a straight-line model with no departure
well and no capture, so it is a floor to compare against rather than the
production route; the measured 112-row comparison is in
[Planning performance](/technical/planning-performance.md#the-powered-route-table-2026-11-29).

The row is offered where the fastest plan is feasible on a heliocentric
crossing. A station is refused by the sprint itself, with its own capture-chain
sentence, and a refused geometry (Gateway → Saturn at 0.3 g, `ShortWayGeometry`
at a 47.6° transfer angle) carries the fastest plan's class and reason, so the
row never appears there. The full model is in [the powered
route](/simulation/powered-route.md); the decision is
[ADR-031](/decisions/adr-031-spiral-and-powered-route.md).

# The typed refusal

A plan that cannot be built carries two answers: the sentence a person reads and
a class a search branches on. `TrajectoryPlan.InfeasibleReason` keeps the
sentence for the HUD and the flight report, unchanged. `TrajectoryPlan.Refusal`
returns a `CoastRefusal`, and `CoastRefusalInfo` carries the numbers the
diagnostics print beside it.

| Class | What refused |
|---|---|
| `ShortWayGeometry` | the short-way Lambert transfer is not prograde (no transfer short of 180°), or the burn-only/short-coast seam has no geometry |
| `BrakeDirection` | the coast arrives slower than the target's frame, so the crossing needs an acceleration rather than a brake |
| `Approach` | the arrival planetocentric leg cannot reach the handover ceiling, or the brake starts past the approach's periapsis |
| `Climb` | the escape climb or the break does not fit the trip's time, or the escape conic has no ceiling crossing |
| `Thrust` | an arc needs more thrust than the drive has |
| `TimeBudget` | the trip time leaves no room for the coast or the climb; a build that could not place its arcs in the requested time |
| `None` | the plan is feasible |

`CoastRefusalClassifier` is the only code that reads a refusal sentence, so the
mapping lives in one place and a new branch reads the class instead of the
prose. A refusal that carries a
Lambert rejection also carries its **transfer angle** in radians; a climb
refusal carries the **available** and **needed climb** seconds. Both are null
when the family does not measure them.

`tools/dotnet-bench.sh --probe-from … --probe-to … --probe-days … --probe-level …`
prints the class, the three numbers and the second burn's sense on its own line
beside the reason, and a plan's flight time, delta-v, peak, arc count and
clearance above it:

```
  full  feasible True  flight 35.00000 d, delta-v 105152.2 m/s, peak 2.9420 m/s2, 9 arcs, clearance 303 km, 250 ms
        class: None, transfer angle -, available -, climb -, second burn Accelerate
class: ShortWayGeometry, transfer angle 0.0998 rad, available -, climb -
class: Climb, transfer angle -, available 34552610 s, climb 34552610 s
```

The matrix's JSON gains `refusal` and `retryRefusal`, so a refused cell is
classified without parsing its reason. Phase 1 of [the route-options
plan](/production/route-options-plan.md) branches on
`CoastRefusal.BrakeDirection` (see [the second burn may
accelerate](#the-second-burn-may-accelerate)); Phase 2 branches on
`ShortWayGeometry` (see [the geometry seed](#the-geometry-seed)). The successful
short-way deceleration path is unchanged, and every plan the default path returns
is bit-identical.

# The geometry seed

A short-way geometry refusal is often a **timing** fault, not a route the
profile cannot fly. The coast's Lambert solve wants the target 0–180° ahead of
the departure point about the ecliptic pole; when the floor search's last probe
finds it behind, growing the duration by 20% does not move the target's phase
into the window any faster than the window arrives. Mars → Earth is the small
case: every probe to the 38.84 d growth cap is retrograde, while a trip from
about 54 d onward plots. Earth → Saturn is the large one: the next window is
years away and chasing it would be a long build with no plan to show.

The refusal path therefore runs one cheap scan, and only for this class:

* `ShortWayWindowScan` samples the target at **64** arrival dates across one
  target orbital period, starting one sample past the duration the search last
  asked for. The short arc is prograde when
  `Dot(Cross(departurePosition, targetPosition), Up) > 0`; a pair within
  `NearCollinearSine = 1e-3` of collinear is rejected. Each sample is one
  `ComputeState`; no plan is built.
* If the first window is inside the search's growth cap, the **same**
  `SearchFloor` bracket is seeded at the window duration times
  `GeometrySeedMargin = 1.05`, then grows, walks down, bisects and certifies as
  it always does. The 5% margin is measured: the crossing alone is not enough
  (54 d refuses for Mars → Earth, and the 55.96 d sample seeds 58.76 d, whose
  walk-down finds the 54.32 d floor). The cap is the growth loop's reach from
  the last requested duration — `max(estimate × 1.2, 1 s) × 1.2¹²` — so a
  window beyond it is reported rather than chased.
* If the window is beyond the cap, or the seeded search still refuses, the
  original refusal is returned unchanged with
  `TrajectoryPlan.NextWindowJulianDate` and
  `TrajectoryPlan.NextWindowKind = ShortWayGeometry`. A feasible plan carries
  `None`. The flight report says **next short-way window: &lt;date&gt;** beside
  the refusal; it does not promise a plan.

Measured at the epoch in the plain .NET harness, from the planet's conic parking
orbit:

| Route | Level | Seed | Coast floor | Δv | Arcs | Clearance |
|---|---:|---:|---:|---:|---:|---:|
| Mars → Earth | 0.3 g | 58.76 d | 54.32469 d | 97,157.7 m/s | 9 | 319 km |
| Neptune → Venus | 1 g | 198.06 d | 185.81001 d | 981,499.9 m/s | 8 | 303 km |

Earth → Saturn's next window is **2030-05-14 02:43** (1,276.67 d after the
epoch), beyond the 1,071.86 d cap, so its geometry refusal stands with the date.
The matrix flips five cells and leaves every existing plot at its old level and
floor; the flips, the remaining windows and the cap are in [the geometry
scan](/technical/planning-performance.md#the-geometry-scan-2026-11-27).

# The second burn may accelerate

A coast can arrive **slower** than the target's frame. That crossing does not
want a brake; it wants a second burn that adds speed, and the profile used to
refuse it with `CoastRefusal.BrakeDirection`. The refusal was never about the
arc type. The second burn already holds a **fixed inertial direction** the pin
solves, and `FiniteBurnArc` already supports a non-retrograde direction. The
refusal came from the **seed basin**: the pin starts the burn retrograde, and a
prograde answer lies outside the basin that seed opens.

The profile therefore has one automatic variant, and it changes two things:

* the pin's **start state**: the second burn is seeded **prograde**, along the
  arrival velocity, instead of retrograde; and
* the **deceleration guard**, the pin's test that the settled direction opposes
  the velocity the burn starts with, is suspended for that one build.

Everything else is the shipped profile. The trip is still burn–coast–burn with
the short break, the escape conic, the split's departure burn, the Lambert
coast, the planetocentric approach and the conic or hybrid capture. The variant
is built full-field, measured, and gated by the same 1 km / 1 m/s chain; its
clearance, peak and delta-v are the measured ones, and it takes no pin seed,
because a seed belongs to the deceleration basin.

The variant is **automatic, not a choice**. `PlanAtDuration` runs the default
build first; only a `BrakeDirection` refusal starts the variant, and only a
feasible variant replaces the refusal. `PlanFastest`, `Plan`, the floor search,
the window probes and the default `Build` never build it, so every successful
plan and every matrix cell is unchanged. It is not a player setting and never a
route row.

`TrajectoryPlan.SecondBurnSense` carries `Brake` or `Accelerate`. It is measured
from the direction the pin settled on against the velocity the burn starts with,
so the fixed direction stays the authority, and the arc's `IsRetrograde` agrees
with it (`false` when accelerating). The flight report uses it for the words
only: the drive row says **Second burn** and the phase label says `second burn`
when it accelerates, and both stay **Brake** / `brake` when it decelerates. A
station's terminal burn is still **Match**.

Measured at the epoch from Mercury's conic parking orbit at 0.3 g, both refused
with `BrakeDirection` before this change:

| Crossing | Flight time | Total Δv | Peak | Arcs | Clearance |
|---|---:|---:|---:|---:|---:|
| Mercury → Venus, 35 d | 35.00000 d | 105.152 km/s | 2.9420 m/s² | 9 | 303 km |
| Mercury → Earth, 60 d | 60.00000 d | 113.396 km/s | 2.9420 m/s² | 9 | 319 km |

# The floor after the pin

With the break gentle, the fast end is no longer set by an over-thrusting
break. `Plan()` searches for the shortest trip whose chain closes and whose
peak fits the drive, and the search now separates **finding** the floor from
**reporting** it. Every growth, walk-back and bisection probe runs through
`Build`'s fast mode: a fixed burn measures its commanded acceleration, a conic
coasts, and a quintic (the break) is measured against its own reference body.
The probe's burn is integrated at 128 samples instead of the final 512, delta-v
and clearance are not tracked, and the pinned brake/departure fixed point stops
on a loose tolerance. The candidate the search returns is **rebuilt at 512
samples with the full field** and certified before it leaves the planner; the
fast numbers are never reported. If the fast model was optimistic, the search
finishes with full-field builds seeded from the fast bracket.

The bracket is found by probing a little above the planner's kinematic estimate,
walking down in 15% steps to the first refused request, then bisecting to 0.05%
(or 30 s, whichever is larger), growing up to twelve 20% steps when the estimate
lands below the floor. A refused probe is retried 0.2% higher, because the
near-floor chain has narrow non-convergence holes; that retry is the search's
real resolution. Since step 3 the certified build retries a stalled brake pin,
so the fast answer certifies on the planner's **first** certificate in every
measured case: the .NET trace is `fast`, `probe 0`, `full 0`, `cert 1`, and Mars
pays one `pin retry` (12 → 24 passes) inside its certificate. The near-floor
basin is still noisy, but the search no longer spends a full-field continuation
on it; the remaining cost is the certified build itself, which is why the editor
is 1.8–3.05 s across the five cases and the .NET harness 0.21–0.38 s. The
coarser growth and 1% bisection the plan held in reserve were measured against
that and dropped, because they would move floors and save nothing
([step 4](/technical/planning-performance.md#step-4-the-bracket-was-not-needed-2026-11-20)).
The approach leg leaves the fast floors alone: every .NET floor is a seven-arc
trip whose brake starts outside the ceiling. The estimate is also shorter now
(the capture no longer contributes months), so the growth loop was widened from
five steps to twelve; at Uranus 0.3 g the five-step growth stopped at 40.3 days
and declared the trip infeasible while 40.95 days built.

Measured at the epoch (2026-11-15) from Gateway, conic capture. The floor is a
certified full-field plan; the editor's number is the one that ships:

| Target | Level | True floor | Peak | Total Δv | Just below | Why the shorter trip is refused |
|---|---|---|---:|---:|---|---|
| Mercury | 1 g | **3.67616 d** | 9.70 m/s² | 1,649.4 km/s | 2.0 d | below the split-aware floor; the climb and the burns cannot fit |
| Mercury | 0.3 g | **6.322 d** | 2.95 m/s² | 956.6 km/s | 4.0 d | below the split-aware floor |
| Mars | 1 g | **4.23343 d** | 9.70 m/s² | 1,929.2 km/s | 3.0 d | below the split-aware floor |
| Mars | 0.3 g | **7.16751 d** | 2.95 m/s² | 1,070.1 km/s | 5.0 d | below the split-aware floor |
| Jupiter | 1 g | **9.194 d** | 9.70 m/s² | 2,665.3 km/s | 6.0 d | below the split-aware floor |
| Jupiter | 0.3 g | **13.58298 d** | 2.95 m/s² | 2,133.8 km/s | 10.0 d | below the split-aware floor |
| Uranus | 1 g | **28.18209 d** | 9.70 m/s² | 2,483.4 km/s | 20.0 d | below the split-aware floor |
| Uranus | 0.3 g | **37.00540 d** | 2.95 m/s² | 2,004.9 km/s | 30.0 d | below the split-aware floor |

The floors are the editor's certified full-field plans, each at the 16 km/s grid
cap. They remain the fixed-duration anchors and the window's slow-end anchor; the
slider itself now **starts** at the full-blast minimum
([ADR-025](/decisions/adr-025-full-blast-route.md)): Mercury 1 g 3.22822 d,
Venus 0.3 g 3.93440, Mars 1 g 3.71822, Mars 0.3 g 6.66965 and Jupiter 0.3 g
12.71122. The right ends stay three times the **coast** floor: **11.03 d**
(Mercury 1 g), **18.97** (Mercury 0.3 g), **12.70** (Mars 1 g), **21.50** (Mars
0.3 g), **27.58** (Jupiter 1 g), **40.75** (Jupiter 0.3 g), **84.55** (Uranus
1 g) and **111.02** (Uranus 0.3 g). The near-floor basin is still noisy; the
certificate retry and the departure-solve restart keep the cold and seeded
answers together. The divergence's measurement is in [planning
performance](/technical/planning-performance.md#the-runtime-divergence-is-a-property-not-a-bug).

The near-floor basin is still a set of **needles**, not a boundary: the certified
build can close a duration just below the advertised floor while a fast probe
refuses it, so the search is conservative. The cache and the background retime
keep that cost off the frame ([planning
performance](/technical/planning-performance.md#step-1-the-builds-own-cost-2026-11-20)).

The floor search also requires the chain to be **closed**: a plan whose peak
fits but whose brake misses the capture entry is not flyable. The near-floor
trips amplify the brake solve's forward/backward mismatch, so the shortest
plan that fits the peak can end the brake hundreds of thousands of kilometres
from the entry; the planner reports that as a trip time too short for the
profile instead of handing it to the autopilot. The gate is a kilometre of
position and a metre per second of velocity: the 14.1- and 16-day trips close to
centimetres to tens of metres, the 7.16751 d Mars floor's worst seam is 284.7 m
and 3.4 × 10⁻² m/s (Mercury 1 g's floor 208.9 m), and a broken brake misses by
thousands of kilometres. The 14.1 d flight arrives inside the test's 10 m /
0.1 m/s bound.

The departure solve itself now stops on the brake's own physical mismatch (1e-6 m/s
at the brake's start) rather than the old `required.SqrMagnitude > 1e-18`, which
a real brake can never satisfy. The fixed 12-pass outer loop and the three
settle passes became a convergence loop plus up to three settles only while the
fixed point is still drifting; the final brake and arcs still close to better
than a few metres and 2 × 10⁻⁴ m/s on the tested trips. The Newton Jacobian is
reused for one iteration, and the coast's propagator correction gets sixteen
iterations so the long, low-level burns still close.

The preview's floor plan and trip-time window are cached per departure date,
target, burn level, and arrival style in `FlightSession`. A repeat
selection reuses the plan and the window; a changed departure date (or a
teleport/place) drops the cache. A slider retime is one full-field
`PlanAtDuration` build; it runs on a latest-wins background worker so the handle
never blocks the frame, and every published preview is that full-field plan.
[Planning performance](/technical/planning-performance.md) records the two-tier
boundary, the screen, the cache, and the measured timings.

A plan rejected for exceeding the drive now carries an `InfeasibleReason`
naming the arc and the thrust it needs, for example *"the departure break
needs 10.2 m/s², above the 10.0 m/s² drive"*. The nav computer's flight panel
shows it in its `Note` row, and the details panel shows it beside the
"Plan infeasible" route button, so a rejection names its cause rather than
reporting only that the plan is infeasible.

# How it was cut

Two stages, both part of the same implementation:

**Stage A — the reference coast.** Add the Lambert solver and build a trip as a
quintic departure retargeted to the Lambert's `v₁`, a heliocentric `ConicArc`
coast, and the existing conic/hybrid capture. This was first exposed as a
retired plain-coast profile; it is now the profile's private reference skeleton.

**Stage B — the burns.** Add the departure fixed burn and the fixed-thrust
brake, stitch the arcs, and expose the burn level and the trip time. This is the
shipped route, with no impulse at the target's sphere of influence. Because a burn along the velocity can only change
the speed, the brake's thrust direction is the change the chain needs and
opposes the arrival velocity, not an anti-velocity direction. The first cut
placed the departure burn backwards from the coast and followed the
heliocentric velocity; the pinned-break follow-up replaced that with a forward
solve to a radial ceiling pin; the physical-departure follow-up replaced the pin
with the short prograde break and the escape conic, and the burn's start is now
the conic's ceiling state. The nav-computer control landed in the plan's fourth
step.

# Not in the first cut

- **Multi-rev coasts.** `OrbitMath.SolveKepler` wraps the mean anomaly to one
  revolution and `ConicArc` assumes a single pass, so a multi-rev Lambert would
  collapse silently. Exclude it until both are extended.
- **A porkchop plot.** A departure-date heat map is the natural second control
  and the next follow-up, not part of the first flyable profile.
- **Optimal control.** A shooting or indirect solver that minimises propellant
  remains the eventual answer ([ADR-006](/decisions/adr-006-quintic-plan.md)).
- **Burning across a sphere of influence.** *Supported, not excluded.* The first
  cut refused a burn that crossed the SOI because each two-body model stops at
  the boundary and the reference-body handover would sit where both models are
  about half wrong. `FiniteBurnArc` now integrates a fixed burn through the
  summed field, so one arc crosses; splitting the burn at the SOI is the option
  that stays refused. See
  [full-field burns and the powered-leg floor](/simulation/powered-leg-floor.md).

# Settled choices

- **Default profile.** Burn–coast–burn is the only profile; the powered quintic
  cruise and the plain Lambert coast are retired.
- **Control units.** A trip time, matching the existing slider. Time is the
  simpler control, and its window runs from the full-blast minimum
  ([ADR-025](/decisions/adr-025-full-blast-route.md)) to three times the
  **coast** floor. The right-hand end is probed from what the planner accepts,
  not taken as three times the minimum: a long short-way transfer sweeps past
  180°, and a slow coast would need an acceleration rather than a brake.
- **The physical departure.** The break is a short commanded-level burn to the
  parking radius on the ship's own prograde tangent at the planetocentric escape
  speed. A ballistic conic carries that state to the handover ceiling — parabolic
  when the trip allows it, hyperbolic when it does not — and the departure burn
  starts at the conic's ceiling state. Its thrust direction and duration are the
  solve's free variables, not an escape ray; the direction the ship arrived with
  has no relation to the transfer, so the break follows the ship's own orbital
  direction and the burn supplies the aimed departure. The band, the arrival
  endpoint, and the full-field integration are in
  [full-field burns and the powered-leg floor](/simulation/powered-leg-floor.md).
- **Brake and capture split.** The brake spends only the coast's handover and
  hands the capture chain its entry state with no impulse; the split is not
  optimised. The brake's thrust direction follows the change the chain needs
  rather than the velocity alone, because a purely anti-velocity burn cannot
  close the seam.
- **The arrival entry radius.** The brake ends at the arrival handover band's
  floor, raised to the conic parking radius where the floor is deeper than the
  chain's own periapsis, and the capture chain is built from that radius. The
  fall is minutes instead of months (Uranus 1 g: 31 min against 117.13 days) and
  the entry speed is still the per-plan `EntrySpeedMps` — 5 km/s by default —
  because the brake-produced residual is the next decision.
- **Slow crossings.** A coast that arrives slower than the target's frame needs
  an acceleration rather than a brake, so those trip times are rejected. The
  trip-time slider covers the rest of the trade: a longer crossing is slower and
  cheaper.
