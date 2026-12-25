// Talks to a Logitech Easy-Switch mouse. No Bluetooth and no windows in here, so it is tested on any computer.
//
// The messages are Logitech's HID++ 2.0: a feature's place in the mouse's own list, a function with our id, then data.
// Feature 0x1814 moves the mouse, 0x1815 knows the name of each device, 0x1004 (0x1000 on older mice) reports the battery.
// It is the same conversation as in the Windows and Android apps.

import Foundation

/// One open conversation with the mouse. Messages are 18 bytes: feature, function and id, 16 bytes of data.
public protocol Wire: AnyObject {
    /// False: it never left this device.
    func send(_ message: [UInt8]) async -> Bool
    /// nil: nothing came in time.
    func receive(within ms: Int) async -> [UInt8]?
    /// Asks the mouse to send replies, or to stop.
    func listen(_ on: Bool) async -> Bool
    /// True once the mouse has left this device.
    func gone(within ms: Int) async -> Bool
    /// The percentage every Bluetooth device can offer, or nil. It says nothing about charging.
    func plainBattery() async -> Int?
    func close() async
}

/// What the mouse says about its battery. Never a guess.
public struct Power: Codable, Equatable, Sendable {
    public enum State: String, Codable, Sendable { case unknown, inUse, charging, full, problem }
    public var percent: Int?
    public var state: State

    public init(percent: Int?, state: State) { self.percent = percent; self.state = state }

    static let unified = 0x1004, older = 0x1000

    /// percent, level, state. Layouts as in Solaar and the Linux kernel driver.
    public static func of(_ feature: Int, _ d: [UInt8]?) -> Power? {
        guard let d, d.count >= 3 else { return nil }
        let s = d[2]
        var p = Power(percent: nil, state: s == 0 ? .inUse : s == 1 || s == 2 || feature == older && s == 4 ? .charging : s == 3 ? .full : .problem)
        if (1...100).contains(d[0]) { p.percent = Int(d[0]) } else if p.state == .full { p.percent = 100 }     // the mouse itself says "complete"
        return p.percent == nil && p.state == .problem ? nil : p
    }
}

public enum SwitchResult: Equatable, Sendable { case sent, alreadyThere, nothingPaired, noAnswer }

/// What a check reads from the mouse.
public struct Reading: Sendable {
    public var current = -1
    public var count = 0
    public var paired: [Bool?] = [nil, nil, nil]        // nil: the mouse did not say
    public var names = ["", "", ""]
    public var power: Power?
}

public final class Mouse {
    public static let slots = 3
    private static let changeHost = 0x1814, hostsInfo = 0x1815, busy: UInt8 = 8, wait = 1200

    private let wire: Wire
    private var id: UInt8 = 8
    private var change: UInt8 = 0
    public private(set) var reading = Reading()
    public private(set) var lastError: UInt8 = 0

    public init(_ wire: Wire) { self.wire = wire }

    static func message(_ feature: UInt8, _ function: UInt8, _ id: UInt8, _ data: [UInt8]) -> [UInt8] {
        var m = [UInt8](repeating: 0, count: 18)
        m[0] = feature
        m[1] = function << 4 | id
        for (i, b) in data.prefix(16).enumerated() { m[2 + i] = b }
        return m
    }

    /// The reply's data, or nil. Replies to other programs and news from the mouse are passed over.
    func ask(_ feature: UInt8, _ function: UInt8, _ data: [UInt8] = []) async -> [UInt8]? {
        for _ in 0..<3 {
            lastError = 0
            id = id >= 15 ? 8 : id + 1
            let m = Mouse.message(feature, function, id, data)
            guard await wire.send(m) else { return nil }
            let end = DispatchTime.now().uptimeNanoseconds + UInt64(Mouse.wait) * 1_000_000
            listening: while true {
                let now = DispatchTime.now().uptimeNanoseconds
                guard now < end, let r = await wire.receive(within: Int((end - now) / 1_000_000)) else { return nil }
                if r.count < 4 { continue }
                if r[0] == 0xFF, r[1] == m[0], r[2] == m[1] { lastError = r[3]; break listening }
                if r[0] != m[0] || r[1] != m[1] { continue }
                return (0..<16).map { $0 + 2 < r.count ? r[$0 + 2] : 0 }
            }
            if lastError != Mouse.busy { return nil }
            try? await Task.sleep(nanoseconds: 80_000_000)
        }
        return nil
    }

    /// Place of a feature in this mouse's own list; 0 if it has none. It can differ by firmware.
    func find(_ feature: Int) async -> UInt8 { await ask(0, 0, [UInt8(feature >> 8), UInt8(feature & 0xFF)])?[0] ?? 0 }

    /// Which channel the mouse is on. False if it does not answer or cannot switch.
    public func readChannel() async -> Bool {
        change = await find(Mouse.changeHost)
        guard change != 0, let r = await ask(change, 0), (1...16).contains(r[0]), r[1] < r[0] else { return false }
        reading.count = min(Int(r[0]), Mouse.slots)
        reading.current = Int(r[1])
        return reading.current < Mouse.slots
    }

    /// Names of the paired devices. The app works without them.
    public func readNames() async {
        let info = await find(Mouse.hostsInfo)
        guard info != 0, let able = await ask(info, 0), able[0] & 1 == 1 else { return }
        for h in 0..<reading.count {
            guard let r = await ask(info, 1, [UInt8(h)]), Int(r[0]) == h else { continue }
            reading.paired[h] = r[1] != 0 || h == reading.current
            let length = Int(r[4])
            var text: [UInt8] = []
            while text.count < length, let piece = await ask(info, 3, [UInt8(h), UInt8(text.count)]) { text += piece[2..<min(16, 2 + length - text.count)] }
            reading.names[h] = String(decoding: text.prefix { $0 != 0 }, as: UTF8.self).trimmingCharacters(in: .whitespacesAndNewlines)
        }
    }

    /// The battery, or nil when the mouse doesn't say.
    public func readBattery() async -> Power? {
        var f = await find(Power.unified)
        if f != 0 { reading.power = Power.of(Power.unified, await ask(f, 1)) } else {
            f = await find(Power.older)
            reading.power = f == 0 ? nil : Power.of(Power.older, await ask(f, 0))
        }
        if reading.power?.percent == nil, let plain = await wire.plainBattery() { reading.power = Power(percent: plain, state: reading.power?.state ?? .unknown) }
        return reading.power
    }

    /// Moves the mouse. Asks first where it is, and never sends it to an empty channel.
    public func switchTo(_ host: Int, paired: Bool?) async -> SwitchResult {
        if paired == false { return .nothingPaired }
        guard await readChannel() else { return .noAnswer }
        guard (0..<reading.count).contains(host) else { return .nothingPaired }
        if host == reading.current { return .alreadyThere }
        // Leave the mouse as we found it: it remembers a request for replies for as long as it is paired.
        _ = await wire.listen(false)
        id = id >= 15 ? 8 : id + 1
        return await wire.send(Mouse.message(change, 1, id, [UInt8(host)])) ? .sent : .noAnswer
    }
}
