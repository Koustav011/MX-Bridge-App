// The mouse on an iPhone or iPad, through Core Bluetooth and Logitech's own service, as on Android.
// Not confirmed: iOS keeps some services of a mouse to itself, and may hide this one. The check finds out and changes nothing.

import CoreBluetooth
import Foundation
import MXBridgeCore

final class Radio {
    let finder: Finder
    var arrived: () -> Void = {}
    var left: () -> Void = {}
    private let air: Air?

    init() {
        #if MXB_DEMO
        air = nil
        finder = DemoMouse.shared
        #else
        let a = Air()
        air = a
        finder = a
        a.arrived = { [weak self] in self?.arrived() }
        a.left = { [weak self] in self?.left() }
        #endif
    }

    /// iOS asks the person for permission the first time.
    func start() { air?.start() }
    func look(here: Bool, atOnce: Bool = false) async {}
}

final class Air: NSObject, Finder, CBCentralManagerDelegate, @unchecked Sendable {
    static let service = CBUUID(string: "00010000-0000-1000-8000-011F2000046D")
    static let messages = CBUUID(string: "00010001-0000-1000-8000-011F2000046D")
    static let battery = CBUUID(string: "180F"), level = CBUUID(string: "2A19")

    var arrived: () -> Void = {}
    var left: () -> Void = {}
    private let line = DispatchQueue(label: "mouse")
    private var central: CBCentralManager?
    private weak var wire: AirWire?

    func start() { if central == nil { central = CBCentralManager(delegate: self, queue: line) } }

    func centralManagerDidUpdateState(_ c: CBCentralManager) {
        if c.state == .poweredOn { c.registerForConnectionEvents(options: [.serviceUUIDs: [Air.service]]) }
    }
    func centralManager(_ c: CBCentralManager, connectionEventDidOccur event: CBConnectionEvent, for p: CBPeripheral) { event == .peerConnected ? arrived() : left() }
    func centralManager(_ c: CBCentralManager, didConnect p: CBPeripheral) { wire?.connected(true) }
    func centralManager(_ c: CBCentralManager, didFailToConnect p: CBPeripheral, error: Error?) { wire?.connected(false) }
    func centralManager(_ c: CBCentralManager, didDisconnectPeripheral p: CBPeripheral, error: Error?) { wire?.disconnected() }

    func obstacle() async -> String? {
        start()
        for _ in 0..<30 where central?.state == .unknown || central?.state == .resetting { try? await Task.sleep(nanoseconds: 100_000_000) }
        switch central?.state {
        case .poweredOn: return nil
        case .poweredOff: return "Bluetooth is off. Switch it on and try again."
        case .unauthorized: return "MX Bridge isn't allowed to use Bluetooth. Open Settings, MX Bridge, and allow Bluetooth."
        case .unsupported: return "This device has no Bluetooth that an app can use. The simulator doesn't either."
        default: return "Bluetooth isn't ready yet. Try again in a moment."
        }
    }

    /// Only devices that iOS itself already holds. It never searches and never pairs.
    private var mouse: CBPeripheral? {
        guard let c = central, c.state == .poweredOn else { return nil }
        let all = c.retrieveConnectedPeripherals(withServices: [Air.service])
        return all.first { ($0.name ?? "").localizedCaseInsensitiveContains("MX Master") } ?? all.first
    }

    func mouseIsHere() async -> Bool { mouse != nil }

    func open() async -> Wire? {
        guard let c = central, let p = mouse else { return nil }
        let w = AirWire(p, c, line)
        wire = w
        if await w.start() { return w }
        await w.close()
        return nil
    }
}

final class AirWire: NSObject, Wire, CBPeripheralDelegate, @unchecked Sendable {
    private let peripheral: CBPeripheral, central: CBCentralManager, line: DispatchQueue
    private let joined = Mailbox<Bool>(), found = Mailbox<Bool>(), told = Mailbox<Bool>(), written = Mailbox<Bool>(), mail = Mailbox<[UInt8]?>(), power = Mailbox<Int>()
    private var messages: CBCharacteristic?, level: CBCharacteristic?
    private var away = false

    init(_ p: CBPeripheral, _ c: CBCentralManager, _ q: DispatchQueue) { peripheral = p; central = c; line = q; super.init(); p.delegate = self }

    func connected(_ yes: Bool) { joined.put(yes) }
    func disconnected() { away = true; joined.put(false); found.put(false); told.put(false); written.put(false); mail.put(nil) }

    func start() async -> Bool {
        central.connect(peripheral)
        guard await joined.take(within: 4000) == true else { return false }
        peripheral.discoverServices([Air.service, Air.battery])
        guard await found.take(within: 4000) == true, messages != nil else { return false }
        return await listen(true)
    }

    func peripheral(_ p: CBPeripheral, didDiscoverServices error: Error?) {
        guard error == nil, let s = p.services, s.contains(where: { $0.uuid == Air.service }) else { found.put(false); return }
        for one in s { p.discoverCharacteristics(one.uuid == Air.service ? [Air.messages] : [Air.level], for: one) }
    }
    func peripheral(_ p: CBPeripheral, didDiscoverCharacteristicsFor s: CBService, error: Error?) {
        if s.uuid == Air.battery { level = s.characteristics?.first { $0.uuid == Air.level } } else { messages = s.characteristics?.first { $0.uuid == Air.messages }; found.put(messages != nil) }
    }
    func peripheral(_ p: CBPeripheral, didUpdateNotificationStateFor c: CBCharacteristic, error: Error?) { told.put(error == nil) }
    func peripheral(_ p: CBPeripheral, didWriteValueFor c: CBCharacteristic, error: Error?) { written.put(error == nil) }
    func peripheral(_ p: CBPeripheral, didUpdateValueFor c: CBCharacteristic, error: Error?) {
        if c.uuid == Air.level { if let b = c.value?.first { power.put(Int(b)) } } else if let v = c.value { mail.put(Array(v)) }
    }

    func listen(_ on: Bool) async -> Bool {
        guard !away, let messages else { return false }
        if messages.isNotifying == on { return true }
        peripheral.setNotifyValue(on, for: messages)
        return await told.take(within: 2000) == true
    }

    func send(_ message: [UInt8]) async -> Bool {
        guard !away, let messages else { return false }
        written.clear()
        guard messages.properties.contains(.write) else { peripheral.writeValue(Data(message), for: messages, type: .withoutResponse); return true }
        peripheral.writeValue(Data(message), for: messages, type: .withResponse)
        let ok = await written.take(within: 1500)
        return ok == true || away                       // a mouse that obeys can be gone before it says so
    }

    func receive(within ms: Int) async -> [UInt8]? { away ? nil : await mail.take(within: ms) ?? nil }

    func gone(within ms: Int) async -> Bool {
        for _ in 0..<max(1, ms / 50) where !away { try? await Task.sleep(nanoseconds: 50_000_000) }
        return away
    }

    func plainBattery() async -> Int? {
        guard !away, let level else { return nil }
        peripheral.readValue(for: level)
        return await power.take(within: 1500).flatMap { (0...100).contains($0) ? $0 : nil }
    }

    /// Gives up this app's own hold. The mouse stays connected to the device.
    func close() async { if !away { central.cancelPeripheralConnection(peripheral) } }
}
