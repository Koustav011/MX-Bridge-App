#!/bin/bash
# Every route through the apps' real code, in four parts at once. Linux with Mono, Xvfb and the packages android/build.sh names. Usage: run.sh <folder for results>
cd "$(dirname "$0")/../.."; mkdir -p "$1"; OUT="$(cd "$1" && pwd)"; export JAVA_TOOL_OPTIONS=; W=windows/program; T="$(mktemp -d)"
mcs -langversion:5 -main:T -r:System.Windows.Forms.dll -r:System.Drawing.dll -resource:$W/mouse.png,mouse.png -resource:$W/mouse-dark.png,mouse-dark.png -out:$T/tests.exe $W/src/*.cs windows/tests/*.cs || exit 1
bash android/compile-tests.sh || exit 1
python3 tests/routes/generate_routes.py "$OUT/cases" || exit 1
export MXB_WINDOWS="mono $T/tests.exe $T route" MXB_ANDROID="java -cp $PWD/android/out/t/cls mouseswitcher.tablet.RouteHost"; pids=(); bad=0
for k in 1 2 3 4; do xvfb-run -n $((120+k)) python3 tests/routes/run.py "$OUT/cases" "$OUT" --part $k/4 > "$OUT/log-$k.txt" 2>&1 & pids+=($!); done
for p in "${pids[@]}"; do wait $p || bad=1; done
python3 tests/routes/summary.py "$OUT"; exit $bad
