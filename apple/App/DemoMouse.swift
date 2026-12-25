#if MXB_DEMO
// A made-up mouse for the test builds. It isn't compiled into the app that people install.

import Foundation
import MXBridgeCore

final class DemoMouse: Finder, Wire, @unchecked Sendable {
    static let shared = DemoMouse()
    private(set) var moves = 0
    private var on = 2
    private let names = ["Desk PC", "My Tablet", "This device"]
    private var waiting: [[UInt8]] = []

    func comeBack() { on = 2 }
    func open() async -> Wire? { on == 2 ? self : nil }
    func mouseIsHere() async -> Bool { on == 2 }
    func obstacle() async -> String? { nil }

    func send(_ m: [UInt8]) async -> Bool {
        guard on == 2 else { return false }
        var d = [UInt8](repeating: 0, count: 16)
        let function = m[1] >> 4, a = Array(m[2...])
        switch (m[0], function) {
        case (0, 0): d[0] = [0x1814: 10, 0x1815: 11, 0x1004: 8][Int(a[0]) << 8 | Int(a[1])] ?? 0
        case (10, 0): d[0] = 3; d[1] = 2
        case (10, 1): moves += 1; on = Int(a[0]); return true
        case (11, 0): d[0] = 3
        case (11, 1): d[0] = a[0]; d[1] = 1; d[4] = UInt8(names[Int(a[0])].utf8.count)
        case (11, 3): d[0] = a[0]; d[1] = a[1]; for (i, b) in names[Int(a[0])].utf8.dropFirst(Int(a[1])).prefix(14).enumerated() { d[2 + i] = b }
        case (8, 1): d[0] = 54; d[1] = 4
        default: break
        }
        waiting.append([m[0], m[1]] + d)
        return true
    }
    func receive(within ms: Int) async -> [UInt8]? { waiting.isEmpty ? nil : waiting.removeFirst() }
    func listen(_ on: Bool) async -> Bool { self.on == 2 }
    func gone(within ms: Int) async -> Bool { on != 2 }
    func plainBattery() async -> Int? { nil }
    func close() async { waiting = [] }
}
#endif
