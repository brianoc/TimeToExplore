# Handoff

**No active handoff (2026-11-28).** The route options plan is complete on the
local `work/route-options` branch, unmerged and unpushed, waiting for the
person's test. It adds typed coast refusals, an accelerating second burn, the
short-way window seed and next-window report, the powered giant-planet climb,
and the fastest / cheapest / next-window route list. The long-way branch was
measured and rejected at the 0.05 AU solar floor.

Verification on the final tree: a bare `tools/check.sh` passed (EditMode and
PlayMode, 0 failed, 0 skipped); `tools/dotnet-bench.sh --matrix --runs 3`
reports **39 plots / 17 refusals**, with every earlier plot unchanged;
`tools/bench.sh` shows no plot regression beyond the instrument's noise.

Start from [the plan](Docs/production/route-options-plan.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
