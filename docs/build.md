# Build it yourself

## Windows
On Windows: `windows\program\build.cmd`. It uses the compiler that comes with the .NET Framework. The code stays at C# 5 and plain ASCII for that reason.
Tests on Windows: `windows\test.cmd out`. On Linux with Mono: `windows/test.sh out`. The download: `tools/package-windows.sh out`.

## Android
On Ubuntu: `sudo apt-get install aapt apksigner zipalign dalvik-exchange libandroid-23-java android-sdk-platform-23`, then `bash android/build.sh <keystore> <file with its password>`. Make a key of your own with `keytool`. An app signed with your key can't update one signed with another.
Layouts come from `android/make_layouts.py`. Don't edit the XML by hand.
Tests: `bash android/test.sh`. On a running emulator: `bash android/device/run.sh out`. That one needs the test app from `android/device/build.sh`.

## Mac, iPhone, iPad
Xcode 16: open `apple/MXBridge.xcodeproj`. Everything at once: `bash apple/check.sh out`.
The shared code needs no Mac: `cd apple/MXBridgeCore && swift test`.

## Every route
`bash tests/routes/run.sh out` sends a made-up mouse along every route through the real code of the apps. For the Apple side, set `MXB_APPLE` to the built `RouteHost`.

The made-up mouse is for tests only and isn't in any download.
