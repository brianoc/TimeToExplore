# Handoff

**No active handoff (2026-11-29).** The departure choice is merged to `main`
locally and not pushed, waiting for the person's test. The route list is
**Ballistic / Spiral / Next window**; `Auto` is the default, a click forces a
departure at the trip time on screen, and a second click clears it.

Verification on the merged tree: `PYTHON=$PWD/.venv/bin/python tools/check.sh`
passed the EditMode and PlayMode suites with 0 failed and 0 skipped, and the
capture wrote the three-row route list.

Start from [the flight session](Docs/technical/flight-session.md#the-route-list),
[ADR-032](Docs/decisions/adr-032-departure-choice.md),
[the spiral departure](Docs/simulation/spiral-departure.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
