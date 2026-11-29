# Handoff

**No active handoff (2026-11-29).** The spiral departure and powered route plan
is complete on the local `work/spiral-route` branch, waiting for the person's
test. It adds the prograde spiral on the `Thrust`
refusal with no 1 g gate, the **Powered** route row at the time on screen, the
**Sprint** row at the nav computer's minimum, and the 112-row acceptance table
in [Planning performance](Docs/technical/planning-performance.md#the-powered-route-table-2026-11-29).

Verification on the final tree: `PYTHON=$PWD/.venv/bin/python tools/check.sh
--fast` passed the OKF bundle, catalogue and generator gates, and the tooling
suite; `tools/dotnet-bench.sh --matrix --runs 1` reports **40 plots / 16
refusals**.

Start from [the plan](Docs/production/spiral-route-plan.md),
[the powered route](Docs/simulation/powered-route.md),
[ADR-031](Docs/decisions/adr-031-spiral-and-powered-route.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
