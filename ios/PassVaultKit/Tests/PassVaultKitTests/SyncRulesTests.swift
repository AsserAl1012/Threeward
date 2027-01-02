import XCTest
@testable import PassVaultKit

/// What the phone does with a vault that came in over Bluetooth (SyncRules.swift). The same checks as SyncRulesTests.kt
/// in the Android app. No phone and no Bluetooth needed.
final class SyncRulesTests: XCTestCase {
    private let folder = FileManager.default.temporaryDirectory.appendingPathComponent("sync-\(UUID().uuidString)")
    private let key = Data(0..<32)
    private let bank = Entry(id: "1", name: "bank.com", password: "new", updatedAt: 200)
    private let mail = Entry(id: "2", name: "mail.com", updatedAt: 100)
    private var here: [Entry] { [bank, mail] }
    private var copy: VaultCopy { VaultCopy(folder: folder) }
    private var now = Data()
    private var asked: [String]?

    /// The phone has opened number 5.
    override func setUpWithError() throws {
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        now = try vault(5, here)
        try copy.bringIn(now) {}
        _ = try copy.entries(masterKey: key) { _ in true }
    }

    override func tearDownWithError() throws {
        try FileManager.default.removeItem(at: folder)
    }

    /// A whole vault file, as the computer writes it.
    private func vault(_ revision: Int64, _ entries: [Entry], id: String = "vault-a", epoch: Int = 1, key: Data? = nil) throws -> Data {
        let header = try JSONEncoder().encode(
            VaultHeader(formatVersion: 1, vaultId: id, epoch: epoch, revision: revision, kdf: .standard, slots: []))
        let length = Data([UInt8(header.count & 255), UInt8(header.count >> 8), 0, 0])
        return try Data("PVLT".utf8) + [1, 0] + length + header
            + Aead.seal(key: key ?? self.key, plaintext: JSONEncoder().encode(entries), aad: header)
    }

    private func take(_ sent: Data, yes: Bool = false) -> Taken {
        copy.take(sent, masterKey: key, here: here) { lost in
            asked = lost.map(\.name)
            return yes
        }
    }

    private func assertNewest(_ vault: Data, _ revision: Int64) throws {
        XCTAssertEqual(try copy.read(), vault)
        XCTAssertFalse(try copy.records.isOlder(header(revision)))
        XCTAssertTrue(try copy.records.isOlder(header(revision - 1)))
    }

    private func header(_ revision: Int64) -> VaultHeader {
        VaultHeader(formatVersion: 1, vaultId: "vault-a", epoch: 1, revision: revision, kdf: .standard, slots: [])
    }

    func testANewerVaultTakesThePlaceOfTheOneHereAndItsNumberIsRemembered() throws {
        let newer = try vault(6, here + [Entry(id: "3", name: "shop.com")])
        let taken = take(newer)
        XCTAssertEqual(taken.answer, .saved)
        XCTAssertEqual(taken.entries?.map(\.name), ["bank.com", "mail.com", "shop.com"])
        XCTAssertNil(asked)
        try assertNewest(newer, 6)
    }

    func testTheSameVaultAgainIsFine() throws {
        XCTAssertEqual(take(now).answer, .saved)
        try assertNewest(now, 5)
    }

    func testAnOldOnePutBackOnTheStickIsNotTakenAndNobodyIsAsked() throws {
        let taken = take(try vault(4, [bank]))
        XCTAssertEqual(taken.answer, .older)
        XCTAssertNil(taken.entries)
        XCTAssertNil(asked)
        try assertNewest(now, 5)
    }

    func testAnotherVaultOneFromAnotherTimeOneWithAnotherKeyAndADamagedOneAreRefused() throws {
        let newer = try vault(6, here)
        var changed = newer
        changed[changed.count - 1] &+= 1
        for bad in [
            try vault(6, here, id: "vault-b"), try vault(6, here, epoch: 2), try vault(6, here, epoch: 0),
            try vault(6, here, key: Data(count: 32)), changed, newer.dropLast(), Data(), Data("not a vault at all".utf8),
        ] {
            let taken = take(bad)
            XCTAssertEqual(taken.answer, .refused)
            XCTAssertTrue(taken.words.hasPrefix("The vault from your computer was not taken. ") && taken.words.count > 60, taken.words)
            try assertNewest(now, 5)
        }
        XCTAssertNil(asked)
    }

    func testWhatTheCopyHereHasMoreIsNamedAndOnlyAYesLetsItGo() throws {
        // mail.com is missing. bank.com has an earlier password.
        let parted = try vault(9, [Entry(id: "1", name: "bank.com", password: "old", updatedAt: 199), Entry(id: "3", name: "shop.com")])

        XCTAssertEqual(take(parted).answer, .refused)
        XCTAssertEqual(asked, ["bank.com", "mail.com"])
        try assertNewest(now, 5)

        XCTAssertEqual(take(parted, yes: true).answer, .saved)
        try assertNewest(parted, 9)
    }

    func testALaterVersionOrOneDeletedThereOrHereIsNothingLost() {
        var later = bank, deleted = mail
        later.updatedAt = 201
        (deleted.name, deleted.deleted, deleted.updatedAt) = ("", true, 150)
        XCTAssertEqual(lost(here, in: [later, deleted]), [])
        XCTAssertEqual(lost([bank, deleted], in: here), [])
    }

    func testAPhoneThatCannotWriteItSaysSoAndRemembersNoNumberItHasNoVaultFor() throws {
        // A folder in the place of the vault file, with something in it: that cannot be written over.
        let newer = try vault(6, here), file = copy.file
        let taken = copy.take(newer, masterKey: key, here: [bank, mail, Entry(id: "9", name: "only here")]) { _ in
            try! FileManager.default.removeItem(at: file)
            try! FileManager.default.createDirectory(at: file.appendingPathComponent("full"), withIntermediateDirectories: true)
            return true
        }
        XCTAssertEqual(taken.answer, .refused)
        XCTAssertFalse(try copy.records.isOlder(header(5)))
    }
}
