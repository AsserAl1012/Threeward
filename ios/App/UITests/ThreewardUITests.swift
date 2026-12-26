import XCTest

/// The play-test. Starts the app in the Simulator and walks the main path the way a person
/// would, saving a screenshot at every step and checking each screen shows what it should.
/// The GitHub build uploads the screenshots as the iphone-playtest download.
///
/// It uses the shared test vault, tests/fixture-vault.pv, and its public 12 words from
/// tests/fixture.json. Made-up data, nothing real.
///
/// Face ID is left out: the Simulator cannot be relied on to answer it. The PIN is tried with an
/// ordinary key, as the Simulator has no security chip (see PinKey.swift).
final class ThreewardUITests: XCTestCase {
    private let phrase = "robot update wood buffalo behind later dismiss loyal brass trust eye shadow"

    @MainActor
    func testMainPath() throws {
        continueAfterFailure = false

        let fixture = try XCTUnwrap(
            Bundle(for: ThreewardUITests.self).path(forResource: "fixture-vault", ofType: "pv"),
            "tests/fixture-vault.pv is not in the test bundle")

        let app = XCUIApplication()
        // Debug builds only: "Choose your vault file" takes this file instead of opening the
        // system file picker, then imports it the same way. See UnlockView.chooseFile.
        app.launchArguments = ["-importVault", fixture]
        app.launch()

        // A Simulator still holding the vault from an earlier run: wipe it with the app's own button.
        if app.buttons["Forget this phone"].exists { forgetThisPhone(app) }

        // 1. Nothing on the phone yet.
        step("01-first-screen", shows: app.buttons["Choose your vault file"])
        XCTAssertTrue(text(in: app, "Back up").exists, "the first screen should say to use Back up")

        // 2. Bring the test vault in. With no Face ID or PIN yet, the 12 words are the way in.
        tap(app.buttons["Choose your vault file"])
        step("02-unlock-screen", shows: app.buttons["Open my vault"])

        // 3. Type the 12 words. What was typed before leaving the app is gone when it comes back.
        let words = app.textViews.firstMatch
        type("robot", into: words)
        leaveAndComeBack(app)
        XCTAssertTrue(words.waitForExistence(timeout: 10))
        XCTAssertEqual(words.value as? String, "")
        type(phrase, into: words)
        step("03-twelve-words-typed", shows: words)
        XCTAssertEqual(words.value as? String, phrase)

        // 4. Open. Argon2id takes a moment. The app then asks what else may open the vault.
        tap(app.buttons["Open my vault"])
        step("04-ways-in", shows: text(in: app, "What else may open your vault here?"), timeout: 60)

        // 5. A PIN that thieves try first is not taken. A better one is.
        choosePin("123456", in: app)
        step("05-easy-pin-refused", shows: text(in: app, "Too easy to guess"))

        // 6.
        choosePin("482913", in: app)
        step("06-pin-is-on", shows: text(in: app, "A PIN is on"), timeout: 60)
        tap(app.buttons["Done"])

        // 7. The list: both live entries with who they are for, and not the deleted one.
        step("07-vault-list", shows: text(in: app, "github.com"))
        XCTAssertTrue(text(in: app, "fixture-user").exists)
        XCTAssertTrue(text(in: app, "bank.example").exists)
        XCTAssertTrue(text(in: app, "fixture@example.com").exists)
        XCTAssertFalse(text(in: app, "deleted.example").exists, "a deleted entry must not be listed")

        // 8. Search.
        type("bank", into: app.searchFields.firstMatch)
        waitUntilGone(text(in: app, "github.com"))
        step("08-search", shows: text(in: app, "bank.example"))

        // 9. Open it. The password starts hidden.
        tap(text(in: app, "bank.example"))
        step("09-entry", shows: app.buttons["Show password"])
        XCTAssertTrue(text(in: app, "fixture@example.com").exists)
        XCTAssertTrue(text(in: app, "second line").exists, "the notes should show")
        XCTAssertTrue(text(in: app, "\u{2022}\u{2022}\u{2022}").exists, "the password should show as dots")
        XCTAssertFalse(text(in: app, "fixture-pass-2").exists, "the password should start hidden")

        // 10. Show the password.
        tap(app.buttons["Show password"])
        step("10-password-shown", shows: text(in: app, "fixture-pass-2"))

        // 11. Back to the list, close the search if it is still open (it hides the Lock button), lock.
        tap(app.navigationBars.buttons.element(boundBy: 0))
        let cancel = app.buttons["Cancel"]
        if cancel.waitForExistence(timeout: 3) { cancel.tap() }
        tap(app.buttons["Lock"])
        step("11-locked", shows: app.buttons["Unlock with PIN"])
        XCTAssertFalse(text(in: app, "github.com").exists, "nothing from the vault should show once locked")

        // 12. A wrong PIN is counted.
        unlockWithPin("582914", in: app)
        step("12-wrong-pin", shows: text(in: app, "After 9 more wrong tries"), timeout: 60)

        // 13. The right one opens it.
        unlockWithPin("482913", in: app)
        step("13-opened-with-pin", shows: text(in: app, "github.com"), timeout: 60)

        // 14. Leaving the app locks it.
        leaveAndComeBack(app)
        step("14-locked-after-leaving", shows: app.buttons["Unlock with PIN"])

        // 15. Start it again, now locking after 45 seconds instead of five minutes. (Not sooner: the slow Mac can
        // take that long between two touches.) The vault and its PIN are still there. While somebody touches the
        // app, it stays open.
        app.launchArguments += ["-lockAfter", "45"]
        app.launch()
        unlockWithPin("482913", in: app)
        XCTAssertTrue(text(in: app, "github.com").waitForExistence(timeout: 60))
        let longEnough = Date().addingTimeInterval(60)
        while Date() < longEnough { app.swipeUp() }
        step("15-open-while-touched", shows: text(in: app, "github.com"))

        // 16. Left alone, it locks itself.
        step("16-locked-by-itself", shows: app.buttons["Unlock with PIN"], timeout: 120)

        // 17. An older copy of the vault is not let in. There is only one copy here, so the phone's record of what
        // it has seen is made newer instead.
        let record = try recordOfWhatWasSeen()
        let written = try String(contentsOf: record, encoding: .utf8)
        let newer = written.replacingOccurrences(of: "\"revision\":", with: "\"revision\":9")
        XCTAssertNotEqual(written, newer)
        try Data(newer.utf8).write(to: record)
        tap(app.buttons["Bring over a newer vault file"])
        step("17-older-copy-refused", shows: text(in: app, "older than the one this phone last saw"))

        // 18. With that record damaged there is no telling what is old, so nothing is let in.
        try Data("damaged".utf8).write(to: record)
        tap(app.buttons["Bring over a newer vault file"])
        step("18-damaged-record", shows: text(in: app, "record of your vault is damaged"))

        // 19. Forget this phone asks first.
        tap(app.buttons["Forget this phone"])
        step("19-forget-asks-first", shows: app.alerts.buttons["Forget"])
        tap(app.alerts.buttons["Cancel"])
        forgetThisPhone(app)

        // 20. After that there is nothing on it, and the vault can be brought over again.
        step("20-forgotten", shows: app.buttons["Choose your vault file"])
        tap(app.buttons["Choose your vault file"])
        XCTAssertTrue(app.buttons["Open my vault"].waitForExistence(timeout: 10))

        // 21. The icon among the other apps. They fill the first page, so it is on the second.
        XCUIDevice.shared.press(.home)
        let home = XCUIApplication(bundleIdentifier: "com.apple.springboard")
        let icon = home.icons["Threeward"].firstMatch
        XCTAssertTrue(icon.waitForExistence(timeout: 30))
        if !icon.isHittable { home.swipeLeft() }
        step("21-icon", shows: icon)
    }

