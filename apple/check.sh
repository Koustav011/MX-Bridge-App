#!/bin/bash
# On a Mac with Xcode 16: tests the shared code, builds the three apps, and runs them with a made-up mouse.
# usage: apple/check.sh <folder for results> [core] [mac] [iphone] [ipad]
mkdir -p "$1"; OUT="$(cd "$1" && pwd)"; shift
cd "$(dirname "$0")" || exit 1; WHAT="${*:-core mac iphone ipad}"; bad=0; D="$(mktemp -d)"
xcodebuild -version | tee "$OUT/versions.txt"
xcodebuild -list -project MXBridge.xcodeproj >> "$OUT/versions.txt" 2>&1
xcrun simctl list devices available >> "$OUT/versions.txt"

b() {
  xcodebuild -project MXBridge.xcodeproj -derivedDataPath "$D" "$@" > "$OUT/last.txt" 2>&1; r=$?
  grep -E "error:|warning: .*(main actor|deprecated)|\*\* " "$OUT/last.txt" | sort -u | head -40; return $r
}

phone() {
  echo "== $1"; id=$(xcrun simctl list devices available | grep -E "$2" | head -1 | grep -oE "[0-9A-F-]{36}")
  echo "simulator: $(xcrun simctl list devices available | grep "$id")"
  b -scheme MXBridge -destination "id=$id" -resultBundlePath "$D/$1.xcresult" MXB_FLAGS=MXB_DEMO test || { bad=1; grep -E "error|failed" "$OUT/last.txt" | head -20; }
  grep -E "Test Case.*(passed|failed)|Executed" "$OUT/last.txt" | tee "$OUT/$1.txt"
  mkdir -p "$OUT/$1"; xcrun xcresulttool export attachments --path "$D/$1.xcresult" --output-path "$D/$1-all" > /dev/null
  python3 - "$D/$1-all" "$OUT/$1" <<'P'
import json, os, re, shutil, sys
n = 0
for t in json.load(open(sys.argv[1] + "/manifest.json")):
    for a in t["attachments"]:
        name = a.get("suggestedHumanReadableName", "").split("_")[0]
        if re.fullmatch("[a-z-]+", name): shutil.copy(os.path.join(sys.argv[1], a["exportedFileName"]), os.path.join(sys.argv[2], name + ".png")); n += 1
print(n, "pictures")
P
}

case " $WHAT " in *" core "*) echo "== shared code"
  (cd MXBridgeCore && MXB_PROFILES="$PWD/../../tests/profiles" swift test --scratch-path "$D/core" 2>&1 | grep -E "error|Executed|failed" | tail -5) | tee "$OUT/core.txt"
  grep -q "with 0 failures" "$OUT/core.txt" || bad=1;; esac

case " $WHAT " in *" mac "*) echo "== Mac app"
  b -scheme MXBridgeMac -configuration Release -destination "generic/platform=macOS" ARCHS="arm64 x86_64" ONLY_ACTIVE_ARCH=NO build || bad=1
  A="$D/Build/Products/Release/MX Bridge.app"
  if [ -d "$A" ]; then
    codesign -dv "$A" 2>&1 | grep -E "Signature|Identifier"; lipo -archs "$A/Contents/MacOS/MX Bridge"
    echo "traces of the made-up mouse in it: $(strings -a "$A/Contents/MacOS/MX Bridge" | grep -c DemoMouse)"
    ditto -c -k --keepParent "$A" "$OUT/MX-Bridge-mac.zip"
    open "$A"; sleep 4
    if pgrep -x "MX Bridge" > /dev/null; then echo "the real app starts and stays open"; else echo "the real app didn't stay open"; bad=1; fi
    pkill -x "MX Bridge"
  fi
  b -scheme MXBridgeMac -configuration Debug MXB_FLAGS=MXB_DEMO build || bad=1
  mkdir -p "$OUT/mac"
  MXB_OUT="$OUT/mac" perl -e 'alarm 120; exec {$ARGV[0]} @ARGV' "$D/Build/Products/Debug/MX Bridge.app/Contents/MacOS/MX Bridge" 2>&1 | grep -E "FAIL|passed" | tee "$OUT/mac.txt"
  grep -q ", 0 failed" "$OUT/mac.txt" || bad=1;; esac

case " $WHAT " in *" iphone "*|*" ipad "*) echo "== iPhone and iPad app for a real device, unsigned"
  b -scheme MXBridge -configuration Release -destination "generic/platform=iOS" CODE_SIGNING_ALLOWED=NO build || bad=1
  ls "$D/Build/Products/Release-iphoneos/MXBridge.app/PlugIns";; esac
case " $WHAT " in *" iphone "*) phone iphone "iPhone 1[67] \(|iPhone 1[67] Pro \(";; esac
case " $WHAT " in *" ipad "*) phone ipad "iPad (Air|Pro) .*11";; esac
[ $bad = 0 ] && : > "$OUT/last.txt"; exit $bad
