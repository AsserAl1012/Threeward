import XCTest

/// The play-test. Starts the app in the Simulator and walks the main path the way a person
/// would, saving a screenshot at every step and checking each screen shows what it should.
/// The GitHub build uploads the screenshots as the iphone-playtest download.
///
/// It uses the shared test vault, tests/fixture-vault.pv, and its public 12 words from
/// tests/fixture.json. Made-up data, nothing real.
///
/// Face ID and the PIN are left out: the Simulator cannot be relied on to answer Face ID, and
/// turning the PIN on saves a Face ID key as well.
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
        if app.buttons["Forget this phone"].exists { app.buttons["Forget this phone"].tap() }

        // 1. Nothing on the phone yet.
        step("01-first-screen", shows: app.buttons["Choose your vault file"])
        XCTAssertTrue(text(in: app, "Back up").exists, "the first screen should say to use Back up")

        // 2. Bring the test vault in. With no Face ID or PIN yet, the 12 words are the way in.
        tap(app.buttons["Choose your vault file"])
        step("02-unlock-screen", shows: text(in: app, "Set this phone up"))

        // 3. Type the 12 words.
        let words = app.textViews.firstMatch
        tap(words)
        words.typeText(phrase)
        step("03-twelve-words-typed", shows: words)
        XCTAssertEqual(words.value as? String, phrase)

        // 4. Open. Argon2id takes a moment. The app then offers to turn on Face ID and a PIN.
        tap(app.buttons["Open my vault"])
        step("04-remember-this-phone", shows: text(in: app, "Remember this phone"), timeout: 60)
        tap(app.buttons["Not now"])

        // 5. The list: both live entries with who they are for, and not the deleted one.
        step("05-vault-list", shows: text(in: app, "github.com"))
        XCTAssertTrue(text(in: app, "fixture-user").exists)
        XCTAssertTrue(text(in: app, "bank.example").exists)
        XCTAssertTrue(text(in: app, "fixture@example.com").exists)
        XCTAssertFalse(text(in: app, "deleted.example").exists, "a deleted entry must not be listed")

        // 6. Search.
        let search = app.searchFields.firstMatch
        tap(search)
        search.typeText("bank")
        waitUntilGone(text(in: app, "github.com"))
        step("06-search", shows: text(in: app, "bank.example"))

        // 7. Open it. The password starts hidden.
        tap(text(in: app, "bank.example"))
        step("07-entry", shows: app.buttons["Show password"])
        XCTAssertTrue(text(in: app, "fixture@example.com").exists)
        XCTAssertTrue(text(in: app, "second line").exists, "the notes should show")
        XCTAssertTrue(text(in: app, "\u{2022}\u{2022}\u{2022}").exists, "the password should show as dots")
        XCTAssertFalse(text(in: app, "fixture-pass-2").exists, "the password should start hidden")

        // 8. Show the password.
        tap(app.buttons["Show password"])
        step("08-password-shown", shows: text(in: app, "fixture-pass-2"))

        // 9. Back to the list, close the search if it is still open (it hides the Lock button), lock.
        tap(app.navigationBars.buttons.element(boundBy: 0))
        let cancel = app.buttons["Cancel"]
        if cancel.waitForExistence(timeout: 3) { cancel.tap() }
        tap(app.buttons["Lock"])
        step("09-locked", shows: app.buttons["Open my vault"])
        XCTAssertFalse(text(in: app, "github.com").exists, "nothing from the vault should show once locked")
    }

    // ---- plumbing ----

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