    // ---- plumbing ----

    @MainActor
    private func choosePin(_ pin: String, in app: XCUIApplication) {
        type(pin, into: app.secureTextFields["A new PIN, 6 to 12 digits"])
        type(pin, into: app.secureTextFields["The same PIN again"])
        tap(app.buttons["Use this PIN"])
    }

    @MainActor
    private func unlockWithPin(_ pin: String, in app: XCUIApplication) {
        type(pin, into: app.secureTextFields["Your PIN"])
        tap(app.buttons["Unlock with PIN"])
    }

    /// To the home screen, and back once the app has really left the screen.
    @MainActor
    private func leaveAndComeBack(_ app: XCUIApplication) {
        XCUIDevice.shared.press(.home)
        let left = XCTNSPredicateExpectation(
            predicate: NSPredicate(format: "state != %lu", XCUIApplication.State.runningForeground.rawValue), object: app)
        XCTAssertEqual(XCTWaiter().wait(for: [left], timeout: 30), .completed, "the app never left the screen")
        app.activate()
    }

    @MainActor
    private func forgetThisPhone(_ app: XCUIApplication) {
        tap(app.buttons["Forget this phone"])
        tap(app.alerts.buttons["Forget"])
    }

    /// The Simulator on a slow Mac can lose letters typed while the keyboard is still sliding up: "bank" once came
    /// out as "b". So this looks at how many have arrived, and types the rest.
    @MainActor
    private func type(_ text: String, into field: XCUIElement) {
        tap(field)
        var arrived = 0
        for _ in 1...3 where arrived < text.count {
            field.typeText(String(text.dropFirst(arrived)))
            let value = field.value as? String ?? ""
            arrived = value == field.placeholderValue ? 0 : value.count
        }
        XCTAssertEqual(arrived, text.count, "not everything typed arrived in \(field)")
    }

