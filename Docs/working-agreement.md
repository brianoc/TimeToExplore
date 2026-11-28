---
type: Guide
title: Working agreement
description: The rules that apply in every session, and where work happens.
tags: [process, agents, git, worktrees, documentation, testing, handoff, review]
status: active
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T23:20:00Z }
---

# Working agreement

1. **Do all work in a linked worktree; `main` is for merging and testing.**
   Start every task — code, docs, or tools — in a git worktree on a
   `work/<slug>` branch before the first edit. The main checkout is what the
   person testing the game has open, so it takes merges of finished work and
   nothing else: no direct commits, no imports, no batch runs, no generated
   artefacts. A branch is finished when its step commit is in, the gate that
   covers it is green, and it has merged; then remove its worktree. Resolving a
   merge is the one job done on `main`.
2. **Update the docs as changes happen.** Keep the affected concepts and
   `Docs/log.md` current. Do not record a test count in the bundle: it drifts,
   so report the command and its result instead.
3. **Add tests for every new feature or piece of work.** Extend the Unity
   EditMode or PlayMode suite (or `tools/validate_catalogue.py`), then run the
   gate that covers the change (`tools/check.sh --changed`). A small
   branch merges on that gate. A bare `tools/check.sh` is for a substantial
   merge — planner maths, the scene, the assembly layout, or a change across
   areas — not for every merge.
4. **Keep the handoff live while a plan is in progress, and clear it when the
   plan is done.** The repository-root `HANDOFF.md` is a session handoff, not a
   historic log and not a source of design truth:

   * When you start a multi-step plan, replace it with the current state: what
     is done, what is next, the exact commands that verify the work, and the
     traps that would cost the next session time.
   * Update it as each step lands, in the same commit as that step.
   * Point to the concept docs and ADRs for reasoning. Do not restate design in
     the handoff or let it override the bundle.
   * When the plan is complete, clear it back to a short "no active handoff"
     stub in the same commit as the final step. History belongs in
     `Docs/log.md`; reasoning belongs in the concepts and ADRs.
5. **Show the result before you call it done.** Finish a task with evidence in
   the chat: screenshots of the visible change, or a short video when motion or
   interaction is what changed. A visual result the person asking cannot see is
   not finished. A plan may explicitly waive this when it changes no visible
   behaviour.
6. **Push `main` only once the person testing has confirmed the result.** Reviews
   do not arrive in merge order: publish what has been confirmed, leave the rest
   queued, and keep the `work/*` branches local.
7. **Run multi-step work as a caretaker with one sub-agent per step, and commit
   each step.** The caretaker keeps `HANDOFF.md` live and dispatches one
   self-contained sub-agent per step, in order. A step is not done until its
   code, tests, concept updates, `Docs/log.md` entry, and handoff update are in
   **one commit** and the tree is clean. Do not start the next step until the
   previous commit is in. Stop after two failures on the same step, leaving the
   failure and last command in the handoff, and stop for any design decision
   the notes do not settle.
8. **Every commit passes a review before it exists.** When the tree is staged
   and its gate is green, dispatch a **reviewer sub-agent with fresh context**
   to read the staged diff. It finds; it does not edit. Resolve each finding —
   fixed, declined with a reason, or deferred to a named follow-up. A fix that
   changes behaviour, a test, or a doc claim re-runs the narrowest gate that
   covers it and goes back to the reviewer on the new diff. Fold the fixes into
   the same commit and record the outcome as a `Review:` line in the message.
   Only a merge of already-reviewed commits and
   a revert are exempt. The caretaker in rule 7 checks for that line before the
   next step starts. Details: [Code review](/technical/code-review.md).

Details: [Working in a worktree](/technical/worktrees.md) for the setup, the
merge hotspots, and cleanup; [Code review](/technical/code-review.md) for the
reviewer's brief, the dispositions, and the `Review:` line; [Testing and
verification](/technical/testing.md) for the commands. The full working rules
are in `AGENTS.md`.
