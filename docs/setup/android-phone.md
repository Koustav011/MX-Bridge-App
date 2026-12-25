# Android phone

The same app file as for the tablet. On a phone it uses its own layouts. **Tested on an emulator only. Nobody has reported it on a real phone with a real mouse yet.**

## Install

Follow steps 1 to 5 of the [tablet guide](android-tablet.md).

## Widget sizes

| Size | Shows |
|---|---|
| 2 × 1 | the three devices as icons |
| 4 × 1, the usual size | battery and icons |
| 4 × 2 | the mouse, battery and full device names |

**Appearance > Largest layout** sets how much a big widget may show. When a switch fails, a short message appears, because there is no room for it on the smallest widget.

## Take your settings with you

1. Open the Control Center and choose **Profiles**.
2. **Export** saves one small JSON file. It has a part for each kind of device and holds the device names you typed, so keep it to yourself. The battery reading and details of your mouse stay out.
3. Move the file to your other device in any way you like.
4. There, choose **Import** and pick the file. It is checked in full first. A damaged or foreign file changes nothing.
5. Look at the list of changes, then take **only the theme** or **everything**. Nothing changes until you press **Apply**.
6. Changed your mind? The Profiles page can bring back the settings from before the import.
