// The mouse on a Mac, through macOS's own HID functions. Works for Bluetooth and for a Logi Bolt receiver.
// Written from Logitech's published message format and Apple's documentation. Not yet tried with a real mouse.

import Foundation
import IOKit.hid
import MXBridgeCore

final class Radio {
    let finder: Finder
    var arrived: () -> Void = {}
    var left: () -> Void = {}
    private let hid: Hid?

    init() {
        #if MXB_DEMO
        hid = nil
        finder = DemoMouse.shared
        #else
        let h = Hid()
        hid = h
        finder = h
        h.arrived = { [weak self] in self?.arrived() }
        h.left = { [weak self] in self?.left() }
        #endif
    }

    func start() { hid?.start() }

    /// A receiver stays when the mouse goes, so it has to be asked. Bluetooth tells by itself.
    /// An idle mouse is asked three times and then left in peace, so that it can sleep. Opening the panel asks again.
    func look(here: Bool, atOnce: Bool = false) async {
        guard let hid, hid.onlyReceiver else { return }
        if here != wasHere { wasHere = here; since = Date(); asked = 0 }
        if here, !atOnce {
            guard asked < 3, Date().timeIntervalSince(since) >= [20, 60, 180][asked] else { return }
            asked += 1
        }
        let now = await hid.answers()
        if now != here { now ? arrived() : left() }
    }
    private var wasHere = false, since = Date(), asked = 0
}

final class Hid: Finder, @unchecked Sendable {
    var arrived: () -> Void = {}
    var left: () -> Void = {}
    private let manager = IOHIDManagerCreate(kCFAllocatorDefault, IOOptionBits(kIOHIDOptionsTypeNone))
    private let lock = NSLock()
    private var devices: [IOHIDDevice] = []
    private var pipes: [Weak] = []
    private var started = false
    private var refused = false
    private struct Weak { weak var pipe: HidPipe? }

    /// Only listens for devices coming and going. A device is opened for one conversation at a time.
    func start() {
        guard !started else { return }
        started = true
        let pages = [0xFF43, 0xFF00].map { [kIOHIDVendorIDKey: 0x046D, kIOHIDDeviceUsagePageKey: $0] as CFDictionary }
        IOHIDManagerSetDeviceMatchingMultiple(manager, pages as CFArray)
        let me = Unmanaged.passUnretained(self).toOpaque()
        IOHIDManagerRegisterDeviceMatchingCallback(manager, { me, _, _, device in if let me { Unmanaged<Hid>.fromOpaque(me).takeUnretainedValue().came(device) } }, me)
        IOHIDManagerRegisterDeviceRemovalCallback(manager, { me, _, _, device in if let me { Unmanaged<Hid>.fromOpaque(me).takeUnretainedValue().went(device) } }, me)
        IOHIDManagerScheduleWithRunLoop(manager, CFRunLoopGetMain(), CFRunLoopMode.commonModes.rawValue)
    }

    private static func isReceiver(_ d: IOHIDDevice) -> Bool { ((IOHIDDeviceGetProperty(d, kIOHIDProductIDKey as CFString) as? Int ?? 0) & 0xFF00) == 0xC500 }     // Bolt C548, Unifying C52B

    private func came(_ d: IOHIDDevice) {
        lock.lock()
        if !devices.contains(where: { $0 == d }) { devices.append(d) }
        lock.unlock()
        if !Hid.isReceiver(d) { arrived() }
    }

    private func went(_ d: IOHIDDevice) {
        lock.lock()
        devices.removeAll { $0 == d }
        let affected = pipes.compactMap(\.pipe).filter { $0.device == d }
        pipes.removeAll { $0.pipe == nil }
        lock.unlock()
        affected.forEach { $0.lost() }
        if !Hid.isReceiver(d) { left() }
    }

    private var now: [IOHIDDevice] { lock.lock(); defer { lock.unlock() }; return devices.sorted { !Hid.isReceiver($0) && Hid.isReceiver($1) } }
    var onlyReceiver: Bool { let d = now; return !d.isEmpty && d.allSatisfy(Hid.isReceiver) }

    func obstacle() async -> String? {
        if now.isEmpty { try? await Task.sleep(nanoseconds: 400_000_000) }          // the list arrives a moment after the start
        return nil
    }

    func mouseIsHere() async -> Bool { let d = now; return d.contains { !Hid.isReceiver($0) } || refused && !d.isEmpty }

    func answers() async -> Bool {
        guard let w = await open() else { return false }
        await w.close()
        return true
    }

    func open() async -> Wire? {
        refused = false
        for d in now {
            guard let pipe = HidPipe(d, receiver: Hid.isReceiver(d)) else { refused = true; continue }
            lock.lock()
            pipes.append(Weak(pipe: pipe))
            lock.unlock()
            if let w = await FrameWire.find(on: pipe) { return w }
            await pipe.close()
        }
        return nil
    }
}

final class HidPipe: FramePipe, @unchecked Sendable {
    let device: IOHIDDevice
    let isReceiver: Bool
    private let mail = Mailbox<[UInt8]?>()
    private let buffer = UnsafeMutablePointer<UInt8>.allocate(capacity: 64)
    private let line = DispatchQueue(label: "mouse")
    private var away = false, closed = false

    init?(_ d: IOHIDDevice, receiver: Bool) {
        device = d
        isReceiver = receiver
        guard IOHIDDeviceOpen(d, IOOptionBits(kIOHIDOptionsTypeNone)) == kIOReturnSuccess else { buffer.deallocate(); return nil }
        IOHIDDeviceRegisterInputReportCallback(d, buffer, 64, { me, _, _, _, id, bytes, length in
            guard let me, length > 0 else { return }
            var f = Array(UnsafeBufferPointer(start: bytes, count: length))
            if f[0] != UInt8(truncatingIfNeeded: id) { f.insert(UInt8(truncatingIfNeeded: id), at: 0) }
            Unmanaged<HidPipe>.fromOpaque(me).takeUnretainedValue().mail.put(f)
        }, Unmanaged.passUnretained(self).toOpaque())
        IOHIDDeviceScheduleWithRunLoop(d, CFRunLoopGetMain(), CFRunLoopMode.commonModes.rawValue)
    }

    var open: Bool { !away && !closed }
    func lost() { away = true; mail.put(nil) }

    func send(_ frame: [UInt8]) async -> Bool {
        guard open else { return false }
        let d = device
        return await withCheckedContinuation { done in
            line.async { done.resume(returning: IOHIDDeviceSetReport(d, kIOHIDReportTypeOutput, CFIndex(frame[0]), frame, frame.count) == kIOReturnSuccess) }
        }
    }

    func receive(within ms: Int) async -> [UInt8]? { open ? await mail.take(within: ms) ?? nil : nil }

    func close() async {
        guard !closed else { return }
        closed = true
        await MainActor.run {
            IOHIDDeviceRegisterInputReportCallback(device, buffer, 64, nil, nil)
            IOHIDDeviceUnscheduleFromRunLoop(device, CFRunLoopGetMain(), CFRunLoopMode.commonModes.rawValue)
            IOHIDDeviceClose(device, IOOptionBits(kIOHIDOptionsTypeNone))
        }
    }

    deinit { buffer.deallocate() }
}
