#!/usr/bin/env bash
#
# Run the route planner benchmark on a plain .NET host.
#
# The harness compiles the same Core and Simulation sources the Editor uses,
# with a tiny UnityEngine shim, so its numbers show the runtime without the
# Unity Editor process. It writes the same phase shape as tools/bench.sh.
#
#   tools/dotnet-bench.sh
#   tools/dotnet-bench.sh -c Debug --out build/dotnet-bench-debug.json
#   tools/dotnet-bench.sh --micro
#   tools/dotnet-bench.sh --matrix
#   tools/dotnet-bench.sh --powered
#   tools/dotnet-bench.sh --powered-seam
#   tools/dotnet-bench.sh --powered --powered-plan false
#   tools/dotnet-bench.sh --powered --powered-from Jupiter --powered-to Mars \
#       --powered-level 0.3
#   tools/dotnet-bench.sh --spiral-stop
#   tools/dotnet-bench.sh --probe-from Jupiter --probe-to Earth --probe-days 400 \
#       --probe-level 1
#   tools/dotnet-bench.sh --probe-from Jupiter --probe-to Earth --probe-days 400 \
#       --probe-level 1 --probe-trace
#
# The configuration defaults to Release. Debug builds the same sources with
# optimisation disabled, to compare against the Editor's debug-built
# assemblies. --micro runs the small numeric probe instead of the routes.
# --matrix plots every major planet from every other one and writes
# build/plot-matrix.json and build/plot-matrix.md; --runs sets the measured
# repeats (default 3) and --markdown sets the table path. --probe builds one
# fixed-duration coast and full plan and prints their refusal class and
# diagnostics; --probe-trace adds the planner's trace, including the break's
# duration and how many parking-orbit turns it sweeps.
#
# --powered compares every ordered planet pair at 0.3 g and 1 g and writes
# build/powered-comparison-final.json and build/powered-comparison-final.md:
# today's PlanFastest verdict, the shipped or ideal spiral + coast at today's
# time, the ideal sprint, and a conservative verdict. --powered-plan false (or
# --powered-dry-run) writes the same 112-row skeleton without planning anything,
# and --powered-from/--powered-to/--powered-level narrow the run to one row.
# --powered-seam builds TripPlanner.PlanPowered at a sweep of trip times for
# every crossing the ballistic matrix refuses on short-way geometry, and writes
# build/powered-seam-probe.json and .md. It claims no route.
# --powered-seam-from, --powered-seam-to and --powered-seam-multiples narrow the
# run; --powered-seam-trace prints the planner's trace.
# --spiral-stop integrates the prograde spiral at Jupiter to v∞ = 16 km/s and
# prints its duration and delta-v, the Phase 1 anchor.
#
# Environment overrides:
#   DOTNET          dotnet executable (default: dotnet)
#   DOTNET_*        runtime JIT switches are passed through by the host, e.g.
#                   DOTNET_TieredCompilation=0 or DOTNET_TieredPGO=0

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

DOTNET="${DOTNET:-dotnet}"
OUT="build/dotnet-bench.json"
OUT_SET=""
MARKDOWN="build/plot-matrix.md"
MARKDOWN_SET=""
CONFIG="Release"
MODE=""
RUNS="3"
PROBE_ARGS=()
POWERED_ARGS=()
SEAM_ARGS=()
while [[ $# -gt 0 ]]; do
    case "$1" in
        --out)
            OUT="${2:?--out needs a path}"
            OUT_SET="1"
            shift 2
            ;;
        --markdown)
            MARKDOWN="${2:?--markdown needs a path}"
            MARKDOWN_SET="1"
            shift 2
            ;;
        --runs)
            RUNS="${2:?--runs needs a count}"
            shift 2
            ;;
        -c|--configuration)
            CONFIG="${2:?--configuration needs Debug or Release}"
            shift 2
            ;;
        --micro|--matrix|--spiral-stop|--powered-seam)
            MODE="$1"
            shift
            ;;
        --powered-seam-from|--powered-seam-to|--powered-seam-multiples)
            MODE="--powered-seam"
            SEAM_ARGS+=("$1" "${2:?$1 needs a value}")
            shift 2
            ;;
        --powered-seam-trace)
            MODE="--powered-seam"
            SEAM_ARGS+=("$1")
            shift
            ;;
        --powered)
            MODE="--powered"
            shift
            ;;
        --powered-dry-run)
            MODE="--powered"
            POWERED_ARGS+=(--powered-plan false)
            shift
            ;;
        --powered-plan|--powered-from|--powered-to|--powered-level)
            MODE="--powered"
            POWERED_ARGS+=("$1" "${2:?$1 needs a value}")
            shift 2
            ;;
        --probe-from|--probe-to|--probe-days|--probe-level)
            MODE="--probe"
            PROBE_ARGS+=("$1" "${2:?$1 needs a value}")
            shift 2
            ;;
        --probe-trace)
            MODE="--probe"
            PROBE_ARGS+=("$1")
            shift
            ;;
        -h|--help)
            awk 'NR > 1 && /^#/ { sub(/^# ?/, ""); print; next } NR > 1 { exit }' "$0"
            exit 0
            ;;
        *)
            echo "unknown option: $1 (try --help)" >&2
            exit 2
            ;;
    esac
