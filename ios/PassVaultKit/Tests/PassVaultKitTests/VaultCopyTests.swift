import XCTest
@testable import PassVaultKit

/// Bringing a vault file over to the phone (VaultCopy.swift).
final class VaultCopyTests: XCTestCase {
    private let folder = FileManager.default.temporaryDirectory.appendingPathComponent("vault-\(UUID().uuidString)")
    private let masterKey = Data(repeating: 7, count: 32)

    /// As if the app was started again.
    private var copy: VaultCopy { VaultCopy(folder: folder) }

    override func setUpWithError() throws {
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    }

    override func tearDownWithError() throws {
        try FileManager.default.removeItem(at: folder)
    }

    /// A vault file with one credential in it, named after its revision.
    private func vault(_ revision: Int64, epoch: Int = 1, id: String = "vault-a", credential: String = "1", key: Data? = nil) throws -> Data {
        let header = try JSONEncoder().encode(
            VaultHeader(formatVersion: 1, vaultId: id, epoch: epoch, revision: revision, kdf: .standard, slots: []))
        let credentials = try JSONEncoder().encode([Entry(id: credential, name: "revision \(revision)")])
        let length = Data([UInt8(header.count & 255), UInt8(header.count >> 8), 0, 0])
        return try Data("PVLT".utf8) + [1, 0] + length + header + Aead.seal(key: key ?? masterKey, plaintext: credentials, aad: header)
    }

    /// True if Face ID and the PIN no longer fit afterwards.
    @discardableResult
    private func bringIn(_ file: Data) throws -> Bool {
        var rekeyed = false
        try copy.bringIn(file) { rekeyed = true }
        return rekeyed
    }

    private func opened(replace: ([Entry]) throws -> Bool = { _ in XCTFail("it asked"); return true }) throws -> String? {
        try copy.entries(masterKey: masterKey, replace: replace).first?.name
    }

    private func error(_ work: () throws -> Void) -> String {
        do {
            try work()
            XCTFail("that should not have worked")
            return ""
        } catch {
            return error.localizedDescription
        }
    }

    func testANewFileOpensAndTheOneFromBeforeGoes() throws {
        XCTAssertFalse(copy.exists)
        for revision in 1...3 as ClosedRange<Int64> {
            try bringIn(vault(revision))
            XCTAssertTrue(copy.exists)
            XCTAssertEqual(try opened(), "revision \(revision)")
            XCTAssertEqual(try FileManager.default.contentsOfDirectory(atPath: folder.path).sorted(), ["seen.json", "vault.pv"])
        }
    }

    /// Cut off on the way, a file still has a good header. Two of them in a row must not cost the good copy either.
    func testAFileThatWasCutOffBringsTheOldOneBack() throws {
        try bringIn(vault(1))
        XCTAssertEqual(try opened(), "revision 1")
        try bringIn(vault(2).dropLast(5))
        try bringIn(vault(3).dropLast(60))

        XCTAssertTrue(error { _ = try opened() }.contains("the copy from before is back"))
        XCTAssertEqual(try opened(), "revision 1")
        try bringIn(vault(3))
        XCTAssertEqual(try opened(), "revision 3")
    }

    func testWithNothingToGoBackToADamagedFileIsCalledDamaged() throws {
        try bringIn(vault(1).dropLast(5))
        XCTAssertTrue(error { _ = try opened() }.contains("This vault file is damaged"))
        try bringIn(vault(1))
        XCTAssertEqual(try opened(), "revision 1")
    }

    func testAnOlderCopyIsRefused() throws {
        try bringIn(vault(5))
        XCTAssertEqual(try opened(), "revision 5")
        XCTAssertTrue(error { try bringIn(vault(4)) }.contains("older copy"))
        XCTAssertEqual(try opened(), "revision 5")
    }

    func testAnotherVaultIsRefusedUnlessTheOneHereIsBeyondReading() throws {
        try bringIn(vault(1))
        XCTAssertTrue(error { try bringIn(vault(9, id: "vault-b")) }.contains("different vault"))
        XCTAssertEqual(try opened(), "revision 1")

        try Data("damaged".utf8).write(to: folder.appendingPathComponent("vault.pv"))
        try bringIn(vault(9, id: "vault-b"))
        XCTAssertEqual(try opened(), "revision 9")
    }

    func testOnlyANewMasterKeyEndsFaceIDAndThePin() throws {
        try bringIn(vault(1))
        XCTAssertFalse(try bringIn(vault(2)))
        XCTAssertTrue(try bringIn(vault(3, epoch: 2)))
    }

    func testAFileThatLacksWhatIsHereAsksFirst() throws {
        try bringIn(vault(1))
        XCTAssertEqual(try opened(), "revision 1")

        // The app was locked while it asked. Then it asks again.
        try bringIn(vault(3, credential: "2"))
        for _ in 1...2 { XCTAssertThrowsError(try opened { _ in throw CancellationError() }) }

        // No. The copy from before is back, and a file with a lower number than the one that was refused may still come.
        var asked: [String] = []
        XCTAssertEqual(try opened { asked = $0.map(\.name); return false }, "revision 1")
        XCTAssertEqual(asked, ["revision 1"])
        XCTAssertEqual(try opened(), "revision 1")

        // Yes.
        try bringIn(vault(2, credential: "2"))
        XCTAssertEqual(try opened { _ in true }, "revision 2")
        XCTAssertEqual(try opened(), "revision 2")
    }

    /// The copy from before has the old master key, so nobody can see what was in it.
    func testAfterNewWordsNothingIsAsked() throws {
        try bringIn(vault(1, key: Data(repeating: 8, count: 32)))
        try bringIn(vault(2, epoch: 2, credential: "2"))
        XCTAssertEqual(try opened(), "revision 2")
    }

    func testAFileThatIsNoVaultChangesNothing() throws {
        try bringIn(vault(1))
        XCTAssertEqual(error { try bringIn(Data("a holiday photo".utf8)) }, VaultError.notAVault.errorDescription)
        XCTAssertEqual(try opened(), "revision 1")
    }
}
