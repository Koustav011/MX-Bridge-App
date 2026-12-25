// Presses the real app's buttons in the simulator, on an iPhone and on an iPad. The mouse is made up (test build only).

import XCTest

final class PhoneChecks: XCTestCase {
    let app = XCUIApplication()

    override func setUp() { continueAfterFailure = true; app.launch() }

    func shot(_ name: String) { let a = XCTAttachment(screenshot: XCUIScreen.main.screenshot()); a.name = name; a.lifetime = .keepAlways; add(a) }
    func id(_ s: String) -> XCUIElement { app.descendants(matching: .any).matching(identifier: s).firstMatch }
    func said(_ s: String, _ file: StaticString = #filePath, _ line: UInt = #line) { XCTAssertTrue(app.staticTexts[s].waitForExistence(timeout: 5), "not said: " + s, file: file, line: line) }

    func reach(_ e: XCUIElement) {
        XCTAssertTrue(e.waitForExistence(timeout: 5) || { app.swipeUp(); return e.waitForExistence(timeout: 3) }(), "\(e) isn't there")
        for _ in 0..<5 where !e.isHittable { app.swipeUp() }
    }

    /// On a phone the list of pages is one step back. On an iPad it stands beside the page or behind a button.
    func open(_ page: String) {
        let e = id("page-" + page), title = app.navigationBars[page].firstMatch
        for _ in 0..<4 {
            if e.waitForExistence(timeout: 2) {
                usleep(400_000)
                if e.exists { e.tap() }
                if title.waitForExistence(timeout: 3) { return }
            } else {
                let list = app.navigationBars.buttons.firstMatch
                if list.exists { list.tap() }
            }
        }
        XCTFail("no page " + page)
    }

    func testEverything() {
        reach(id("check")); id("check").tap()
        said("The mouse answered: 3 paired devices, battery 54%.")
        XCTAssertEqual(id("sent").label, "0-none,none,connected", "the check finds the mouse and sends nothing")
        shot("mouse")

        open("Appearance")
        for theme in ["graphite", "iris", "porcelain", "glacier", "signal", "studio"] {
            for _ in 0..<3 where !id("theme-" + theme).isHittable { app.swipeDown() }
            reach(id("theme-" + theme)); id("theme-" + theme).tap()
            XCTAssertTrue(id("apply").isEnabled, theme + " can be applied")
            shot("trying-" + theme)
            id("apply").tap(); said("Applied.")
            XCTAssertFalse(id("apply").isEnabled, theme + " is in use")
        }
        // Cancel leaves everything as it was.
        for _ in 0..<3 where !id("theme-iris").isHittable { app.swipeDown() }
        reach(id("theme-iris")); id("theme-iris").tap(); id("cancel").tap(); said("Nothing was changed."); XCTAssertFalse(id("apply").isEnabled)
        // Reset asks first.
        reach(id("theme-signal")); id("theme-signal").tap(); id("apply").tap(); said("Applied.")
        id("reset").tap(); shot("reset")
        app.buttons["Use the usual settings"].firstMatch.tap(); said("The usual settings are ready. Apply keeps them."); id("apply").tap(); said("Applied.")

        for page in ["Devices", "Behaviour", "Battery", "Profiles"] { open(page); sleep(1); shot(page.lowercased()) }
        XCTAssertEqual(id("sent").label, "0-none,none,connected", "no setting ever moved the mouse")

        open("Mouse")
        reach(id("channel-1")); id("channel-1").tap()
        let gone = NSPredicate(format: "label == %@", "1-sent,none,none")
        XCTAssertEqual(XCTWaiter.wait(for: [XCTNSPredicateExpectation(predicate: gone, object: id("sent"))], timeout: 8), .completed, "one command, shown as sent and not as connected: " + id("sent").label)
        shot("sent")

        // Kept after closing the app.
        open("Appearance"); reach(id("theme-iris")); id("theme-iris").tap(); id("apply").tap(); said("Applied.")
        app.terminate(); app.launch(); sleep(1); shot("after-restart")
        open("Appearance"); reach(id("theme-iris")); XCTAssertTrue(id("theme-iris").isSelected, "Iris is still chosen after a restart")
    }

    func testTurnedAndLargeText() {
        app.terminate()
        app.launchArguments = ["-UIPreferredContentSizeCategoryName", "UICTContentSizeCategoryAccessibilityL"]
        app.launch(); shot("large-text"); open("Appearance"); shot("large-text-appearance")
        XCUIDevice.shared.orientation = .landscapeLeft; sleep(1); shot("turned"); XCUIDevice.shared.orientation = .portrait
    }
}