done

case "$CONFIG" in
    Debug|Release) ;;
    *) echo "configuration must be Debug or Release, got $CONFIG" >&2; exit 2 ;;
esac

if [[ "$MODE" == "--matrix" && -z "$OUT_SET" ]]; then
    OUT="build/plot-matrix.json"
fi
if [[ "$MODE" == "--powered" ]]; then
    if [[ -z "$OUT_SET" ]]; then OUT="build/powered-comparison-final.json"; fi
    if [[ -z "$MARKDOWN_SET" ]]; then MARKDOWN="build/powered-comparison-final.md"; fi
fi
if [[ "$MODE" == "--powered-seam" && -z "$OUT_SET" ]]; then
    OUT="build/powered-seam-probe.json"
fi

"$DOTNET" build tools/dotnet-bench/DotnetBench.csproj -c "$CONFIG" >/dev/null
if [[ "$MODE" == "--micro" ]]; then
    "$DOTNET" run --project tools/dotnet-bench/DotnetBench.csproj -c "$CONFIG" \
        --no-build -- --micro
elif [[ "$MODE" == "--matrix" ]]; then
    "$DOTNET" run --project tools/dotnet-bench/DotnetBench.csproj -c "$CONFIG" \
        --no-build -- --matrix --out "$OUT" --markdown "$MARKDOWN" --runs "$RUNS"
elif [[ "$MODE" == "--powered" ]]; then
    "$DOTNET" run --project tools/dotnet-bench/DotnetBench.csproj -c "$CONFIG" \
        --no-build -- --powered --out "$OUT" --markdown "$MARKDOWN" \
        ${POWERED_ARGS[@]+"${POWERED_ARGS[@]}"}
elif [[ "$MODE" == "--spiral-stop" ]]; then
    "$DOTNET" run --project tools/dotnet-bench/DotnetBench.csproj -c "$CONFIG" \
        --no-build -- --spiral-stop
elif [[ "$MODE" == "--powered-seam" ]]; then
    "$DOTNET" run --project tools/dotnet-bench/DotnetBench.csproj -c "$CONFIG" \
        --no-build -- --powered-seam --out "$OUT" \
        ${SEAM_ARGS[@]+"${SEAM_ARGS[@]}"}
elif [[ "$MODE" == "--probe" ]]; then
    "$DOTNET" run --project tools/dotnet-bench/DotnetBench.csproj -c "$CONFIG" \
        --no-build -- "${PROBE_ARGS[@]}"
else
    "$DOTNET" run --project tools/dotnet-bench/DotnetBench.csproj -c "$CONFIG" \
        --no-build -- --out "$OUT"
fi

if [[ "$MODE" != "--probe" && "$MODE" != "--spiral-stop" ]]; then
    printf '\nRun JSON: %s\n' "$OUT"
fi
if [[ "$MODE" == "--matrix" || "$MODE" == "--powered" ]]; then
    printf 'Table: %s\n' "$MARKDOWN"
fi
if [[ "$MODE" == "--powered-seam" ]]; then
    printf 'Table: %s\n' "${OUT%.json}.md"
fi
