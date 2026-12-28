#!/usr/bin/env bash
# Starts the PMS-2027 API and, unless told otherwise, the Vite dev server.
#
#   ./scripts/run.sh              API on 5278, Vite on 5173
#   ./scripts/run.sh -p 5300      API on 5300
#   ./scripts/run.sh --no-web     API only
#   ./scripts/run.sh --no-seed    skip seeding
#   ./scripts/run.sh --no-build   run existing binaries
#
# Ctrl+C stops both. Nothing is left running.

# This script needs real bash: it uses BASH_SOURCE and pipefail. On Windows the `bash` on PATH can be
# BusyBox ash, which rejects both with "bad substitution". Re-exec under Git Bash when that happens.
if [ -z "${BASH_VERSION:-}" ]; then
  for candidate in "/c/Program Files/Git/bin/bash.exe" "C:/Program Files/Git/bin/bash.exe"; do
    if [ -x "$candidate" ]; then exec "$candidate" "$0" "$@"; fi
  done
  echo "This script needs bash. Install Git for Windows, or run it from Git Bash." >&2
  exit 2
fi

set -euo pipefail

port=5278
web_port=5173
run_web=1
run_seed=1
run_build=1

while [ $# -gt 0 ]; do
  case "$1" in
    -p|--port) port="$2"; shift 2 ;;
    -w|--web-port) web_port="$2"; shift 2 ;;
    --no-web) run_web=0; shift ;;
    --no-seed) run_seed=0; shift ;;
    --no-build) run_build=0; shift ;;
    -h|--help) sed -n '2,10p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
api_project="$repo_root/src/PMS.Api"
web_root="$repo_root/web"
node_root="C:/Program Files/nodejs"
log_dir="$repo_root/.run"
api_log="$log_dir/api.log"
web_log="$log_dir/vite.log"

# global.json is resolved from the working directory, so every dotnet call must run from the repo
# root. Building from elsewhere silently picks a different SDK and its analyzers.
cd "$repo_root"

api_pid=""
web_pid=""

step() { printf '\033[36m==> %s\033[0m\n' "$1"; }
ok()   { printf '    \033[90m%s\033[0m\n' "$1"; }
fail() { printf '\033[31mFAILED: %s\033[0m\n' "$1" >&2; }

# Prints the tail of a log so a failed start says why, instead of only that it failed.
show_log() {
  local file="$1" label="$2"
  if [ -f "$file" ]; then
    printf '\033[90m--- last lines of %s ---\033[0m\n' "$label" >&2
    tail -n 15 "$file" >&2 || true
  fi
}

cleanup() {
  step 'Stopping services'
  for pid in "$web_pid" "$api_pid"; do
    if [ -n "$pid" ] && kill -0 "$pid" 2>/dev/null; then
      taskkill //T //F //PID "$pid" >/dev/null 2>&1 || kill -9 "$pid" 2>/dev/null || true
    fi
  done
  taskkill //T //F //IM PMS.Api.exe >/dev/null 2>&1 || true
  ok 'Stopped'
}

trap cleanup EXIT INT TERM

http_ok() {
  [ "$(curl -s -o /dev/null -w '%{http_code}' --max-time 2 "$1" 2>/dev/null)" = "200" ]
}

wait_for() {
  local url="$1" label="$2" deadline=$((SECONDS + 60))
  while [ $SECONDS -lt $deadline ]; do
    if http_ok "$url"; then return 0; fi
    sleep 0.5
  done
  fail "$label did not answer at $url within 60s"
  return 1
}

step "Repository $repo_root"
[ -d "$api_project" ] || { fail "API project not found at $api_project"; exit 1; }

# An orphaned PMS.Api.exe holds the binary and fails the next build with MSB3027.
if tasklist //FI "IMAGENAME eq PMS.Api.exe" 2>/dev/null | grep -q PMS.Api.exe; then
  ok 'Stopping orphaned PMS.Api.exe'
  taskkill //T //F //IM PMS.Api.exe >/dev/null 2>&1 || true
  sleep 1
fi

if [ "$run_build" -eq 1 ]; then
  step 'Building PMS.sln'
  dotnet build "$repo_root/PMS.sln" --nologo -v q
  ok 'Build succeeded'
fi

if [ "$run_seed" -eq 1 ]; then seed_arg='--Seed:Enabled=true'; else seed_arg='--Seed:Enabled=false'; fi

mkdir -p "$log_dir"

step "Starting API on http://localhost:$port"
dotnet run --project "$api_project" --no-build --urls "http://localhost:$port" "$seed_arg" > "$api_log" 2>&1 &
api_pid=$!

if ! wait_for "http://localhost:$port/health/live" 'API'; then
  show_log "$api_log" 'api.log'
  exit 1
fi

ok "Live:   http://localhost:$port/health/live"
ok "Scalar: http://localhost:$port/scalar/v1"
ok "Forms:  http://localhost:$port/forms"
ok "Log:    $api_log"

if [ "$run_web" -eq 0 ]; then
  step 'API only (--no-web). Press Ctrl+C to stop.'
  wait "$api_pid"
  exit 0
fi

[ -f "$web_root/package.json" ] || { fail "Frontend not found at $web_root"; exit 1; }

# npm is invoked through node.exe rather than by name: this shell's PATH may be POSIX-style
# (/c/Program Files/nodejs) or Windows-style (C:/Program Files/nodejs), and only one of those
# resolves. An absolute node.exe plus npm-cli.js works under either.
node_exe="$node_root/node.exe"
npm_cli="$node_root/node_modules/npm/bin/npm-cli.js"

if [ -x "$node_exe" ] && [ -f "$npm_cli" ]; then
  npm_cmd=("$node_exe" "$npm_cli")
elif command -v npm >/dev/null 2>&1; then
  npm_cmd=('npm')
else
  fail "npm not found. Install Node.js 22+ or set node_root in this script."
  exit 1
fi

ok "npm via ${npm_cmd[0]}"

# Vite is launched through a .cmd shim that calls `node` by name, so node must be on PATH for the
# child as well. cygpath converts the Windows path to the POSIX form this shell uses; bash then
# converts it back to Windows form for the child process.
if command -v cygpath >/dev/null 2>&1; then
  node_posix="$(cygpath -u "$node_root")"
else
  node_posix="$node_root"
fi

export PATH="$node_posix:$PATH"

if [ ! -d "$web_root/node_modules" ]; then
  step 'Installing frontend dependencies'
  ( cd "$web_root" && "${npm_cmd[@]}" install )
fi

step "Starting Vite on http://localhost:$web_port"
export VITE_API_PROXY_TARGET="http://localhost:$port"
( cd "$web_root" && "${npm_cmd[@]}" run dev -- --port "$web_port" --strictPort ) > "$web_log" 2>&1 &
web_pid=$!

if ! wait_for "http://localhost:$web_port/" 'Vite'; then
  show_log "$web_log" 'vite.log'
  exit 1
fi

ok "Frontend: http://localhost:$web_port"
ok "Proxy:    /api and /health -> http://localhost:$port"
ok "Log:      $web_log"

printf '\n\033[32mBoth services are running. Press Ctrl+C to stop.\033[0m\n\n'

wait "$api_pid" "$web_pid"
