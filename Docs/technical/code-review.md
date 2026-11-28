---
type: Guide
title: Code review
description: Rule 8 in practice — every non-merge commit carries a review from a fresh-context reviewer before it exists, and the implementer resolves each finding or says why not.
tags: [technical, process, review, agents, git]
status: active
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T23:20:00Z }
---

# Code review

This is rule 8 of [the working agreement](/working-agreement.md). The gate
answers "does it still pass?"; the review answers "is this the right change?".
A green gate on a wrong change is the failure this rule exists to catch.

## The review happens before the commit

The reviewer reads the staged diff, and the fixes fold into the same commit.
Three reasons:

- The one-commit-per-step rule in rule 7 stays intact.
- A reviewed-as-wrong commit never exists on the branch.
- The history records one reviewed change, not a change and its correction.

Reviewing after the fact and patching in a second commit is not the rule. A
follow-up commit leaves the original on the branch and doubles the history for
one step.

## The loop

1. Finish the work, then run the gate that covers it. Do not review a tree that
   has not passed.
2. Stage everything (`git add -A`). The reviewer must see the whole change —
   code, tests, concept updates, `Docs/log.md`, and the handoff — not a subset.
3. Dispatch a **reviewer sub-agent** with fresh context. It is not the
   implementer's conversation, it does not edit, and it has one job: read the
   staged diff and the documents that constrain it.
4. The reviewer returns a short numbered list. Each finding carries a severity
   (**blocking**, **should-fix**, **nit**), a `file:line`, the claim, and the
   smallest fix it would accept.
5. The implementer resolves every finding: **fixed**, **declined** with a
   reason, or **deferred** to a named follow-up. Nothing is dropped silently.
   Fixes fold into the staged tree.
6. If a fix changed something a gate covers, re-run the **narrowest gate that
   covers the change**, not the one the step ran. A docs or wording fix needs
   `--fast`; a fix one fixture covers needs `--filter <ClassName>`, with
   `--tests playmode` when the fixture is PlayMode; code needs every category
   `--changed` maps the file to — `--tests core,flight` for a Core file. A
   review round never runs wider than the fix needs, and never reaches the bare
   run — that stays for a substantial merge (rule 3 of
   [the working agreement](/working-agreement.md)).
7. A fix that changes behaviour, a test, or a doc claim goes back to the
   reviewer on the new staged diff. When in doubt, send it back. If that round
   still finds a **blocking** or **should-fix** problem, stop for the person.
   Nits are fixed or declined with a reason.
8. Commit with the `Review:` line described below.

## The reviewer's brief

Give the reviewer this, filled in. Keep it self-contained: the sub-agent starts
with no context from the implementing session.

```text
You are reviewing a staged change in <worktree path> on branch <branch>.
It implements: <one-sentence step>.
Read: git diff --cached, the plan or design note that describes it, and the
concepts the change edits.
Do not edit files. Do not commit. Return findings only.
Rules:
- At most eight findings, ordered by severity.
- Each finding: severity, file:line, the claim, the smallest fix you would accept.
- Judge the change against its stated intent, not against what you would have built.
- If a finding is personal taste, mark it nit.
```

The reviewer checks:

- **Correctness.** Does the diff do what the step says, including the edge cases
  the step names?
- **Tests.** Does a test fail if the behaviour breaks, or does it only assert
  what the code already does?
- **Docs.** Do the concept, log entry, and handoff match the code as committed?
  A claim the diff does not support is a finding.
- **Seams.** Input still goes through `PlayerControls` and `UiInput`; the
  assembly direction still holds (see [ADR-012](/decisions/adr-012-assembly-layout.md)).
- **Dead weight.** Leftover code, a flag with one value, a comment that restates
  the line below it.
- **Consistency.** Naming, structure, and style match the neighbouring code.

## Dispositions and the `Review:` line

The commit message carries one line. It is the record of the review; the
findings themselves stay in the session.

```text
Review: no findings
Review: 4 findings — 3 fixed; 1 declined (the label is drawn, not measured)
Review: 2 findings — 1 fixed; 1 deferred to work/route-options phase 2
```

A finding is **blocking** when it is one of these:

- a correctness bug, or a case the step names that the change mishandles;
- a test that cannot fail when the behaviour breaks;
- a doc, log entry, or commit claim the diff does not support;
- an input-seam or assembly-direction violation;
- a change that does something other than the step, without saying so.

A blocking finding is fixed or the commit does not happen. Everything else is a
judgement call the implementer may decline with a reason. Declining a blocking
finding is not an option; take the disagreement to the person.

## Exemptions

Two, and only two:

- a merge commit of a branch whose commits were each reviewed;
- a revert of a reviewed commit.

Everything else gets a review, including a one-line docs fix. The review is
cheap and the failure mode is not.

## The caretaker's part

The caretaker in rule 7 does not re-review; it checks that the step did.

- After each step commit, read the commit message and confirm the `Review:` line
  is there.
- If a step is substantial, read the declined items. A declined blocking
  finding, or a missing `Review:` line, means the step is not done: send it back
  to the same sub-agent rather than dispatching the next step.
- Count that against the two-failure stop in rule 7. Two rounds of review that
  do not settle a step stop the run for a human.

## Enforcement

`tools/install_git_hooks.sh` points `core.hooksPath` at `.githooks`. The
`commit-msg` hook refuses any non-merge commit without a `Review:` line, so the
rule holds for a session that forgets it. The setting lives in the repository
config, which every worktree shares, so one install covers the checkout and all
its worktrees.

`git commit --no-verify` bypasses the hook. That bypass is the signal: it means
a commit landed without a review and the person should know.

## Cost

One extra sub-agent call, and a second when a fix changes behaviour, a test, or
a doc claim; usually one fix round per commit. The reviewer is bounded to eight
findings, so it stays faster than the work it checks. On a docs-only change it
usually returns nothing, and the loop costs one call. The re-gate is the
cheapest one that covers the fix, so a round usually costs a fixture rather
than the suite.
