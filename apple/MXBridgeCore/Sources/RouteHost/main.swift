// Up to three Apple devices for the route tests: the apps' real decisions, and a made-up mouse in another program.
// Reads one command a line, asks for the mouse's answers with "tx", and ends every command with "ok" and what the app shows.
// This is not CoreBluetooth and not a Mac: it proves the decisions, not the connection.

import Foundation
import MXBridgeCore

setvbuf(stdout, nil, _IOLBF, 0)
nonisolated(unsafe) var at = 0.0
let start = Date(timeIntervalSince1970: 1_798_243_200)

func ask(_ s: String) -> String { print(s); fflush(stdout); return readLine() ?? "fail" }

/// The Mac's way: whole messages, straight or through a receiver.
final class Cable: FramePipe {
    let radio: Radio
    private var waiting: [[UInt8]] = []
    init(_ r: Radio) { radio = r }
    var isReceiver: Bool { radio.how == "bolt" }
    var open: Bool { isReceiver || radio.near }
    func send(_ f: [UInt8]) async -> Bool {
        guard open else { return false }
        let r = ask("tx \(radio.id) " + hex(f))
        if r == "gone" { radio.near = false; return true }
        if r == "fail" { radio.near = false; return false }
        if r != "-" { for part in r.split(separator: ",") { waiting.append(bytes(part)) } }
        return true
    }
    func receive(within ms: Int) async -> [UInt8]? { waiting.isEmpty ? nil : waiting.removeFirst() }
    func close() async { waiting = [] }
}

func hex(_ b: [UInt8]) -> String { b.map { String(format: "%02x", $0) }.joined() }
func bytes(_ s: Substring) -> [UInt8] { let h = Array(s.utf8); return stride(from: 0, to: h.count - 1, by: 2).map { UInt8(String(decoding: h[$0...$0 + 1], as: UTF8.self), radix: 16)! } }

final class Radio: Finder, Wire, @unchecked Sendable {
    let id: String, how: String
    var near = false, on = true, allowed = true, blocked = false, listening = false
    private var waiting: [[UInt8]] = []
    init(_ id: String, _ how: String) { self.id = id; self.how = how }

    func obstacle() async -> String? { !allowed ? "MX Bridge isn't allowed to use Bluetooth. Allow it in Settings." : !on ? "Bluetooth is off." : nil }
    func mouseIsHere() async -> Bool { near && on }
    func open() async -> Wire? {
        guard on, allowed, !blocked else { return nil }
        if how == "mac" || how == "bolt" { return near || how == "bolt" ? await FrameWire.find(on: Cable(self)) : nil }
        return near ? self : nil
    }

    func send(_ m: [UInt8]) async -> Bool {
        guard near else { return false }
        let r = ask("tx \(id) " + hex(m))
        if r == "gone" { near = false; return true }
        if r == "fail" { near = false; return false }
        if r == "-" { return true }
        for part in r.split(separator: ",") { waiting.append(bytes(part)) }
        return true
    }
    func receive(within ms: Int) async -> [UInt8]? { waiting.isEmpty ? nil : waiting.removeFirst() }
    func listen(_ on: Bool) async -> Bool { guard near else { return false }; listening = on; return true }
    func gone(within ms: Int) async -> Bool { !near }
    func plainBattery() async -> Int? { nil }
    func close() async { waiting = [] }
}

@MainActor final class Device {
    let radio: Radio, bridge: Bridge
    var told = "", stored = Knowledge(), prefs = Preferences()
    init(_ id: String, _ how: String, _ knows: Knowledge = Knowledge()) {
        radio = Radio(id, how)
        bridge = Bridge(finder: radio, knows: knows, preferences: { Preferences() })
        stored = knows
        bridge.save = { [weak self] in self?.stored = $0 }
        bridge.notified = { [weak self] in self?.told = $0 + ": " + $1 }
    }

    func show(_ answer: String = "") -> String {
        let k = bridge.knows
        func q(_ s: String) -> String { String(decoding: try! JSONEncoder().encode(s), as: UTF8.self) }
        let looks = (0..<3).map { i in bridge.look(i).map { q($0.rawValue.capitalized) } ?? "null" }.joined(separator: ",")
        return "ok {\"place\":\(q(k.place.rawValue.capitalized)),\"this\":\(k.thisSlot),\"active\":\(k.active),\"looks\":[\(looks)],\"message\":\(q(answer.isEmpty ? bridge.message : answer)),\"told\":\(q(told)),\"percent\":\(k.percent ?? -1),\"charging\":\(k.charging),\"stale\":\(k.stale),\"open\":0,\"replies\":\(radio.listening ? 1 : 0)}"
    }
}

var all: [String: Device] = [:]
Clock.now = { start.addingTimeInterval(at / 1000) }

while let line = readLine() {
    let c = line.split(separator: " ").map(String.init), id = c.count > 1 ? c[1] : ""
    var reply = "ok {}"
    switch c.first ?? "" {
    case "quit": exit(0)
    case "clear": all = [:]
    case "time": at = Double(id)!
    case "new": all[id] = Device(id, c[2]); reply = all[id]!.show()
    default:
        guard let d = all[id] else { reply = "bad no such device"; break }
        var answer = ""
        switch c[0] {
        case "check": d.radio.near = true; if case .problem(let p) = await d.bridge.check() { answer = p }
        case "near":
            let now = c[2] == "1"
            d.radio.near = now
            if now { await d.bridge.arrived() } else { d.radio.listening = false; d.bridge.left() }
        case "tick": await d.bridge.tick()
        case "battery": await d.bridge.readBattery()
        case "tap":
            // Taps in one go arrive while the first is still being handled, as from a finger.
            await withTaskGroup(of: Void.self) { g in for t in c[2].split(separator: ",") { let slot = Int(t)!; g.addTask { await d.bridge.switchTo(slot) } } }
        case "bluetooth": d.radio.on = c[2] == "1"
        case "permission": d.radio.allowed = c[2] == "1"
        case "block": d.radio.blocked = c[2] == "1"
        case "restart":
            let r = d.radio, fresh = Device(id, r.how, d.stored)
            fresh.radio.near = r.near; fresh.radio.on = r.on; fresh.radio.allowed = r.allowed; fresh.radio.blocked = r.blocked
            all[id] = fresh
            if r.near { await fresh.bridge.arrived() } else { fresh.bridge.left() }
        default: reply = "bad unknown command"
        }
        if reply == "ok {}" { reply = all[id]!.show(answer) }
    }
    print(reply)
    fflush(stdout)
}
