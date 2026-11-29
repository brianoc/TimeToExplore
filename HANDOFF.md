# Handoff

**No active handoff (2026-11-29).** The departure choice is implemented on the
local `work/departure-choice` branch, staged for review; the plan is done in this
commit and the evidence is in its report and
[Docs/log.md](Docs/log.md). The route list is **Ballistic / Spiral / Next
window**, `Auto` is the default, a click forces a departure at the trip time on
screen, and a second click clears it.

Verification: `PYTHON=$PWD/.venv/bin/python tools/check.sh --changed --deep` passed
the fast gates and the flight, deep, presentation, smoke and playmode categories
with 0 failed and 0 skipped; the review fixes re-ran `--fast` and the
`FlightSessionTests` and `SolarSystemHudTests` fixtures, all 0 failed and
0 skipped.

Start from [the flight session](Docs/technical/flight-session.md#the-route-list),
[ADR-032](Docs/decisions/adr-032-departure-choice.md),
[the spiral departure](Docs/simulation/spiral-departure.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
