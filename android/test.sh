#!/bin/bash
# Runs the Android app's code against a simulated mouse, behind stand-ins for Android's own classes (test/fake). No device needed.
# Pictures of every layout: test/pictures.sh <folder>, after this.
set -e; cd "$(dirname "$0")"; export JAVA_TOOL_OPTIONS=; bash compile-tests.sh
java -cp out/t/cls -Dprofiles=../tests/profiles mouseswitcher.tablet.Tests
