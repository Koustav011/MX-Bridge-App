# Which device to which

Three kinds of evidence, never mixed:

- **Real devices:** somebody moved a real mouse between two real devices.
- **Made-up mouse:** the decisions and messages of both apps, run against a mouse that exists only in the tests. Every pair is tried on every pair of channels, there and back, over Bluetooth and, for PCs and Macs, over a Bolt receiver.
- **App started:** the finished app ran on a real or emulated system, with no real mouse.

The Mac, iPhone and iPad rows run the shared Swift code. They don't show that Apple's Bluetooth lets the app reach the mouse.

| # | From | To | Real devices | Made-up mouse | State |
|---|---|---|---|---|---|
| P01 | Windows | Windows | not tested | 12 of 12 routes | should work |
| P02 | Windows | Android tablet | **works**, owner tested on 2.2.0 | 12 of 12 routes | works |
| P03 | Windows | Android phone | not tested | 12 of 12 routes | should work |
| P04 | Windows | Mac | not tested | 12 of 12 routes | experimental |
| P05 | Windows | iPhone | not tested | 12 of 12 routes | source only |
| P06 | Windows | iPad | not tested | 12 of 12 routes | source only |
| P07 | Android tablet | Windows | **works**, owner tested on 2.2.0 | 12 of 12 routes | works |
| P08 | Android tablet | Android tablet | not tested | 6 of 6 routes | should work |
| P09 | Android tablet | Android phone | not tested | 6 of 6 routes | should work |
| P10 | Android tablet | Mac | not tested | 12 of 12 routes | experimental |
| P11 | Android tablet | iPhone | not tested | 6 of 6 routes | source only |
| P12 | Android tablet | iPad | not tested | 6 of 6 routes | source only |
| P13 | Android phone | Windows | not tested | 12 of 12 routes | should work |
| P14 | Android phone | Android tablet | not tested | 6 of 6 routes | should work |
| P15 | Android phone | Android phone | not tested | 6 of 6 routes | should work |
| P16 | Android phone | Mac | not tested | 12 of 12 routes | experimental |
| P17 | Android phone | iPhone | not tested | 6 of 6 routes | source only |
| P18 | Android phone | iPad | not tested | 6 of 6 routes | source only |
| P19 | Mac | Windows | not tested | 12 of 12 routes | experimental |
| P20 | Mac | Android tablet | not tested | 12 of 12 routes | experimental |
| P21 | Mac | Android phone | not tested | 12 of 12 routes | experimental |
| P22 | Mac | Mac | not tested | 12 of 12 routes | experimental |
| P23 | Mac | iPhone | not tested | 12 of 12 routes | source only |
| P24 | Mac | iPad | not tested | 12 of 12 routes | source only |
| P25 | iPhone | Windows | not tested | 12 of 12 routes | source only |
| P26 | iPhone | Android tablet | not tested | 6 of 6 routes | source only |
| P27 | iPhone | Android phone | not tested | 6 of 6 routes | source only |
| P28 | iPhone | Mac | not tested | 12 of 12 routes | source only |
| P29 | iPhone | iPhone | not tested | 6 of 6 routes | source only |
| P30 | iPhone | iPad | not tested | 6 of 6 routes | source only |
| P31 | iPad | Windows | not tested | 12 of 12 routes | source only |
| P32 | iPad | Android tablet | not tested | 6 of 6 routes | source only |
| P33 | iPad | Android phone | not tested | 6 of 6 routes | source only |
| P34 | iPad | Mac | not tested | 12 of 12 routes | source only |
| P35 | iPad | iPhone | not tested | 6 of 6 routes | source only |
| P36 | iPad | iPad | not tested | 6 of 6 routes | source only |

**Real devices:** 2 of 36 directions tested. The other 34 need somebody with both devices. [Here is how](test-guide.md).

**Made-up mouse, all together:** 3,120 routes with 86,331 checks, 0 failed. They include all 1,296 arrangements of three devices, each in a circle and there and back with the third one idle, and the cases where something goes wrong: the other device asleep, a return just before and after nine seconds, a refusal, no answer, nonsense answers, a restart, Bluetooth off.

**App started on:**

- Windows: real Windows Server
- Android tablet: Android 14 emulator
- Android phone: Android 14 emulator
- Mac: real macOS
- iPhone: iOS simulator
- iPad: iPadOS simulator
