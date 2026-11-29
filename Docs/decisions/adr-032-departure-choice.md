---
type: Decision Record
title: "ADR-032: the departure choice"
description: "Replace the Fastest, Cheapest, Powered and Sprint rows with the two departures, Ballistic and Spiral, plus the display-only next window; make Auto the default, a click force a model at the trip time on screen, and a second click clear it. Removes the Powered and Sprint rows while their builders remain the measurement family."
tags: [decision, simulation, navigation, departure, spiral, ballistic, routes, ui]
status: accepted
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-29T12:00:00Z }
---

# Context

The route list had grown to five rows: **Fastest**, **Cheapest**, **Powered**,
**Sprint**, and **Next window**. Three of them were slider presets dressed as
plans. Fastest duplicated the plot; Cheapest was the slider's slow end; Sprint
was the nav minimum the plot had already solved. Only Powered was a distinct
plan, and its own row sat beside a departure that the player could not choose at
all. The spiral departure ([ADR-031](/decisions/adr-031-spiral-and-powered-route.md))
was a fallback the planner took on a `Thrust` refusal, never a decision.

The player's real question at a plotted trip time is how to leave the parking
orbit. The row list answered a different question — which plan to compare — and
the two departures were tangled into it.

# Decision

1. **The list is the departure choice.** `RouteKind` becomes `Ballistic`,
   `Spiral`, `NextWindow`, and `RouteOptions` returns exactly those three rows on
   every plotted crossing. The next-window row stays display only. The arrival
   pair (`Conic` / `x g burn`) and the two sliders do not move.

2. **`DepartureModel` is the planner setting.** `Auto` is the default and the
   shipped rule: the ballistic break first, and the spiral only after a `Thrust`
   refusal when the drive is weaker than the local gravity at the parking radius.
   `Ballistic` never builds the spiral, so the break's `Thrust` refusal stands.
   `Spiral` tries the spiral first at every body, bypassing the local-gravity
   test, and a spiral that cannot be built refuses rather than falling back to
   the break. The departure-split search keeps its ballistic-then-spiral rule.
   `UseSpiralDeparture` stays the test seam.

3. **A row click forces a model at the trip time on screen.** Selecting the
   other departure sets the model, clears the window and retime caches, and
   queues a `PreviewKind.Route` build at `Preview.FlightTimeSeconds`. The build
   solves its own window under the forced model. A forced departure that cannot
   fly that time refuses; the trip time is never clamped to the window the force
   created. Selecting the selected row with `Auto` in force does nothing;
   selecting it while a model is forced clears back to `Auto` and rebuilds, and
   the selected row clears even when a refused plan made the list unselectable,
   so a force can always be undone. A fresh plot resets the model to `Auto`: the
   override belongs to the preview that was on screen and does not outlive it.
   Rebuilds and retimes keep it.

4. **The selected row is the departure the plan actually flew.** A plan is
   spiral when it has a `Climb` arc, ballistic otherwise. A plot, a route build,
   a retime and a rebuild all reselect that row, so the gold row, the drawn
   route, the report and `Begin` always agree. A refused route build or rebuild
   keeps the previous preview, records the failure, puts the refused plan and its
   class on the row that asked, returns the highlight to the plan on screen, and
   reverts `DepartureModel` to the one that built that plan. The screen and the
   model therefore agree and `Begin` stays possible.

5. **The model is part of the preview's identity.** `PreviewRequest` and
   `CompletedPreview` carry the model they were built under, and
   `CanFlyPreview` refuses a preview whose model differs from the planner's
   current one. The departure model is part of the window and retime cache keys:
   a model change still clears the caches, and a build that was already running
   when the model changed cannot publish its old-model window into the new
   model's slot or be read by a later build.

6. **The Powered and Sprint rows are removed; their builders stay.** The list
   no longer selects `PlanPowered` or `PlanSprint`, and the retime, rebuild and
   prefetch plumbing no longer branches on `RouteFamily.Powered` or `Sprint`.
   The two builders remain the measurement family for the 112-row table and
   their plan-level tests, and `RouteFamily` keeps the slots for their cache
   geometry.

7. **The HUD says which rule is in force.** The heading is
   `DEPARTURE  ·  auto` while `Auto` is in force and
   `DEPARTURE  ·  choose one` after a row is forced. A built row shows the
   flight time, delta-v and dates; an unbuilt one shows `Select` and
   `the same trip, ballistic climb` or `spiral climb`; a pending build shows
   `Building…`; a refused forced model shows `Refused · <class>`.

# Alternatives considered

**Keep the five rows and add the departures beside them.** Rejected: seven rows
on a panel that already grew to fit the list, and the presets still duplicated
the slider. The Fastest row was the plot, Cheapest was the slow end, and Sprint
was the window minimum; only the departure is a choice the controls cannot make.

**One departure row that toggles.** Rejected: one row is one plan, and the
choice is between two plans. Two rows show both at once, and the unselected row
is the offer.

**Keep the forced departure across plots.** Rejected: the force is a choice
about the trip on screen, not a new default like the arrival style. Keeping it
would start the next plot under a model the player did not choose for that trip,
and a re-plot that refuses under the force would leave the new screen stuck. A
fresh plot returns to `Auto`; rebuilds and retimes keep the force.

**Clamp the trip time to the forced model's window.** Rejected: a forced
departure that cannot fly the trip time must refuse and say why. Silently moving
the trip would change the plan the player was comparing.

**Remove `PlanPowered` and `PlanSprint` with the rows.** Rejected: they are the
measurement instrument behind the 112-row table and the docs' numbers. Their
plan-level tests keep passing; only the session's row plumbing is gone.

# Consequences

**The default plan, selection and camera do not move.** A fresh plot still
publishes the start trip, eight slider steps above the window minimum, and
selects the departure it flew — ballistic at Gateway to Mars, spiral at Jupiter.
A player who ignores the list sees the same plan, cost and camera as before.

**A forced spiral where the break works is a real departure.** Measured at the
epoch, the break's own minimum for `Mars → Earth` at 0.3 g is **6.58733 d** and
the forced spiral's is **6.21264 d**; `Gateway → Mars` at 0.3 g is
**6.66965 d** ballistic and **6.19739 d** on the spiral. At the break's trip
time the forced spiral keeps that time and flies the climb instead.

**A forced ballistic at Jupiter refuses.** The spiral plan stays on screen with
`Refused · Thrust` on the ballistic row, the model returns to `Auto`, and the
gold row clears so `Begin` can fly the drawn spiral. A model change that is not
published — the defensive case — still makes `CanFlyPreview` refuse the stale
plan.

**The plane is one build.** A forced departure queues one route build and solves
its own window. The plot still builds only the departure it publishes, so
`RouteBuilds` stays at zero until the player asks.

**Tests and docs move with it.** `TripPlannerTests` pins the model rules and the
three rows; `FlightSessionTests` pins the effective selection, the same-time
rebuild, click-to-clear, the refusal path and the model-mismatch refusal;
`SolarSystemHudTests` pins the heading and the row labels, and
`RouteListCaptureTests` captures the three-row list. The concepts
[the flight session](/technical/flight-session.md#the-route-list),
[the spiral departure](/simulation/spiral-departure.md),
[the powered route](/simulation/powered-route.md) and
[the flight model](/simulation/flight-model.md) are updated, and ADR-031 is
superseded in part.

# Acceptance

`PYTHON=$PWD/.venv/bin/python tools/check.sh --changed --deep` covers the
planner, the session, the HUD and the suites. `tools/dotnet-bench.sh --matrix`
stays at **40 plots / 16 refusals** and the 112-row builder table does not move.
