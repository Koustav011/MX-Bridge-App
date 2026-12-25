import Foundation
import XCTest
@testable import MXBridgeCore

/// The profile files are the same set that the Windows and Android tests read.
final class ProfileTests: XCTestCase {
    let corpus = URL(fileURLWithPath: ProcessInfo.processInfo.environment["MXB_PROFILES"] ?? URL(fileURLWithPath: #filePath).appendingPathComponent("../../../../../tests/profiles").standardized.path)
    func files(_ kind: String) throws -> [(String, String)] {
        try FileManager.default.contentsOfDirectory(at: corpus.appendingPathComponent(kind), includingPropertiesForKeys: nil).sorted { $0.path < $1.path }.map { ($0.lastPathComponent, String(decoding: try Data(contentsOf: $0), as: UTF8.self)) }
    }

    func testAccepted() throws {
        let valid = try files("valid")
        XCTAssertGreaterThanOrEqual(valid.count, 28)
        for (name, text) in valid {
            let a = try Profile.read(text)
            let w = Profile.write(a, last: .macOS)
            XCTAssertEqual(try Profile.read(w), a, name)
            // Into this device's settings and out again: nothing it has a setting for is lost.
            for kind in [DeviceKind.macOS, .iPhone, .iPad] {
                var p = Preferences()
                let was = a[kind]!
                was.takeAll(&p) { _ in "" }
                let back = try Profile.read(Profile.export(p, from: kind, startAtLogin: was.startAtLogin) { _ in "" })[kind]!
                XCTAssertEqual([back.theme, back.mode, back.refresh, "\(back.opacity)", "\(back.showMouse)\(back.showBattery)\(back.low)\(back.critical)\(back.full)\(back.startAtLogin)"], [was.theme, was.mode, was.refresh, "\(was.opacity)", "\(was.showMouse)\(was.showBattery)\(was.low)\(was.critical)\(was.full)\(was.startAtLogin)"], name)
                XCTAssertEqual(back.channels.map(\.label), was.channels.map(\.label), name)
                XCTAssertEqual(back.channels.map(\.icon), was.channels.map(\.icon), name)
            }
        }
    }

    func testRefused() throws {
        for kind in ["invalid", "strict"] { for (name, text) in try files(kind) { XCTAssertThrowsError(try Profile.read(text), name) { XCTAssertTrue($0 is Refused) } } }
        for s in ["{\"a\":1}{", "[1,]", "{,}", "[01]", "\"\\x\"", "\"\t\"", "[NaN]", "'a'", "{\"a\":1,\"a\":2}", String(repeating: "[", count: 50) + String(repeating: "]", count: 50), "tru", "[1 2]", "\"open", "1e999", "", "-", "\"\\u12\""] { XCTAssertThrowsError(try JSON.read(s), s) }
        XCTAssertEqual(try JSON.read("\"\\u0041\\n\\\\\\\"\\/\u{9AC}\""), .text("A\n\\\"/\u{9AC}"))
        let odd = "\u{9AC} \"x\" \\ \u{1F5B1}"
        XCTAssertEqual(try JSON.read(JSON.quote(odd)), .text(odd))
    }

    func testExportSaysNothingPrivate() throws {
        var p = Preferences()
        p.names[0] = "Desk"; p.theme = .iris; p.mode = .dark
        let text = Profile.export(p, from: .iPhone) { _ in "Someone's iPhone" }
        for word in ["Someone", "battery\"", "percent", "address", "stored", "place"] { XCTAssertFalse(text.contains(word), word) }
        let a = try Profile.read(text)
        XCTAssertEqual(a[.windows]!.theme + a[.windows]!.mode, "irisdark")
        XCTAssertEqual(a[.windows]!.channels[0].label, "")
        XCTAssertEqual(a[.iPhone]!.channels[0], .init(label: "Desk", icon: "phone", shortcut: ""))
    }

    func testThemeOnlyAndReset() {
        var p = Preferences(), from = Profile()
        p.names[1] = "Tab"; p.low = false
        from.theme = "signal"; from.mode = "dark"; from.low = true; from.opacity = 60
        from.takeTheme(&p)
        XCTAssertEqual(p.theme, .signal); XCTAssertEqual(p.mode, .dark); XCTAssertFalse(p.low); XCTAssertEqual(p.opacity, 100)
        XCTAssertEqual(Profile.differences(Preferences(), p).count, 4)
        p.reset()
        XCTAssertEqual(p.theme, .studio); XCTAssertEqual(p.names[1], "Tab"); XCTAssertTrue(p.low)
        p.choose(.iris); XCTAssertEqual(p.mode, .original); p.choose(.studio); XCTAssertEqual(p.mode, .system)
    }
}

final class KnowledgeTests: XCTestCase {
    override func tearDown() { Clock.now = { Date() } }

    func testNineSeconds() {
        let start = Date(timeIntervalSince1970: 1_798_243_200)
        var now = start, k = Knowledge()
        Clock.now = { now }
        var r = Reading(); r.current = 0; r.count = 3; r.paired = [true, true, nil]
        k.learn(r); k.sent(to: 1)
        now = start.addingTimeInterval(8.999); XCTAssertTrue(k.cameBackEarly)
        now = start.addingTimeInterval(9); XCTAssertFalse(k.cameBackEarly)
        XCTAssertEqual(k.active, 1); XCTAssertTrue(k.shown(2)); XCTAssertFalse(k.shown(3))
        k.left(); XCTAssertEqual(k.place, .sent)
    }

    func testBattery() {
        XCTAssertEqual(Power.of(0x1004, [54, 4, 0, 0]), Power(percent: 54, state: .inUse))
        XCTAssertEqual(Power.of(0x1004, [0, 8, 3, 0]), Power(percent: 100, state: .full))
        XCTAssertNil(Power.of(0x1004, [0, 0, 5, 0])); XCTAssertNil(Power.of(0x1004, nil))
        XCTAssertEqual(Power.of(0x1000, [60, 50, 4])?.state, .charging)
        var k = Knowledge(), told: [Knowledge.Warning] = []
        for p in [51, 21, 20, 19, 10, 9, 25, 20] { k.learn(Power(percent: p, state: .inUse)); if let w = k.warning() { told.append(w) } }
        k.learn(Power(percent: 20, state: .charging)); XCTAssertNil(k.warning())
        for _ in 0..<2 { k.learn(Power(percent: 100, state: .full)); if let w = k.warning() { told.append(w) } }
        XCTAssertEqual(told, [.low, .critical, .low, .full])
    }

    func testSavedAndReadAgain() throws {
        var k = Knowledge(), r = Reading(); r.current = 1; r.count = 3; r.names = ["A", "B", ""]; r.power = Power(percent: 40, state: .inUse); k.learn(r)
        XCTAssertEqual(try JSONDecoder().decode(Knowledge.self, from: JSONEncoder().encode(k)), k)
        var p = Preferences(); p.icons[2] = .usb; p.mode = .original
        XCTAssertEqual(try JSONDecoder().decode(Preferences.self, from: JSONEncoder().encode(p)), p)
    }
}
