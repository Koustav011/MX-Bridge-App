// A Mac sends whole 20-byte messages, straight to a Bluetooth mouse or through a receiver that may hold six devices.
// This finds the mouse behind either one. The Mac app supplies the pipe; nothing here knows IOKit.

import Foundation

public protocol FramePipe: AnyObject {
    var isReceiver: Bool { get }
    /// False once the mouse or the receiver itself is gone.
    var open: Bool { get }
    func send(_ frame: [UInt8]) async -> Bool
    func receive(within ms: Int) async -> [UInt8]?
    func close() async
}

public final class FrameWire: Wire {
    static let direct: UInt8 = 0xFF
    private let pipe: FramePipe
    public let device: UInt8
    private var away = false

    init(_ pipe: FramePipe, device: UInt8) { self.pipe = pipe; self.device = device }

    public func send(_ message: [UInt8]) async -> Bool {
        guard !away, pipe.open else { return false }
        return await pipe.send([0x11, device] + message)
    }

    public func receive(within ms: Int) async -> [UInt8]? {
        let end = DispatchTime.now().uptimeNanoseconds + UInt64(max(0, ms)) * 1_000_000
        while true {
            let now = DispatchTime.now().uptimeNanoseconds
            guard !away, now < end, let f = await pipe.receive(within: Int((end - now) / 1_000_000)) else { return nil }
            guard f.count >= 7, f[0] == 0x10 || f[0] == 0x11, f[1] == device || device == FrameWire.direct && f[1] == 0 else { continue }
            if f[2] == 0x8F { away = true; return nil }                         // the receiver's own "nobody there"
            return Array(f[2...])
        }
    }

    public func listen(_ on: Bool) async -> Bool { !away && pipe.open }        // a Mac hears replies anyway

    /// Over Bluetooth the whole device goes. A receiver stays and has to be asked.
    public func gone(within ms: Int) async -> Bool {
        let end = DispatchTime.now().uptimeNanoseconds + UInt64(ms) * 1_000_000
        while DispatchTime.now().uptimeNanoseconds < end {
            if away || !pipe.open { return true }
            if pipe.isReceiver { if await !answers() { return true } }
            try? await Task.sleep(nanoseconds: 150_000_000)
        }
        return away || !pipe.open
    }

    /// The shortest question there is: are you there?
    func answers() async -> Bool {
        let question = Mouse.message(0, 1, 7, [0, 0, 0x5A])
        guard await send(question) else { return false }
        while let r = await receive(within: 400) {
            // "I'm busy" is an answer too.
            if r[0] == 0 && r[1] == question[1] || r[0] == 0xFF && r[1] == 0 && r[2] == question[1] { return true }
        }
        return false
    }

    public func plainBattery() async -> Int? { nil }
    public func close() async { await pipe.close() }

    /// The mouse behind this pipe, or nil. A keyboard on the same receiver is left alone.
    public static func find(on pipe: FramePipe) async -> FrameWire? {
        guard pipe.isReceiver else {
            let w = FrameWire(pipe, device: direct)
            return await w.answers() ? w : nil
        }
        for d in UInt8(1)...6 {
            let w = FrameWire(pipe, device: d)
            if await w.answers(), await Mouse(w).isMouse() { return w }
        }
        return nil
    }
}

extension Mouse {
    /// Feature 0x0005 knows what kind of device this is: 3 is a mouse.
    func isMouse() async -> Bool {
        let name = await find(0x0005)
        guard name != 0, let r = await ask(name, 2) else { return false }
        return r[0] == 3
    }
}
