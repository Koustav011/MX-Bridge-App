# iPhone

**Experimental, and only as source.** There is no download, because Apple allows ordinary installs only through a paid developer account. You need a Mac with Xcode 16 and an Apple ID.

**Not known yet:** whether iOS lets an app talk to this mouse at all. The app is built so that the first step finds out without changing anything. Please [report what it says](../test-guide.md).

## Install from source

1. On the Mac, download this repository and open `apple/MXBridge.xcodeproj`.
2. Click the project at the top left. Under **Signing & Capabilities**, choose your own team for **MXBridge** and **MXBridgeWidget**.
3. Under **Build Settings**, change `MXB_ID` to a name of your own, like `com.yourname.mxbridge`.
4. Connect the iPhone, choose it at the top, and press Run. On the iPhone, allow Developer Mode when asked.
5. Pair the mouse in **Settings > Bluetooth** and bring it to the iPhone.
6. Open MX Bridge, allow Bluetooth, and tap **Check the mouse**. This reads and never switches.

With a free Apple ID, the app stops after 7 days until you press Run again.

## Widget

Touch and hold the Home screen, choose **Edit > Add Widget > MX Bridge**, and pick a size. A widget can't use Bluetooth, so tapping a device opens the app, which sends the mouse. The battery on the widget is the last reading.

## Take your settings with you

1. Open the Control Center and choose **Profiles**.
2. **Export** saves one small JSON file. It has a part for each kind of device and holds the device names you typed, so keep it to yourself. The battery reading and details of your mouse stay out.
3. Move the file to your other device in any way you like.
4. There, choose **Import** and pick the file. It is checked in full first. A damaged or foreign file changes nothing.
5. Look at the list of changes, then take **only the theme** or **everything**. Nothing changes until you press **Apply**.
6. Changed your mind? The Profiles page can bring back the settings from before the import.
