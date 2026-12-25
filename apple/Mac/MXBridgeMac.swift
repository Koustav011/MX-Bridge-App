// The Mac app: a figure in the menu bar, a panel with the three channels, and the Control Center.

import MXBridgeCore
import SwiftUI

@main
struct MXBridgeMac: App {
    @NSApplicationDelegateAdaptor(Delegate.self) private var delegate
    @ObservedObject private var model = AppModel.shared

    var body: some SwiftUI.Scene {
        MenuBarExtra { Panel(model: model) } label: {
            Image(systemName: model.face.charging ? "computermouse.fill" : "computermouse")
            if model.preferences.showBattery, model.face.percent != nil { Text(model.face.figure) }
        }
        .menuBarExtraStyle(.window)
        Window("MX Bridge Control Center", id: "center") { ControlCenter(model: model).frame(minWidth: 720, minHeight: 560) }
            .defaultSize(width: 860, height: 700)
    }
}

final class Delegate: NSObject, NSApplicationDelegate {
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }
    #if MXB_DEMO
    func applicationDidFinishLaunching(_ notification: Notification) { Task { @MainActor in await Tour.run() } }
    #endif
}

struct Panel: View {
    @ObservedObject var model: AppModel
    @Environment(\.openWindow) private var openWindow

    var body: some View {
        VStack(spacing: 10) {
            Card(face: model.face, preferences: model.preferences, size: .large) { slot, v in
                AnyView(Button { Task { await model.move(to: slot) } } label: { v.frame(height: 44) }.buttonStyle(.plain))
            }
            if !model.answer.isEmpty { Text(model.answer).font(.footnote).foregroundStyle(.secondary).frame(maxWidth: .infinity, alignment: .leading).fixedSize(horizontal: false, vertical: true) }
            HStack {
                Button("Control Center\u{2026}") { openWindow(id: "center"); NSApp.activate(ignoringOtherApps: true) }
                Button(model.face.slots.isEmpty ? "Check the mouse" : "Check again") { Task { await model.check() } }.disabled(model.checking)
                Spacer()
                Button("Quit") { NSApp.terminate(nil) }
            }
        }
        .padding(12)
        .frame(width: 344)
        .onAppear { Task { await model.opened() } }
    }
}
