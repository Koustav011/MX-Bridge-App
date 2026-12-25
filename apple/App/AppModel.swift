// The one model behind every window. It owns the settings and the bridge to the mouse.

import MXBridgeCore
import SwiftUI
import UserNotifications

@MainActor
final class AppModel: ObservableObject {
    static let shared = AppModel()

    @Published private(set) var preferences: Preferences
    @Published private(set) var face: Face
    @Published private(set) var answer = ""             // what the last check said
    @Published private(set) var checking = false
    let bridge: Bridge
    let radio: Radio
    private var clock: Timer?

    private init() {
        let p = Store.preferences, k = Store.knowledge
        preferences = p
        face = k.face(p)
        radio = Radio()
        bridge = Bridge(finder: radio.finder, knows: k) { Store.preferences }
        bridge.save = { Store.knowledge = $0 }
        bridge.changed = { [weak self] in self?.show() }
        bridge.notified = { title, text in Notice.post(title, text) }
        radio.arrived = { [weak self] in Task { @MainActor in await self?.bridge.arrived() } }
        radio.left = { [weak self] in Task { @MainActor in self?.bridge.left() } }
        clock = Timer.scheduledTimer(withTimeInterval: 5, repeats: true) { [weak self] _ in Task { @MainActor in await self?.tick() } }
        if k.known { radio.start() }                    // the first time waits for the person, because it asks for permission
    }

    private func tick() async {
        await radio.look(here: bridge.knows.place == .here)
        await bridge.tick()
    }

    /// Someone is looking now.
    func opened() async { await radio.look(here: bridge.knows.place == .here, atOnce: true) }

    private func show() {
        let now = bridge.face
        guard now != face else { return }
        let news = (now.percent, now.slots.map(\.look), now.slots.map(\.name)) != (face.percent, face.slots.map(\.look), face.slots.map(\.name)) || now.charging != face.charging
        face = now
        if news { Widgets.refresh() }
    }

    func check() async {
        guard !checking else { return }
        checking = true
        answer = "Asking the mouse\u{2026}"
        radio.start()
        switch await bridge.check() {
        case .ok: answer = "The mouse answered: \(face.slots.count) paired \(face.slots.count == 1 ? "device" : "devices"), battery \(face.figure)."
        case .problem(let why): answer = why
        }
        checking = false
    }

    func move(to slot: Int) async { radio.start(); await bridge.switchTo(slot) }

    /// Takes over new settings at once. Nothing in here can reach the mouse.
    func apply(_ p: Preferences) {
        Store.preferences = p
        preferences = p
        show()
        Widgets.refresh()
        if p.low || p.critical || p.full { Notice.allow() }
    }
}

enum Notice {
    static func allow() { UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) { _, _ in } }
    static func post(_ title: String, _ text: String) {
        let c = UNMutableNotificationContent()
        c.title = title
        c.body = text
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) { yes, _ in
            if yes { UNUserNotificationCenter.current().add(UNNotificationRequest(identifier: "battery", content: c, trigger: nil)) }
        }
    }
}
