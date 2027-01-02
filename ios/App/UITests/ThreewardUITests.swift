import XCTest

/// The play-test. Starts the app in the Simulator and walks the main path the way a person
/// would, saving a screenshot at every step and checking each screen shows what it should.
/// The GitHub build uploads the screenshots as the iphone-playtest download.
///
/// It uses the shared test vault, tests/fixture-vault.pv, and its public 12 words from
/// tests/fixture.json. Made-up data, nothing real.
///
/// Face ID must be set up in the Simulator first: Features > Face ID > Enrolled. The GitHub build does that.
final class ThreewardUITests: XCTestCase {
    private let phrase = "robot update wood buffalo behind later dismiss loyal brass trust eye shadow"

    /// What the app brings in as the vault file: tests/fixture-vault.pv, until a step puts another one here.
    private let file = FileManager.default.temporaryDirectory.appendingPathComponent("incoming.pv")

    /// iOS itself: the home screen, and what it puts over the app.
    @MainActor
    private var iOS: XCUIApplication { XCUIApplication(bundleIdentifier: "com.apple.springboard") }

    @MainActor
    func testMainPath() throws {
        let app = try start()

        // 1. Nothing on the phone yet.
        step("01-first-screen", shows: app.buttons["Choose your vault file"])
        XCTAssertTrue(text(in: app, "Back up").exists, "the first screen should say to use Back up")

        // 2. Bring the test vault in. With no Face ID or PIN yet, the 12 words are the way in.
        tap(app.buttons["Choose your vault file"])
        step("02-unlock-screen", shows: app.buttons["Open my vault"])
        XCTAssertTrue(text(in: app, "The vault file is in. Open it with your 12 words.").exists)

        // 3. Type the 12 words, one of them wrong: the app quotes it. Once the app has left the screen, nothing of
        // that is left to read, and shaking the phone, which offers to undo typing, does not bring it back.
        let words = app.textViews.firstMatch
        let undo = app.alerts.buttons["Undo"]
        type(phrase.replacingOccurrences(of: "robot", with: "robit"), into: words)
        post("com.apple.UIKit.SimulatorShake")
        XCTAssertTrue(undo.waitForExistence(timeout: 10), "shaking should offer to undo what was typed")
        tap(app.alerts.buttons["Cancel"])
        // After the first shake iOS shows, once, that three fingers can undo too.
        let gotIt = app.buttons["OK"]
        if gotIt.waitForExistence(timeout: 5) { gotIt.tap() }
        tap(app.buttons["Open my vault"])
        step("03-wrong-word", shows: text(in: app, "robit"))
        leaveAndComeBack()
        XCTAssertTrue(words.waitForExistence(timeout: 10))
        XCTAssertEqual(words.value as? String, "")
        XCTAssertFalse(text(in: app, "robit").exists, "the message should be gone too")
        tap(words)
        post("com.apple.UIKit.SimulatorShake")
        XCTAssertFalse(undo.waitForExistence(timeout: 5), "there should be nothing left to undo")

        // 4. Type them right, and open. Argon2id takes a moment. The app then asks what else may open the vault.
        type(phrase, into: words)
        XCTAssertEqual(words.value as? String, phrase)
        tap(app.buttons["Open my vault"])
        step("04-ways-in", shows: text(in: app, "What else may open your vault here?"), timeout: 60)
        XCTAssertTrue(text(in: app, "Your vault is open.").exists)

        // 5. A PIN that thieves try first is not taken. A better one is.
        choosePin("123456", in: app)
        step("05-easy-pin-refused", shows: text(in: app, "Too easy to guess"))

        // 6.
        choosePin("482913", in: app)
        step("06-pin-is-on", shows: text(in: app, "A PIN is on"), timeout: 60)

        // 7. Face ID as well. The first time, iOS asks whether the app may use it at all.
        tap(app.buttons["Use Face ID"])
        step("07-may-use-face-id", shows: iOS.buttons["Allow"])
        tap(iOS.buttons["Allow"])

        // 8.
        press(app.buttons["Use Face ID"], showing: "pearl.match", until: text(in: app, "Face ID is on"))
        step("08-face-id-is-on", shows: text(in: app, "Face ID is on"))
        tap(app.buttons["Done"])

        // 9. The list: both live entries with who they are for, and not the deleted one.
        step("09-vault-list", shows: text(in: app, "github.com"))
        XCTAssertTrue(text(in: app, "fixture-user").exists)
        XCTAssertTrue(text(in: app, "bank.example").exists)
        XCTAssertTrue(text(in: app, "fixture@example.com").exists)
        XCTAssertFalse(text(in: app, "deleted.example").exists, "a deleted entry must not be listed")

        // 10. Search.
        type("bank", into: app.searchFields.firstMatch)
        wait(for: "exists == false", on: text(in: app, "github.com"))
        step("10-search", shows: text(in: app, "bank.example"))

        // 11. Open it. The password starts hidden.
        tap(text(in: app, "bank.example"))
        step("11-entry", shows: app.buttons["Show password"])
        XCTAssertTrue(text(in: app, "fixture@example.com").exists)
        XCTAssertTrue(text(in: app, "second line").exists, "the notes should show")
        XCTAssertTrue(text(in: app, "hidden").exists, "VoiceOver should say that the password is hidden")
        XCTAssertFalse(text(in: app, "fixture-pass-2").exists, "the password should start hidden")

        // 12. Show the password.
        tap(app.buttons["Show password"])
        step("12-password-shown", shows: text(in: app, "fixture-pass-2"))

        // 13. Back to the list, close the search if it is still open (it hides the Lock button), lock.
        tap(app.navigationBars.buttons.element(boundBy: 0))
        let cancel = app.buttons["Cancel"]
        if cancel.waitForExistence(timeout: 3) { cancel.tap() }
        tap(app.buttons["Lock"])
        step("13-locked", shows: app.buttons["Unlock with PIN"])
        XCTAssertFalse(text(in: app, "github.com").exists, "nothing from the vault should show once locked")

        // 14. A wrong PIN is counted.
        unlockWithPin("582914", in: app)
        step("14-wrong-pin", shows: text(in: app, "After 9 more wrong tries"), timeout: 60)

        // 15. The right one opens it.
        unlockWithPin("482913", in: app)
        step("15-opened-with-pin", shows: text(in: app, "github.com"), timeout: 60)

        // 16. The app switcher shows nothing of the vault. For a person to check in the picture. The finger has to rest
        // on the edge for a moment first, or iOS does not open the switcher. Only there is the app's name a text of iOS.
        let bottom = iOS.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.999))
        let middle = iOS.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.6))
        bottom.press(forDuration: 0.1, thenDragTo: middle, withVelocity: .default, thenHoldForDuration: 1)
        step("16-app-switcher", shows: iOS.staticTexts["Threeward"])
        app.activate()
        wait(for: "exists == false", on: iOS.staticTexts["Threeward"])

        // 17. Leaving the app locks it.
        leaveAndComeBack()
        step("17-locked-after-leaving", shows: app.buttons["Unlock with PIN"])

        // 18. A face the phone does not know opens nothing, and Cancel leads back to the other ways in.
        press(app.buttons["Unlock with Face ID"], showing: "pearl.nomatch", until: iOS.buttons["Cancel"])
        step("18-unknown-face", shows: iOS.buttons["Cancel"])
        tap(iOS.buttons["Cancel"])
        XCTAssertTrue(app.buttons["Unlock with PIN"].waitForExistence(timeout: 10))

        // 19. The right one opens it.
        press(app.buttons["Unlock with Face ID"], showing: "pearl.match", until: text(in: app, "github.com"))
        step("19-opened-with-face-id", shows: text(in: app, "github.com"))

        // 20. Start it again, now locking after 45 seconds instead of five minutes. (Not sooner: the slow Mac can
        // take that long between two touches.) The vault and its PIN are still there. While somebody touches the
        // app, it stays open.
        app.launchArguments += ["-lockAfter", "45"]
        app.launch()
        unlockWithPin("482913", in: app)
        XCTAssertTrue(text(in: app, "github.com").waitForExistence(timeout: 60))
        let longEnough = Date().addingTimeInterval(60)
        while Date() < longEnough { app.swipeUp() }
        step("20-open-while-touched", shows: text(in: app, "github.com"))

        // 21. Left alone, it locks itself.
        step("21-locked-by-itself", shows: text(in: app, "nobody used it for a while"), timeout: 120)

        // 22. A file that was cut off on the way still looks like a vault, so it comes in.
        let good = try fixture("fixture-vault")
        try good.dropLast(20).write(to: file)
        tap(app.buttons["Bring over a newer vault file"])
        step("22-file-is-in", shows: text(in: app, "The vault file is in."))

        // 23. It does not open. So the copy from before is back, and that one does.
        unlockWithPin("482913", in: app)
        step("23-damaged-file", shows: text(in: app, "the copy from before is back"), timeout: 60)
        unlockWithPin("482913", in: app)
        XCTAssertTrue(text(in: app, "github.com").waitForExistence(timeout: 60))
        tap(app.buttons["Lock"])

        // 24. Another vault does not take its place.
        try fixture("fixture-vault-2").write(to: file)
        tap(app.buttons["Bring over a newer vault file"])
        step("24-another-vault", shows: text(in: app, "different vault"))
        try good.write(to: file)

        // 25. An older copy of the vault is not let in. There is only one copy here, so the phone's record of what
        // it has seen is made newer instead.
        let record = try recordOfWhatWasSeen()
        let written = try String(contentsOf: record, encoding: .utf8)
        let newer = written.replacingOccurrences(of: "\"revision\":", with: "\"revision\":9")
        XCTAssertNotEqual(written, newer)
        try Data(newer.utf8).write(to: record)
        tap(app.buttons["Bring over a newer vault file"])
        step("25-older-copy-refused", shows: text(in: app, "older copy of your vault"))

        // 26. With that record damaged there is no telling what is old, so nothing is let in.
        try Data("damaged".utf8).write(to: record)
        tap(app.buttons["Bring over a newer vault file"])
        step("26-damaged-record", shows: text(in: app, "record of your vault is damaged"))

        // 27. Forget this phone asks first.
        tap(app.buttons["Forget this phone"])
        step("27-forget-asks-first", shows: app.alerts.buttons["Forget"])
        tap(app.alerts.buttons["Cancel"])
        forgetThisPhone(app)

        // 28. After that there is nothing on it.
        step("28-forgotten", shows: app.buttons["Choose your vault file"])

        // 29. A file that was cut off is now the only copy. The app says what will help.
        try good.dropLast(5).write(to: file)
        tap(app.buttons["Choose your vault file"])
        type(phrase, into: words)
        tap(app.buttons["Open my vault"])
        step("29-only-copy-damaged", shows: text(in: app, "Another copy of it"), timeout: 60)

        // 30. Which version this is, and whose work is inside.
        tap(app.buttons["About Threeward"])
        step("30-about", shows: text(in: app, "Version 1"))
        XCTAssertTrue(text(in: app, "Frank Denis").exists)
        tap(app.buttons["Done"])

        // 31. The icon among the other apps.
        goHome()
        step("31-icon", shows: icon)
    }

    /// The tightest fit there is: an iPhone SE, with its small screen, home button and Touch ID, and the largest
    /// text. Everything must be within reach, also while the keyboard or the keypad covers half of the screen.
    @MainActor
    func testSmallIPhone() throws {
        let app = try start()

        // 1. to 3. The button is under the box, and the keyboard is open.
        step("01-first-screen", shows: app.buttons["Choose your vault file"])
        tap(app.buttons["Choose your vault file"])
        type(phrase, into: app.textViews.firstMatch)
        step("02-twelve-words-typed", shows: app.keyboards.firstMatch)
        tap(app.buttons["Open my vault"])
        step("03-ways-in", shows: app.buttons["Use Touch ID"], timeout: 60)

        // 4.
        press(app.buttons["Use Touch ID"], showing: "fingerTouch.match", until: text(in: app, "Touch ID is on"))
        step("04-touch-id-is-on", shows: text(in: app, "Touch ID is on"))

        // 5. and 6. Both boxes and the button, with the keypad open.
        type("482913", into: app.secureTextFields["New PIN, 6 to 12 digits"])
        step("05-keypad-open", shows: app.keyboards.firstMatch)
        type("482913", into: app.secureTextFields["New PIN again"])
        tap(app.buttons["Use this PIN"])
        step("06-pin-is-on", shows: text(in: app, "A PIN is on"), timeout: 60)
        tap(app.buttons["Done"])

        // 7. to 10. One credential, down to its last line.
        step("07-vault-list", shows: text(in: app, "bank.example"))
        tap(text(in: app, "bank.example"))
        step("08-entry", shows: text(in: app, "fixture@example.com"))
        tap(app.buttons["Show password"])
        step("09-password-shown", shows: text(in: app, "fixture-pass-2"))
        for _ in 1...5 where !text(in: app, "Read only on the phone").isHittable { scrollDown(app) }
        step("10-last-line", shows: text(in: app, "Read only on the phone"))

        // 11. and 12. A finger the phone does not know.
        leaveAndComeBack()
        step("11-locked", shows: app.buttons["Unlock with Touch ID"])
        press(app.buttons["Unlock with Touch ID"], showing: "fingerTouch.nomatch", until: text(in: iOS, "Again"))
        step("12-unknown-finger", shows: iOS.buttons["Cancel"])
        tap(iOS.buttons["Cancel"])

        // 13. and 14. The PIN, with the keypad open.
        type("482913", into: app.secureTextFields["Your PIN"])
        step("13-pin-typed", shows: app.keyboards.firstMatch)
        tap(app.buttons["Unlock with PIN"])
        step("14-opened-with-pin", shows: text(in: app, "bank.example"), timeout: 60)

        // 15. The right finger.
        tap(app.buttons["Lock"])
        press(app.buttons["Unlock with Touch ID"], showing: "fingerTouch.match", until: text(in: app, "bank.example"))
        step("15-opened-with-touch-id", shows: text(in: app, "bank.example"))
    }

    /// Trial: leave and come back, forty times.
    @MainActor
    func testLeaving() throws {
        let app = try start()
        tap(app.buttons["Choose your vault file"])
        let words = app.textViews.firstMatch
        for round in 1...40 {
            type("robit", into: words)
            goHome()
            if round % 20 == 1 {
                let shot = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
                shot.name = "round-\(round)"
                shot.lifetime = .keepAlways
                add(shot)
            }
            icon.tap()
            XCTAssertTrue(words.waitForExistence(timeout: 10), "round \(round)")
            XCTAssertEqual(words.value as? String, "", "round \(round)")
        }
    }

    // ---- plumbing ----

    @MainActor
    private func start() throws -> XCUIApplication {
        continueAfterFailure = false

        try fixture("fixture-vault").write(to: file)
        let app = XCUIApplication()
        // Debug builds only: "Choose your vault file" takes this file instead of opening the
        // system file picker, then imports it the same way. See UnlockView.chooseFile.
        app.launchArguments = ["-importVault", file.path]
        app.launch()

        // A Simulator still holding the vault from an earlier run: wipe it with the app's own button.
        if app.buttons["Forget this phone"].exists { forgetThisPhone(app) }
        return app
    }

    /// One of the shared test vaults in tests/.
    private func fixture(_ name: String) throws -> Data {
        try Data(contentsOf: XCTUnwrap(
            Bundle(for: ThreewardUITests.self).url(forResource: name, withExtension: "pv"), "\(name).pv is not in the test bundle"))
    }

    @MainActor
    private func choosePin(_ pin: String, in app: XCUIApplication) {
        type(pin, into: app.secureTextFields["New PIN, 6 to 12 digits"])
        type(pin, into: app.secureTextFields["New PIN again"])
        tap(app.buttons["Use this PIN"])
    }

    @MainActor
    private func unlockWithPin(_ pin: String, in app: XCUIApplication) {
        type(pin, into: app.secureTextFields["Your PIN"])
        tap(app.buttons["Unlock with PIN"])
    }

    /// Presses the button, then holds a face ("pearl", as Apple calls it) or a finger to the Simulator until that
    /// has had its effect: iOS only looks once its own window is up, and nothing says when that is. It gives that
    /// window five seconds to come up. On a slow Mac the first one can take longer. The app then says that Face ID
    /// did not work, and this presses again, as a person would.
    @MainActor
    private func press(_ button: XCUIElement, showing faceOrFinger: String, until effect: XCUIElement) {
        for _ in 1...20 where !effect.exists {
            if button.exists { tap(button) }
            post("com.apple.BiometricKit_Sim.\(faceOrFinger)")
            Thread.sleep(forTimeInterval: 2)
        }
    }

    /// What the Simulator's own menus send it: a face, a finger, a shake.
    private func post(_ name: String) {
        CFNotificationCenterPostNotification(
            CFNotificationCenterGetDarwinNotifyCenter(), CFNotificationName(name as CFString), nil, nil, true)
    }

    /// The app's icon on the home screen.
    @MainActor
    private var icon: XCUIElement { iOS.icons["Threeward"].firstMatch }

    /// To the home screen. It is there once a finger can reach the icon. Xcode's own word for which app is in front,
    /// `state`, can be wrong for half a minute.
    @MainActor
    private func goHome() {
        XCUIDevice.shared.press(.home)
        wait(for: "isHittable == true", on: icon)
    }

    @MainActor
    private func leaveAndComeBack() {
        goHome()
        icon.tap()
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
    /// step that goes wrong still leaves a picture of what was on screen instead, and a list of it.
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
        if !shown {
            let list = XCTAttachment(string: XCUIApplication().debugDescription + iOS.debugDescription)
            list.name = name
            list.lifetime = .keepAlways
            add(list)
        }

        XCTAssertTrue(shown, "\(name): never showed \(element)", file: file, line: line)
    }

    @MainActor
    private func tap(_ element: XCUIElement, file: StaticString = #filePath, line: UInt = #line) {
        XCTAssertTrue(element.waitForExistence(timeout: 10), "never showed \(element)", file: file, line: line)
        // Below the edge, or under the keyboard: scroll to it, as a person would.
        for _ in 1...5 where !element.isHittable { scrollDown(XCUIApplication()) }
        element.tap()
    }

    /// Drags in the margin, where that moves the page and not the text inside a box.
    @MainActor
    private func scrollDown(_ app: XCUIApplication) {
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.02, dy: 0.5))
            .press(forDuration: 0, thenDragTo: app.coordinate(withNormalizedOffset: CGVector(dx: 0.02, dy: 0.2)))
    }

    @MainActor
    private func wait(for condition: String, on element: XCUIElement, file: StaticString = #filePath, line: UInt = #line) {
        let met = XCTNSPredicateExpectation(predicate: NSPredicate(format: condition), object: element)
        XCTAssertEqual(XCTWaiter().wait(for: [met], timeout: 30), .completed,
                       "never \(condition): \(element)", file: file, line: line)
    }
}
