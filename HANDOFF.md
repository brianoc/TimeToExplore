# Handoff

**No active handoff (2026-11-28).** The route options plan is merged to `main`
locally and not pushed, waiting for the person's test. It adds typed coast
refusals, an accelerating second burn, the short-way window seed and
next-window report, the powered giant-planet climb, and the fastest / cheapest
/ next-window route list. The long-way branch was measured and rejected at the
0.05 AU solar floor.

Verification: on the branch, a bare `tools/check.sh` passed, the `--matrix
--runs 3` run reports **39 plots / 17 refusals** with every earlier plot
unchanged, and `tools/bench.sh` shows no plot regression beyond the
instrument's noise. On the merged tree, the flight, deep, presentation, smoke
and playmode suites passed with 0 failed and 0 skipped, and `tools/check.sh
--fast` is clean.

Start from [the plan](Docs/production/route-options-plan.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
