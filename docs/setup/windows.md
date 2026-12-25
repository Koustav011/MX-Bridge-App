# Windows PC

**You need:** Windows 10 or 11, and an MX Master 3S already paired by Bluetooth or a Logi Bolt receiver. About 5 minutes. No admin rights.

## Install

1. Download `MX-Bridge-windows-2.2.1.zip`.
2. Right-click it, choose **Properties**, tick **Unblock** if you see it, then **OK**.
3. Right-click it and choose **Extract All**. Keep the `MX-Bridge` folder in a place that stays, like Documents.
4. Open the folder and double-click **2 - Start the widget**. Windows' own compiler builds the program from the source in the folder. This takes a few seconds, once.
5. Right-click the bar and tick **Start with Windows**.

If the battery stays at `--%`, double-click **1 - Check the mouse**. It only reads.

**Coming from version 2.0 or 2.1?** Leave the old bar open and put the new folder beside the old one. The new bar offers to close the old one and takes over your names, shortcuts, place and start-up setting. The old version stays in its own folder, unchanged.

## Use

- Click a device to send the mouse there.
- Drag the notch with the three dots to move the bar.
- Double-click the mouse picture to open the **Control Center**.

## Take your settings with you

1. Open the Control Center and choose **Profiles**.
2. **Export** saves one small JSON file. It has a part for each kind of device and holds the device names you typed, so keep it to yourself. The battery reading and details of your mouse stay out.
3. Move the file to your other device in any way you like.
4. There, choose **Import** and pick the file. It is checked in full first. A damaged or foreign file changes nothing.
5. Look at the list of changes, then take **only the theme** or **everything**. Nothing changes until you press **Apply**.
6. Changed your mind? The Profiles page can bring back the settings from before the import.

Shortcuts and "Start with Windows" are taken over only if you switch that on during the import.

## Go back or remove

Right-click the bar, untick **Start with Windows**, then **Close the widget**. Delete the `MX-Bridge` folder. Nothing else was installed.
