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
  planner now burns prograde at the plan's level until the specific energy
  reaches the split's `v∞²/2`, then coasts a two-body conic to the `1.02 × SOI`
  handover. The burn-to-ceiling climb, the 1 g gate and `DepartureClimb.Powered`
  are gone. `UseSpiralDeparture` is the test seam; the report says **Spiral
  departure**. Concept: [The spiral departure](Docs/simulation/spiral-departure.md).
  The superseded climb stays in `Docs/simulation/powered-climb.md`.
- The plan, its front-loaded decisions, the index link and the log entry are on
  `main`.

## Next

**Phase 2 — the powered route.** Add the brachistochrone-with-coast as a
`RouteKind.Powered` row at the current default plan's trip time: accelerate
along the line of sight, coast, decelerate, then the existing capture. The
default plot and selection do not move. Then Phase 3 (the sprint, optional) and
Phase 4 (the table, `ADR-031`, and clearing this handoff).

**Carry this into Phase 2 and the person's decision:** the no-gate decision
re-baselined **23 non-Jupiter 0.3 g cells** (Venus 5, Saturn 6, Uranus 5,
Neptune 7) that used to refuse at 0.3 g and plot on the 1 g retry. Their 1 g
plans are unchanged and still available; the matrix now publishes the 0.3 g
spiral plan. "No 1 g gate" and "every non-Jupiter cell unchanged" cannot both
hold; the no-gate decision won. A gate can be reinstated later.

## Phase 1 measurements

| Case | Before | After |
|---|---|---|
| Matrix, `tools/dotnet-bench.sh --matrix --runs 1` | **39 plots / 17 refusals** | **40 / 16** |
| Jupiter → Mercury, `PlanFastest` | 7.704265841748565 d / 3,432,977.7 m/s at 1 g | **47.41732587991282 d / 1,998,843.9 m/s at 0.3 g** |
| Jupiter → Venus, `PlanFastest` | 45.52876395592466 d / 1,994,305.3 m/s at 1 g | **24.46554863732308 d / 2,819,626.0 m/s at 0.3 g** |
| Jupiter → Earth, `PlanFastest` | 85.47083062771708 d / 1,978,828.8 m/s at 1 g | **24.67356869438663 d / 2,872,478.5 m/s at 0.3 g** |
| Jupiter → Earth, 200 d at 1 g probe | 1,936,522.2 m/s, 8 arcs | **95,853.6 m/s, 9 arcs** (spiral 1,966.2 s / 19.1 km/s, coast 34.06 d) |
| Jupiter → Earth, 200 d at 0.3 g probe | refused `Thrust` | **104,125.6 m/s, 9 arcs** (spiral 7,393.8 s / 21.8 km/s) |

Jupiter → Mars is the one other Jupiter cell that flipped: refused before, now
**62.11637759767473 d / 452,153.4 m/s at 0.3 g**. Jupiter → Saturn and Uranus
moved from `ShortWayGeometry` to `TimeBudget` at both levels (the spiral's
167.55883 d is binding, and their next-window dates are gone); Neptune keeps
`ShortWayGeometry`.

**The 23 non-Jupiter cells** that used to refuse at 0.3 g and plot on the 1 g
retry now plot at 0.3 g. Examples: Venus → Mercury **2.56155 → 4.05239 d**,
Uranus → Jupiter **20.89908 → 37.09614 d**, Neptune → Jupiter **30.60371 →
54.45875 d**, Saturn → Uranus **69.65657 → 35.81598 d**. Their 1 g plans are
unchanged.

## Verify

- Phase 1 gate: `PYTHON=$PWD/.venv/bin/python tools/check.sh --changed --deep`
  — passed every selected category with 0 failed and 0 skipped.
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1`
- 200 d probes: `tools/dotnet-bench.sh --probe-from Jupiter --probe-to Earth
  --probe-days 200 --probe-level 1` (and `--probe-level 0.3`)
- Spiral anchor: `tools/dotnet-bench.sh --spiral-stop`

## Traps

- The spiral stops on an **energy**, not a radius; the conic starts from that
  state. The 0.3 g stop is higher and slower. The stop uses a monotone `a ×
  speed` correction plus a short bisection, so the accepted duration is always
  at or above the target.
- The **34 d SOI coast** means the heliocentric leg starts at the exit, not the
  burn. The plan keeps the existing departure date.
- The spiral **cache key includes `v∞`**: a spiral for one excess must never be
  read for another.
- The split's rank cost for a spiral is `a × BreakSeconds`, not the coast.
- A refused coast floor on a body whose local gravity exceeds the drive is
  retried once with the measured spiral climb (34 d) added to the seed; a body
  whose first search plots never pays it.
- **The no-gate decision moved 23 non-Jupiter 0.3 g cells** to the spiral. A
  non-Jupiter plan the break can lift keeps the ballistic departure, and the 1 g
  plans are unchanged; `ADriveThatCanLiftKeepsTheBallisticDeparture`,
  `AStationDepartureKeepsTheBallisticClimb` and the Venus → Mercury
  0.3 g/1 g test pin that boundary.
- A fourth route row changes the panel height and the layout tests (Phase 2).
