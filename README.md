<img src="docs/logo.svg" width="72" alt="">

# MX Bridge

Move a Logitech MX Master 3S from one device to another with one click. No need to turn the mouse over.

![Six themes of the tablet widget: Graphite, Iris, Porcelain, Glacier, Studio and Signal](docs/pictures/themes-tablet.png)
*The finished Android widget on an Android 14 emulator. The mouse and its battery are made up.*

- **One click on every device:** a bar on Windows, a widget on Android, a menu bar app on a Mac, an app with widgets on iPhone and iPad.
- **Honest about where the mouse is:** a solid mark means the mouse answered here. An arrow means it was sent.
- **Six themes and a Control Center:** every change shows in a preview first, then works at once.
- **Offline:** no account, no server, no tracking. Your devices don't talk to each other.

## What works

| Device | Download | On real devices | State |
|---|---|---|---|
| Windows 10 and 11 | zip, builds itself with Windows' own compiler | version 2.2.0, with a tablet, both ways | **works** |
| Android tablet | apk | version 2.2.0, with a PC, both ways | **works** |
| Android phone | the same apk | not yet | should work |
| Mac | zip, not signed by a registered developer | not yet | experimental |
| iPhone, iPad | source only | not yet, and it isn't known if iOS allows it | experimental |

Everything else has been tested with a made-up mouse, on real and emulated systems. The [support table](docs/support-table.md) shows all 36 directions and what each was tested with. [PROJECT_STATUS.md](PROJECT_STATUS.md) has the numbers.

## Set up

You need an MX Master 3S that is already paired with your devices, each on its own channel. MX Bridge never pairs anything.

[Windows](docs/setup/windows.md) · [Android tablet](docs/setup/android-tablet.md) · [Android phone](docs/setup/android-phone.md) · [Mac](docs/setup/mac.md) · [iPhone](docs/setup/iphone.md) · [iPad](docs/setup/ipad.md)

Put it on every device that should be able to send the mouse away. Only the device that has the mouse can send it.

## Pictures

| | |
|---|---|
| ![Control Center on Windows](docs/pictures/windows-control-center.png) *Windows, drawn on a real Windows Server* | ![Control Center on a tablet](docs/pictures/tablet-control-center.png) *Android tablet, emulator* |
| ![Menu bar panel on a Mac](docs/pictures/mac.png) *Mac, on a real Mac in the cloud, test build with a made-up mouse* | ![iPhone and iPad](docs/pictures/iphone-ipad.png) *iPhone and iPad, simulator, test build with a made-up mouse* |

## If something goes wrong

The button under the mouse always works. See [When the mouse isn't where you expect](docs/hardware-recovery.md) and [Troubleshooting](docs/troubleshooting.md).

## More

[Known limits](docs/limitations.md) · [Privacy](docs/privacy.md) · [Changes](CHANGELOG.md) · [Next](docs/roadmap.md) · [Build it yourself](docs/build.md) · [Helping](CONTRIBUTING.md) · [Test it on your devices](docs/test-guide.md) · [Licences](docs/licence-review.md)

MX Bridge is an independent project. It isn't made, endorsed or supported by Logitech. "Logitech", "MX Master" and "Easy-Switch" are trademarks of Logitech and only say which mouse this works with.
