#!/bin/sh
# Point this repository at the committed hooks in .githooks.
# Run once per clone; git shares the setting across worktrees.
set -eu

root=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
cd "$root"

chmod +x .githooks/commit-msg
git config core.hooksPath .githooks
echo "core.hooksPath = $(git config core.hooksPath)"
