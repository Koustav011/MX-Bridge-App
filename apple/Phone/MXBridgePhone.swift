// The iPhone and iPad app. One column on a phone, two on a tablet.

import MXBridgeCore
import SwiftUI

@main
struct MXBridgePhone: App {
    @ObservedObject private var model = AppModel.shared
    @Environment(\.scenePhase) private var phase

    var body: some SwiftUI.Scene {
        WindowGroup {
            ControlCenter(model: model)
                #if MXB_DEMO
                .overlay(alignment: .bottomTrailing) { Text("\(DemoMouse.shared.moves)-\(model.face.slots.map(\.look.rawValue).joined(separator: ","))").font(.system(size: 6)).opacity(0.02).accessibilityIdentifier("sent") }
                #endif
        }
        .onChange(of: phase) { _, now in if now == .active, model.bridge.knows.known { Task { await model.wake() } } }
    }
}

extension AppModel {
    /// Back in front: is the mouse still here?
    func wake() async {
        radio.start()
        guard await radio.finder.obstacle() == nil else { return }
        if await radio.finder.mouseIsHere() { await bridge.arrived() } else { bridge.left() }
    }
}
