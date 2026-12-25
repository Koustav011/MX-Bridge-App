#!/bin/bash
# The app's code and its tests against stand-ins for Android's own classes, into out/t/cls.
set -e; cd "$(dirname "$0")"; export JAVA_TOOL_OPTIONS=; J=${ANDROID_JAR:-/usr/lib/android-sdk/platforms/android-23/android.jar}; S=app/src/mouseswitcher/tablet
rm -rf out/t; mkdir -p out/t/gen out/t/cls; python3 make_layouts.py
aapt package -f -m -J out/t/gen -M app/AndroidManifest.xml -S app/res -I $J
javac -nowarn -encoding UTF-8 -d out/t/cls $(find test out/t/gen -name '*.java') $(ls $S/*.java | grep -v '/\(MainActivity\|Parts\|Keeper\)\.java') 2>&1 | grep -v '^Note\|^Picked' || true
test -f out/t/cls/mouseswitcher/tablet/Tests.class
