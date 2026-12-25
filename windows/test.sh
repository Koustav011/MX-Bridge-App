#!/bin/bash
# Runs every Windows test set on Linux with Mono and a virtual screen. Usage: windows/test.sh <folder for results>
# Needs mono-mcs, libmono-system-windows-forms4.0-cil and xvfb.
cd "$(dirname "$0")"; OUT="${1:-/tmp/mxb-windows}"; ART="${MXB_ART:-program}"; mkdir -p "$OUT"; OUT="$(cd "$OUT" && pwd)"; export MXB_PROFILES="$(cd ../tests/profiles && pwd)"
mcs -langversion:5 -main:T -r:System.Windows.Forms.dll -r:System.Drawing.dll -resource:"$ART/mouse.png",mouse.png -resource:"$ART/mouse-dark.png",mouse-dark.png -out:"$OUT/tests.exe" program/src/*.cs tests/*.cs || exit 1
n=${DISPLAY_FROM:-80}; pids=()
for s in ${SETS:-core window more looks center}; do n=$((n+1)); ( mkdir -p "$OUT/$s"; cd "$OUT/$s"; timeout 150 xvfb-run -n $n -s "-screen 0 1920x1200x24" mono ../tests.exe . $s > log.txt 2>&1; code=$?; echo "$s: $(tail -1 log.txt) (exit $code)"; grep -h '^FAIL' log.txt | head -20; exit $code ) & pids+=($!); done
bad=0; for p in "${pids[@]}"; do wait $p || bad=1; done; exit $bad
