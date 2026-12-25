import XCTest
@testable import MXBridgeCore

final class FaceTests: XCTestCase {
    func testColoursCanBeRead() {
        for id in ThemeID.allCases { for p in [Skin.of(id).light, Skin.of(id).dark] {
            let n = "\(id) \(p.isDark ? "dark" : "light")"
            XCTAssertGreaterThanOrEqual(p.ink.contrast(p.back), 4.5, n)
            XCTAssertGreaterThanOrEqual(p.onActive.contrast(p.active), 4.5, n)
            XCTAssertGreaterThanOrEqual(p.ink.contrast(p.second), 4.5, n)
            if id != .studio { XCTAssertGreaterThanOrEqual(p.quiet.contrast(p.back), 4.5, n); for b in [0, 11, 21] { XCTAssertGreaterThanOrEqual(p.battery(b).contrast(p.back), 4.4, "\(n) \(b)") } }
        } }
        let s = Skin.of(.studio)
        XCTAssertEqual(s.palette(.system, systemIsDark: true).isDark, true); XCTAssertEqual(s.palette(.original, systemIsDark: true).isDark, false); XCTAssertEqual(Skin.of(.iris).palette(.original, systemIsDark: false).isDark, true)
        for (n, t) in [(10, s.light.red), (11, s.light.orange), (20, s.light.orange), (21, s.light.amber), (50, s.light.amber), (51, s.light.green)] { XCTAssertEqual(s.light.battery(n), t) }
    }

    func testFaces() {
        var k = Knowledge(), r = Reading()
        XCTAssertEqual(k.face(Preferences()).slots, []); XCTAssertEqual(k.face(Preferences()).figure, "--%")
        r.count = 3; r.current = 2; r.paired = [true, false, true]; r.names = ["Desk PC", "", ""]; r.power = Power(percent: 54, state: .inUse)
        k.learn(r)
        let f = k.face(Preferences())
        XCTAssertEqual(f.slots.map(\.id), [0, 2]); XCTAssertEqual(f.slots.map(\.look), [.none, .connected]); XCTAssertEqual(f.slots[1].name, "This device"); XCTAssertEqual(f.figure, "54%"); XCTAssertFalse(f.stale)
        k.sent(to: 0)
        XCTAssertEqual(k.face(Preferences()).slots[0].look, .sent); XCTAssertTrue(k.face(Preferences()).stale); XCTAssertEqual(k.face(Preferences()).summary, "Sent to Desk PC")
        for s in Face.Scene.allCases { XCTAssertEqual(Face.sample(s, Preferences()).slots.count, 3) }
        XCTAssertEqual(Dots.lit("8").count, 17 - 0); XCTAssertEqual(Set(Dots.lit("54%").map(\.x)).max(), 16)
    }

    func testMailbox() async {
        let m = Mailbox<Int>()
        m.put(1); m.put(2)
        let a = await m.take(within: 10), b = await m.take(within: 10), c = await m.take(within: 20)
        XCTAssertEqual([a, b, c], [1, 2, nil])
        DispatchQueue.global().asyncAfter(deadline: .now() + 0.05) { m.put(3) }
        let d = await m.take(within: 2000)
        XCTAssertEqual(d, 3)
    }
}
