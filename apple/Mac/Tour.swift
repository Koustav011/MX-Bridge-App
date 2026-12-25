#if MXB_DEMO
// Only in the test build: shows every theme in the real windows, checks what the app says, and saves pictures.

import AppKit
import MXBridgeCore
import SwiftUI

@MainActor
enum Tour {
    static var good = 0, bad = 0, out = URL(fileURLWithPath: NSTemporaryDirectory())
    static func eq<T: Equatable>(_ a: T, _ b: T, _ what: String) { if a == b { good += 1 } else { bad += 1; print("FAIL \(what): got \(a), want \(b)") } }

    static func picture(_ view: some View, _ size: CGSize, _ name: String, dark: Bool) async {
        let w = NSWindow(contentRect: CGRect(origin: CGPoint(x: 40, y: 40), size: size), styleMask: [.titled, .closable], backing: .buffered, defer: false)
        w.isReleasedWhenClosed = false
        w.title = "MX Bridge Control Center"
        w.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
        w.contentView = NSHostingView(rootView: view)
        NSApp.activate(ignoringOtherApps: true)
        w.makeKeyAndOrderFront(nil)
        try? await Task.sleep(nanoseconds: 900_000_000)
        let file = out.appendingPathComponent(name + ".png"), camera = Process()
        camera.executableURL = URL(fileURLWithPath: "/usr/sbin/screencapture")
        camera.arguments = ["-x", "-o", "-l\(w.windowNumber)", file.path]
        try? camera.run()
        camera.waitUntilExit()
        if !FileManager.default.fileExists(atPath: file.path), let v = w.contentView, let b = v.bitmapImageRepForCachingDisplay(in: v.bounds) {
            v.cacheDisplay(in: v.bounds, to: b)
            try? b.representation(using: .png, properties: [:])?.write(to: file)
        }
        w.close()
    }

    static func run() async {
        guard let dir = ProcessInfo.processInfo.environment["MXB_OUT"] else { return }
        out = URL(fileURLWithPath: dir)
        let model = AppModel.shared, mouse = DemoMouse.shared
        await model.check()
        eq(model.face.slots.map(\.look), [.none, .none, .connected], "the check finds the mouse here"); eq(model.face.figure, "54%", "and its battery")
        for id in ThemeID.allCases { for mode in [ColourMode.light, .dark] {
            var p = model.preferences
            p.theme = id; p.mode = mode
            model.apply(p)
            eq(Store.preferences.theme, id, "\(id) is saved at once"); eq(model.preferences.mode, mode, "\(id) \(mode) in use")
            await picture(Panel(model: model), CGSize(width: 344, height: 380), "panel-\(id.rawValue)-\(mode.rawValue)", dark: mode == .dark)
        } }
        eq(mouse.moves, 0, "twelve looks later, nothing was sent to the mouse")
        for page in Page.allCases { await picture(ControlCenter(model: model, start: page), CGSize(width: 860, height: 700), "center-\(page.rawValue)", dark: false) }
        eq(mouse.moves, 0, "nor by opening the pages")
        await model.move(to: 0)
        eq(model.face.slots.map(\.look), [.sent, .none, .none], "sent, not connected"); eq(mouse.moves, 1, "one command")
        await picture(Panel(model: model), CGSize(width: 344, height: 380), "panel-sent", dark: false)
        mouse.comeBack()
        try? await Task.sleep(nanoseconds: 600_000_000)
        await model.bridge.arrived()
        eq(model.face.slots.map(\.look), [.failed, .none, .connected], "back within nine seconds: nobody took it")
        await picture(Panel(model: model), CGSize(width: 344, height: 380), "panel-failed", dark: false)
        print("\(good) passed, \(bad) failed")
        NSApp.terminate(nil)
    }
}
#endif
