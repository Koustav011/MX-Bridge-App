import AppIntents

struct BridgeShortcuts: AppShortcutsProvider {
    static var appShortcuts: [AppShortcut] {
        AppShortcut(intent: MoveMouse(), phrases: ["Move my mouse with \(.applicationName)"], shortTitle: "Move the mouse", systemImageName: "computermouse")
    }
}
