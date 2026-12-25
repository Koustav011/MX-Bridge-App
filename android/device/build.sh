#!/bin/bash
# Builds the test that drives the installed app. usage: device/build.sh <signing key file> <file with its password>, after build.sh with the same key
set -e; cd "$(dirname "$0")/.."; export JAVA_TOOL_OPTIONS=; J=${ANDROID_JAR:-/usr/lib/android-sdk/platforms/android-23/android.jar}
rm -rf out/d; mkdir -p out/d/cls
aapt package -f -M device/AndroidManifest.xml -I $J -F out/d/raw.apk
javac -nowarn -source 8 -target 8 -bootclasspath $J -Xlint:-options -cp out/cls -d out/d/cls device/src/mouseswitcher/tablet/DeviceTest.java 2>&1 | grep -v '^Note' || true
dalvik-exchange --dex --min-sdk-version=26 --output=out/d/classes.dex out/d/cls
(cd out/d && aapt add raw.apk classes.dex >/dev/null); zipalign -f -p 4 out/d/raw.apk out/d/aligned.apk
apksigner sign --ks "$1" --ks-pass file:"$2" --min-sdk-version 26 --out out/MX-Bridge-device-test.apk out/d/aligned.apk; ls -l out/MX-Bridge-device-test.apk
