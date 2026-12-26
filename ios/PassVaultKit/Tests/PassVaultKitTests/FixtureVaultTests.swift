import XCTest
@testable import PassVaultKit

/// Opens tests/fixture-vault.pv and tests/fixture-vault-2.pv - real vault files written by the
/// Windows app, the same ones the C# and Kotlin tests open. If the apps ever disagree about a
/// single byte of the format, this is what catches it. The second one's JSON is full of what
/// .NET escapes: \u002B for '+' in its header, accents and an emoji in its credentials.
///
/// The data in them is made up and their phrases are public on purpose.
final class FixtureVaultTests: XCTestCase {

    /// Every fixture vault with what it should hold, in the order of SharedFiles.fixtures.
    private func fixtures() throws -> [(vault: Data, info: [String: Any])] {
        try SharedFiles.fixtures.map { url -> (vault: Data, info: [String: Any]) in
            let info = try XCTUnwrap(
                try JSONSerialization.jsonObject(with: Data(contentsOf: url)) as? [String: Any]
            )
            let file = try XCTUnwrap(info["file"] as? String)
            return (vault: try Data(contentsOf: SharedFiles.folder.appendingPathComponent(file)), info: info)
        }
    }

    /// The first one, tests/fixture-vault.pv.
    private func fixture() throws -> (vault: Data, info: [String: Any]) {
        try fixtures()[0]
    }

    func testTheHeaderReadsTheSameAsTheWindowsSideWroteIt() throws {
        for (vault, info) in try fixtures() {
            let header = try VaultFile.readHeader(vault)

            XCTAssertEqual(header.formatVersion, VaultFile.format)
            XCTAssertEqual(header.vaultId, info["vaultId"] as? String)
            XCTAssertEqual(header.epoch, info["epoch"] as? Int)
            XCTAssertEqual(header.revision, Int64(try XCTUnwrap(info["revision"] as? Int)))
            XCTAssertEqual(header.kdf, .standard)
            XCTAssertTrue(header.hasSlot(KeyWrap.recoverySlot))
        }
    }

    func testThePhraseOpensAVaultWrittenOnWindows() throws {
        for (vault, info) in try fixtures() {
            let phrase = try XCTUnwrap(info["phrase"] as? String)

            let masterKey = try VaultFile.unlockWithPhrase(vault, phrase: phrase)

            XCTAssertEqual(masterKey.count, 32)
        }
    }

    func testEveryCredentialComesBackExactly() throws {
        for (vault, info) in try fixtures() {
            let phrase = try XCTUnwrap(info["phrase"] as? String)
            let expected = try XCTUnwrap(info["entries"] as? [[String: Any]])

            let masterKey = try VaultFile.unlockWithPhrase(vault, phrase: phrase)
            let entries = try VaultFile.readEntries(vault, masterKey: masterKey)

            XCTAssertEqual(entries.count, expected.count)

            // Text is compared byte for byte: Swift's == calls an accented letter and the plain
            // letter followed by the accent the same text, so it would hide a difference.
            for (entry, want) in zip(entries, expected) {
                XCTAssertEqual(utf8(entry.id), utf8(want["id"] as? String))
                XCTAssertEqual(utf8(entry.name), utf8(want["name"] as? String))
                XCTAssertEqual(utf8(entry.username), utf8(want["username"] as? String))
                XCTAssertEqual(utf8(entry.email), utf8(want["email"] as? String))
                XCTAssertEqual(utf8(entry.password), utf8(want["password"] as? String))
                XCTAssertEqual(utf8(entry.notes), utf8(want["notes"] as? String))
                XCTAssertEqual(entry.updatedAt, (want["updatedAt"] as? NSNumber)?.int64Value)
                XCTAssertEqual(entry.deleted, want["deleted"] as? Bool)
            }
        }
    }

    /// Without this the second fixture would not test what it is there for.
    func testTheSecondFixtureHoldsEscapedJson() throws {
        let (vault, _) = try fixtures()[1]
        let headerLength = Int(vault[6]) | Int(vault[7]) << 8 | Int(vault[8]) << 16 | Int(vault[9]) << 24
        let header = String(decoding: vault[10..<(10 + headerLength)], as: UTF8.self)

        XCTAssertTrue(header.contains("\\u002B"))
        XCTAssertTrue(try VaultFile.readHeader(vault).slot(KeyWrap.recoverySlot).salt.contains("+"))
    }

