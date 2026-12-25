import MXBridgeCore
import UIKit
import WidgetKit

/// What is different on an iPhone and an iPad.
@MainActor
enum Platform {
    nonisolated static var kind: DeviceKind { MainActor.assumeIsolated { UIDevice.current.userInterfaceIdiom == .pad ? .iPad : .iPhone } }
    static let hasOpacity = false                       // iOS draws the background of every widget solid
    static let checkHint = "Bring the mouse to this device first. The check only reads. It never moves the mouse and never pairs anything. Whether iOS lets an app talk to this mouse hasn't been confirmed yet, so this check comes first."
    static let batteryHint = "Read while MX Bridge is open. iOS doesn't let it read the mouse in the background, so the widget shows the last reading."
    static let limits = [
        "A widget can't talk to the mouse by itself. When you tap a device, MX Bridge opens, sends the mouse, and you go back.",
        "A solid mark means the mouse answered here. After a switch you see an arrow, because this device can't see whether the other one took it.",
        "A device without the mouse can't fetch it. Use the device that has it, or the button under the mouse.",
    ]
    static var systemIsDark: Bool { UITraitCollection.current.userInterfaceStyle == .dark }
    static func words(_ d: DeviceKind) -> String { d.words }
    static let canStartAtLogin = false
    static let startsAtLogin = false
    static func startAtLogin(_ on: Bool) -> String? { nil }
}

enum Widgets { static func refresh() { WidgetCenter.shared.reloadAllTimelines() } }
