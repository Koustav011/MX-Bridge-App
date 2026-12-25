#!/bin/bash
# Makes the Windows download. usage: package-windows.sh <folder for the zip>. MXB_ART: a folder with mouse.png, mouse-dark.png and app.ico to use instead of the repository's own.
set -e; cd "$(dirname "$0")/.."; mkdir -p "$1"; OUT="$(cd "$1" && pwd)"; V="$(tr -d '\r\n' < windows/program/version.txt)"; T="$(mktemp -d)"; D="$T/MX-Bridge"; mkdir -p "$D/program"
cp "windows/1 - Check the mouse.bat" "windows/2 - Start the widget.bat" "windows/READ ME FIRST.txt" "$D/"
cp -r windows/program/src windows/program/build.cmd windows/program/version.txt windows/program/mouse.png windows/program/mouse-dark.png windows/program/app.ico "$D/program/"
[ -z "$MXB_ART" ] || cp "$MXB_ART"/mouse.png "$MXB_ART"/mouse-dark.png "$MXB_ART"/app.ico "$D/program/"
cp editor/MX-Bridge-Settings-Editor.html "$D/Settings editor (optional).html"; [ -f LICENSE ] && sed 's/$/\r/' LICENSE > "$D/LICENSE.txt"
rm -f "$OUT/MX-Bridge-windows-$V.zip"; (cd "$T" && find MX-Bridge -type f | sort | TZ=UTC zip -q -X "$OUT/MX-Bridge-windows-$V.zip" -@); unzip -l "$OUT/MX-Bridge-windows-$V.zip"
