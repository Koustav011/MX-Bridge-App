# Project status

Evidence is always one of these, and they are never mixed:

- **Real devices:** a real mouse between real devices, reported by a person.
- **App started:** the finished app on a real or emulated system, with no real mouse.
- **Made-up mouse:** the apps' own code against a mouse that exists only in the tests.
- **Not run.**

## Now: version 2.2.1

| Client | Real devices | App started | Made-up mouse |
|---|---|---|---|
| Windows | 2.2.0, both ways with a tablet, reported by the owner on December 26 | Windows Server 2022, built by Windows' own compiler | 1,050 checks passed |
| Android tablet | 2.2.0, both ways with a PC, the same report | Android 14 emulator: Control Center and a real widget, 282 checks passed | 1,023 checks passed |
| Android phone | not run | Android 14 emulator: Control Center and a real widget, 210 checks passed | the same 1,023 checks |
| Mac | not run | A real Mac in the cloud: the app starts and stays open. A test build with a made-up mouse: 31 checks passed | 10 tests of the shared code passed |
| iPhone | not run | iPhone 16 Pro simulator, test build with a made-up mouse: every button test passed | the same 10 tests |
| iPad | not run | iPad simulator, test build with a made-up mouse: every button test passed | the same 10 tests |

**Routes:** 3,120 on a made-up mouse, 86,331 checks, 0 failed, with the app code of every client. A copy with two faults put in on purpose was caught. The Apple rows run the shared Swift code, not Apple's Bluetooth.

**Before this version**, for comparison: 2.1 passed 313 checks on Windows and 133 on the tablet. They were run again on the unchanged 2.1 before any work began.

**Themes:** all six were chosen, applied and drawn in the finished app on all six clients, 36 of 36. No theme or setting ever sent anything to the mouse.

## Not known

- PC to PC on two real PCs.
- 2.2.1 on the owner's devices. It changes two things on Windows since 2.2.0.
- Any Android phone, Mac, iPhone or iPad with a real mouse.
- Whether iOS lets an app reach the mouse. The app's check answers this and changes nothing.
- Whether macOS asks for Input Monitoring, and whether a Bolt receiver works there.

## Not done

- A signed Mac app and any download for iPhone or iPad. Both need a paid Apple developer account.
- Widgets on an iPhone's or iPad's Home Screen: they build and are inside the app, but no test has put one there.

## Next

1. Reports from people with other devices.