    func testANewlineInsideAFieldSurvives() throws {
        let (vault, info) = try fixture()
        let phrase = try XCTUnwrap(info["phrase"] as? String)

        let entries = try VaultFile.readEntries(vault, masterKey: try VaultFile.unlockWithPhrase(vault, phrase: phrase))
        let withNotes = try XCTUnwrap(entries.first { $0.name == "bank.example" })

        XCTAssertEqual(withNotes.notes, "second line\nwith a newline")
    }

    func testDeletedEntriesAreKeptAsTombstones() throws {
        let (vault, info) = try fixture()
        let phrase = try XCTUnwrap(info["phrase"] as? String)

        let entries = try VaultFile.readEntries(vault, masterKey: try VaultFile.unlockWithPhrase(vault, phrase: phrase))

        XCTAssertEqual(entries.filter { $0.deleted }.count, 1)
        XCTAssertEqual(entries.filter { !$0.deleted }.count, 2)
    }

    func testMessyTypingStillOpensIt() throws {
        let (vault, info) = try fixture()
        let phrase = try XCTUnwrap(info["phrase"] as? String)
        // As a paste from a web page brings it: a byte-order mark, zero-width and no-break spaces.
        let messy = "\u{FEFF}  " + phrase.uppercased().replacingOccurrences(of: " ", with: " \u{200B}\u{00A0} ") + "\r\n"

        XCTAssertNoThrow(try VaultFile.unlockWithPhrase(vault, phrase: messy))
    }

    func testTheWrongPhraseIsRejected() throws {
        let (vault, _) = try fixture()

        // A valid 12-word phrase, just not this vault's.
        let other = "zoo zoo zoo zoo zoo zoo zoo zoo zoo zoo zoo wrong"
        XCTAssertNoThrow(try Mnemonic.parse(other))
        XCTAssertThrowsError(try VaultFile.unlockWithPhrase(vault, phrase: other))
    }

    func testAnEditedHeaderBreaksTheFile() throws {
        let (vault, info) = try fixture()
        let phrase = try XCTUnwrap(info["phrase"] as? String)
        let masterKey = try VaultFile.unlockWithPhrase(vault, phrase: phrase)

        // The header is authenticated, so changing the epoch - or just as easily the Argon2
        // cost - must make the vault refuse to open rather than quietly accept it.
        var tampered = vault
        let needle = Array("\"epoch\":1".utf8)
        let at = try XCTUnwrap(indexOf(needle, in: [UInt8](tampered)))
        tampered[at + needle.count - 1] = UInt8(ascii: "9")

        XCTAssertThrowsError(try VaultFile.readEntries(tampered, masterKey: masterKey))
    }

    func testRandomBytesAreNotMistakenForAVault() throws {
        XCTAssertThrowsError(try VaultFile.readHeader(try Random.bytes(200))) { error in
            XCTAssertEqual(error as? VaultError, .notAVault)
        }
    }

    func testRollbackIsSpotted() {
        let header = VaultHeader(
            formatVersion: 1, vaultId: "x", epoch: 1, revision: 4,
            kdf: .standard, slots: []
        )

        XCTAssertTrue(VaultFile.isRollback(header, highestEpochSeen: 1, highestRevisionSeen: 5))
        XCTAssertFalse(VaultFile.isRollback(header, highestEpochSeen: 1, highestRevisionSeen: 4))
        XCTAssertFalse(VaultFile.isRollback(header, highestEpochSeen: 1, highestRevisionSeen: 3))
        XCTAssertTrue(VaultFile.isRollback(header, highestEpochSeen: 2, highestRevisionSeen: 1))
    }

    private func indexOf(_ needle: [UInt8], in haystack: [UInt8]) -> Int? {
        guard needle.count <= haystack.count else { return nil }
        for start in 0...(haystack.count - needle.count) where Array(haystack[start..<(start + needle.count)]) == needle {
            return start
        }
        return nil
    }

    private func utf8(_ text: String?) -> [UInt8]? {
        text.map { Array($0.utf8) }
    }
}
