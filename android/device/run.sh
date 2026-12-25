#!/bin/bash
# On a running emulator: installs the app and its test, runs it by day, by night and with large text, and fetches the pictures.
# usage: device/run.sh <folder for results>
cd "$(dirname "$0")/.."; OUT="$1"; mkdir -p "$OUT"; bad=0; P=mouseswitcher.studio
echo "emulator is up"; adb wait-for-device; adb root >/dev/null; sleep 2; adb wait-for-device
adb install -r -g out/MX-Bridge-android-*.apk && adb install -r -g out/MX-Bridge-device-test.apk || exit 1
adb shell appwidget grantbind --package $P --user 0
adb shell settings put global hide_error_dialogs 1       # a slow emulator puts "Launcher isn't responding" over the pictures
adb shell settings put global window_animation_scale 0; adb shell settings put global transition_animation_scale 0; adb shell settings put global animator_duration_scale 0
for tag in day night large; do echo "-- $tag"
  adb shell cmd uimode night $([ $tag = night ] && echo yes || echo no) >/dev/null
  adb shell settings put system font_scale $([ $tag = large ] && echo 1.3 || echo 1.0)
  sleep 2; adb logcat -c
  timeout 300 adb shell am instrument -w -r -e tag $tag mouseswitcher.devicetest/mouseswitcher.tablet.DeviceTest | tr -d '\r' > "$OUT/$tag.txt"
  adb logcat -d -s DeviceTest:I AndroidRuntime:E | tail -40 | cut -c1-300 > "$OUT/$tag-steps.txt"; [ -s "$OUT/$tag.txt" ] && grep -q "passed" "$OUT/$tag.txt" || { echo "$tag: no result"; cat "$OUT/$tag-steps.txt"; adb exec-out screencap -p > "$OUT/$tag-stuck.png"; adb shell dumpsys activity activities | grep -E "ResumedActivity|mFocused" | head -5; }
  grep -E "FAIL|STOPPED|passed|Android |widgets|rror|Exception|at mouse" "$OUT/$tag.txt" | head -40
  grep -q ", 0 failed" "$OUT/$tag.txt" || { bad=1; adb logcat -d -t 400 '*:W' > "$OUT/$tag-log.txt"; }
done
adb pull /data/data/$P/files/shots "$OUT/" >/dev/null 2>&1; ls "$OUT/shots" | wc -l
# the app as a person meets it: fresh, from the launcher
adb shell pm clear $P >/dev/null; adb shell am start -W -n $P/mouseswitcher.tablet.MainActivity | grep -E "Status|TotalTime"; sleep 3; adb exec-out screencap -p > "$OUT/fresh.png"
exit $bad
