import AppKit
import MXBridgeCore
import ServiceManagement

/// What is different on a Mac.
enum Platform {
    static let kind = DeviceKind.macOS
    static let hasOpacity = true
    static let checkHint = "Bring the mouse to this Mac first, over Bluetooth or a Logi Bolt receiver. The check only reads. It never moves the mouse and never pairs anything."
    static let batteryHint = "Read when the mouse arrives, then at this interval while it is here. The percentage also stands in the menu bar."
    static let limits = [
        "A solid mark means the mouse answered here. After a switch this Mac shows an arrow, because it can't see whether the other device took it.",
        "If the mouse comes back within nine seconds, nobody took it, and MX Bridge says so.",
        "A Mac without the mouse can't fetch it. Use the device that has it, or the button under the mouse.",
    ]
    @MainActor static var systemIsDark: Bool { NSApp.effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua }
    static func words(_ d: DeviceKind) -> String { d.words }

    static let canStartAtLogin = true
    static var startsAtLogin: Bool { SMAppService.mainApp.status == .enabled }
    static func startAtLogin(_ on: Bool) -> String? {
        do { if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }; return nil }
        catch { return "macOS didn't allow it: \(error.localizedDescription) Move MX Bridge to the Applications folder and try again." }
    }
}

enum Widgets { static func refresh() {} }
