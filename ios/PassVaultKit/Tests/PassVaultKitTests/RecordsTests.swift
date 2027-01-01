import XCTest
@testable import PassVaultKit

/// Which vault copies are let in (Records.swift). The same checks as RulesTests.kt in the Android app.
final class RecordsTests: XCTestCase {
    private let file = FileManager.default.temporaryDirectory.appendingPathComponent("seen-\(UUID().uuidString).json")

    /// As if the app was started again.
    private var records: Records { Records(file: file) }

    override func tearDown() {
        try? FileManager.default.removeItem(at: file)
    }

    private func header(_ epoch: Int, _ revision: Int64, _ id: String = "vault-a") -> VaultHeader {
        VaultHeader(formatVersion: 1, vaultId: id, epoch: epoch, revision: revision, kdf: .standard, slots: [])
    }

    func testAPhoneThatHasOpenedNothingLetsAnyCopyIn() throws {
        XCTAssertFalse(try records.isOlder(header(1, 1)))
    }

    func testAnOlderRevisionOrEpochIsRefusedTheSameOrNewerIsLetIn() throws {
        try records.opened(header(2, 10))
        XCTAssertTrue(try records.isOlder(header(2, 9)))
        XCTAssertTrue(try records.isOlder(header(1, 50)))
        XCTAssertFalse(try records.isOlder(header(2, 10)))
        XCTAssertFalse(try records.isOlder(header(2, 11)))
        XCTAssertFalse(try records.isOlder(header(3, 1)))
    }

    func testEachVaultHasItsOwnRecordSoSwappingVaultsCannotSneakAnOldCopyBack() throws {
        try records.opened(header(1, 10, "vault-a"))
        try records.opened(header(1, 2, "vault-b"))
        XCTAssertFalse(try records.isOlder(header(1, 5, "vault-b")))
        XCTAssertTrue(try records.isOlder(header(1, 5, "vault-a")))
    }

    func testOpeningAnOlderCopyNeverLowersTheRecord() throws {
        try records.opened(header(2, 10))
        try records.opened(header(2, 3))
        try records.opened(header(1, 99))
        XCTAssertTrue(try records.isOlder(header(2, 9)))
    }

    /// A phone with no space left must still open its vault.
    func testNothingIsWrittenUnlessTheCopyIsNewer() throws {
        try records.opened(header(2, 10))
        let marked = try Data(contentsOf: file) + Data(" ".utf8)
        try marked.write(to: file)
        try records.opened(header(2, 10))
        XCTAssertEqual(try Data(contentsOf: file), marked)
        try records.opened(header(2, 11))
        XCTAssertNotEqual(try Data(contentsOf: file), marked)
    }

    func testADamagedRecordSaysSoInsteadOfLettingEverythingIn() throws {
        for damaged in ["", "nonsense", "[]", #"{"vault-a":{"epoch":2}}"#, #"{"vault-a":{"epoch":2,"revision":"ten"}}"#] {
            try Data(damaged.utf8).write(to: file)
            XCTAssertThrowsError(try records.isOlder(header(1, 1)), damaged) {
                XCTAssertTrue($0.localizedDescription.contains("record of your vault is damaged"), damaged)
            }
            XCTAssertThrowsError(try records.opened(header(1, 1)), damaged)
        }
    }
}
