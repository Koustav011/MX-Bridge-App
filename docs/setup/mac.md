# Mac

**Experimental.** The app builds and runs on macOS, and its decisions are tested with a made-up mouse. **It has never been tried with a real mouse.** You need macOS 13 or newer.

## Install

1. Pair the mouse with the Mac first (System Settings > Bluetooth, or a Logi Bolt receiver).
2. Download `MX-Bridge-mac-2.2.1.zip`, open it, and move **MX Bridge** to Applications.
3. The app isn't signed by a registered developer, so macOS refuses it the first time. Open **System Settings > Privacy & Security**, scroll down, and choose **Open Anyway**. Do this only if you trust this project, or [build it yourself](../build.md).
4. A small mouse appears in the menu bar. Click it, then **Check the mouse**. This reads and never switches.

If macOS asks about "Input Monitoring": MX Bridge doesn't read what you type or click. macOS puts this name on any direct talk with a mouse. We don't know yet if it asks at all, so please report what you see.

## Use

- Click the mouse in the menu bar, then a device.
- **Control Center** has the themes and settings. **Behaviour** opens MX Bridge at login.

## Take your settings with you

1. Open the Control Center and choose **Profiles**.
2. **Export** saves one small JSON file. It has a part for each kind of device and holds the device names you typed, so keep it to yourself. The battery reading and details of your mouse stay out.
3. Move the file to your other device in any way you like.
4. There, choose **Import** and pick the file. It is checked in full first. A damaged or foreign file changes nothing.
5. Look at the list of changes, then take **only the theme** or **everything**. Nothing changes until you press **Apply**.
6. Changed your mind? The Profiles page can bring back the settings from before the import.

Opening at login is never taken over from a file.

## Remove

Switch off opening at login, choose **Quit**, and move the app to the Bin.
