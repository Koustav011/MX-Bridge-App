#!/bin/bash
# Pictures of every layout, four at a time. usage: pictures.sh <folder> (after test.sh)
cd "$(dirname "$0")/.."; export JAVA_TOOL_OPTIONS=
java -cp out/t/cls mouseswitcher.tablet.Draw > out/t/views.txt; rm -f out/t/part-*; split -n l/4 out/t/views.txt out/t/part-
for f in out/t/part-??; do python3 test/preview.py $f "$1" > $f.log 2>&1 & done; wait; cat out/t/part-*.log | sort -u