    /// The file in which the app keeps the newest copy it has opened. The Simulator does not keep the files of
    /// apps apart as a phone does, so the test can reach it.
    private func recordOfWhatWasSeen() throws -> URL {
        let apps = URL(fileURLWithPath: NSHomeDirectory()).deletingLastPathComponent()
        let found = try FileManager.default.contentsOfDirectory(at: apps, includingPropertiesForKeys: nil)
            .map { $0.appendingPathComponent("Library/Application Support/Threeward/seen.json") }
            .first { FileManager.default.fileExists(atPath: $0.path) }
        return try XCTUnwrap(found, "the app has written down no record of the vault it opened")
    }

    /// Anything on screen whose text contains this. SwiftUI sometimes folds a row's texts into
    /// one label ("github.com, fixture-user"), so an exact match on a single text is not enough.
    @MainActor
    private func text(in app: XCUIApplication, _ part: String) -> XCUIElement {
        app.descendants(matching: .any).matching(NSPredicate(format: "label CONTAINS %@", part)).firstMatch
    }

    /// Waits for what this step should show, saves a screenshot either way, then checks. So a
    /// step that goes wrong still leaves a picture of what was on screen instead.
    @MainActor
    private func step(_ name: String, shows element: XCUIElement, timeout: TimeInterval = 10,
                      file: StaticString = #filePath, line: UInt = #line) {
        let shown = element.waitForExistence(timeout: timeout)
        // What is drawn can be a moment behind on the slow Mac.
        Thread.sleep(forTimeInterval: 1)

        let shot = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
        shot.name = name
        shot.lifetime = .keepAlways
        add(shot)

        XCTAssertTrue(shown, "\(name): never showed \(element)", file: file, line: line)
    }

    @MainActor
    private func tap(_ element: XCUIElement, file: StaticString = #filePath, line: UInt = #line) {
        XCTAssertTrue(element.waitForExistence(timeout: 10), "never showed \(element)", file: file, line: line)
        element.tap()
    }

    @MainActor
    private func waitUntilGone(_ element: XCUIElement, file: StaticString = #filePath, line: UInt = #line) {
        let gone = XCTNSPredicateExpectation(predicate: NSPredicate(format: "exists == false"), object: element)
        XCTAssertEqual(XCTWaiter().wait(for: [gone], timeout: 10), .completed,
                       "still showing \(element)", file: file, line: line)
    }
}
