#!/bin/bash
# Builds the Android app with Ubuntu's own Android packages (aapt, dx, apksigner, zipalign, android-23 library).
#   sudo apt install aapt apksigner zipalign dalvik-exchange libandroid-23-java default-jdk python3
# usage: build.sh <signing key file> <file with its password>
# An update only installs over an app that was signed with the same key. ART: a folder with pictures to use instead of the repository's own.
set -e; cd "$(dirname "$0")"; export JAVA_TOOL_OPTIONS=; J=${ANDROID_JAR:-/usr/lib/android-sdk/platforms/android-23/android.jar}
V=$(grep -o 'versionName="[^"]*' app/AndroidManifest.xml | cut -d'"' -f2); N=MX-Bridge-android-$V.apk
rm -rf out; mkdir -p out/gen out/cls
python3 make_layouts.py
R=app/res
if [ -n "$ART" ]; then cp -r app/res out/res; R=out/res; for f in "$ART"/*.png; do n=$(basename "$f"); if [ "$n" = icon.png ]; then cp "$f" $R/mipmap-nodpi/; else cp "$f" $R/drawable-nodpi/; fi; done; fi
# Its own id, so it installs beside version 1 and over version 2.
aapt package -f -m -J out/gen --rename-manifest-package mouseswitcher.studio -M app/AndroidManifest.xml -S $R -I $J -F out/raw.apk
javac -nowarn -source 8 -target 8 -bootclasspath $J -Xlint:-options -d out/cls $(find app/src out/gen -name '*.java') 2>&1 | grep -v -i 'deprecat\|^Note' || true
test -f out/cls/mouseswitcher/tablet/MainActivity.class
dalvik-exchange --dex --min-sdk-version=26 --output=out/classes.dex out/cls
(cd out && aapt add raw.apk classes.dex >/dev/null)
zipalign -f -p 4 out/raw.apk out/aligned.apk
apksigner sign --ks "$1" --ks-pass file:"$2" --min-sdk-version 26 --out out/$N out/aligned.apk
apksigner verify --verbose --min-sdk-version 26 out/$N | head -6; zipalign -c -p 4 out/$N && echo aligned: out/$N
