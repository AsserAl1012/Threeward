import CryptoKit
import XCTest
@testable import PassVaultKit

/// The PIN (PinKey.swift), with a stand-in for the phone's security chip. The same checks as PinKeyTests.kt
/// in the Android app.
final class PinKeyTests: XCTestCase {
    private var file: URL!
    private let masterKey = Data((0..<32).map { _ in UInt8.random(in: 0...255) })

    override func setUp() {
        file = FileManager.default.temporaryDirectory.appendingPathComponent("pin-\(UUID().uuidString).json")
    }

    override func tearDown() {
        try? FileManager.default.removeItem(at: file)
    }

    /// The stand-in chip, with something to do each time it is asked.
    private struct WatchedChip: PinChip {
        let onAnswer: @Sendable () throws -> Void

        func newKey() -> Data { PhoneChip().newKey() }

        func answer(_ key: Data, _ point: P256.KeyAgreement.PublicKey) throws -> SharedSecret {
            try onAnswer()
            return try PhoneChip().answer(key, point)
        }
    }

    /// As if the app was started again. Argon2 at its lightest: this is about the tries, not what one costs.
    private func start(_ chip: any PinChip = PhoneChip()) -> PinKey {
        PinKey(file: file, chip: chip, kdf: KdfSettings(algo: "argon2id", iterations: 1, memoryKiB: 8, parallelism: 1, outputBytes: 32))
    }

    private func setUpPin() throws { try start().save("482913", masterKey: masterKey, vaultId: "vault-a") }

    private func refused(_ pin: PinKey, _ typed: String, vaultId: String = "vault-a") -> String {
        do {
            _ = try pin.load(typed, vaultId: vaultId)
            XCTFail("\(typed) opened it")
            return ""
        } catch {
            return error.localizedDescription
        }
    }

    private func triesWritten() throws -> Int? {
        try (JSONSerialization.jsonObject(with: Data(contentsOf: file)) as? [String: Any])?["tries"] as? Int
    }

    func testTheRightPinGivesTheMasterKeyBack() throws {
        XCTAssertFalse(start().isSetUp)
        try setUpPin()
        XCTAssertTrue(start().isSetUp)
        XCTAssertEqual(try start().load("482913", vaultId: "vault-a"), masterKey)
    }

    func testTheTenthWrongPinDeletesItAndStartingTheAppAgainHelpsNobody() throws {
        try setUpPin()
        for left in stride(from: 9, to: 0, by: -1) {
            XCTAssertTrue(refused(start(), "482914").contains("After \(left) more"))
        }
        XCTAssertTrue(start().isSetUp)

        XCTAssertTrue(refused(start(), "482914").contains("tenth"))
        XCTAssertFalse(start().isSetUp)
    }

    func testTheRightPinStartsTheCountAgain() throws {
        try setUpPin()
        for _ in 1...9 { _ = refused(start(), "000000") }
        XCTAssertEqual(try start().load("482913", vaultId: "vault-a"), masterKey)
        XCTAssertTrue(refused(start(), "000000").contains("After 9 more"))
    }

    func testATryIsWrittenDownBeforeTheChipIsAsked() throws {
        try setUpPin()
        let slot = self.file!
        let copy = slot.appendingPathExtension("copy")
        defer { try? FileManager.default.removeItem(at: copy) }

        // What the file says at the moment the chip is asked, as if the app was closed right then.
        let chip = WatchedChip { try Data(contentsOf: slot).write(to: copy) }
        for tries in 1...2 {
            _ = refused(start(chip), "000000")
            let written = try JSONSerialization.jsonObject(with: Data(contentsOf: copy)) as? [String: Any]
            XCTAssertEqual(written?["tries"] as? Int, tries)
        }
    }

    func testClosedInTheTenthTryOrADamagedFileThePinIsOver() throws {
        try setUpPin()
        let good = try XCTUnwrap(String(data: Data(contentsOf: file), encoding: .utf8))
        let tenth = good.replacingOccurrences(of: "\"tries\":0", with: "\"tries\":10")
        XCTAssertNotEqual(good, tenth)

        for left in [tenth, "", "nonsense", "{}"] {
            try Data(left.utf8).write(to: file)
            XCTAssertFalse(start().isSetUp, left)
        }
    }

    func testAnotherVaultsPinIsAWrongPin() throws {
        try setUpPin()
        XCTAssertTrue(refused(start(), "482913", vaultId: "vault-b").contains("Wrong PIN"))
    }

    func testAChipThatDoesNotAnswerIsNotATry() throws {
        try setUpPin()
        for _ in 1...9 { _ = refused(start(), "000000") }

        let silent = WatchedChip { throw PhoneError("no answer") }
        for _ in 1...3 { XCTAssertTrue(refused(start(silent), "000000").contains("did not count as a try")) }
        XCTAssertEqual(try triesWritten(), 9)
        XCTAssertEqual(try start().load("482913", vaultId: "vault-a"), masterKey)
        XCTAssertEqual(try triesWritten(), 0)
    }

    /// Worked out from DESIGN.md with nothing but Python. If this ever fails, every PIN out there stops working.
    func testTheKeyFollowsTheDesign() throws {
        func hex(_ data: Data) -> String { data.map { String(format: "%02x", $0) }.joined() }

        // For this one the first two x are not on the curve, the third is.
        let point = try PinKey.point(Data(repeating: 3, count: 32))
        XCTAssertEqual(hex(point.compressedRepresentation), "0212a7b248579deb04f68dac6d3db20efde09da0b3bb994f0c45bcfe086044edb9")

        let answer = try PhoneChip().answer(Data(1...32), point)
        XCTAssertEqual(
            hex(PinKey.key(from: answer, salt: Data(0..<16))),
            "0c839309d56ead837b58a3fc420fcc667d2a9a92bcb1eb912c5eb3b0589a2909")
    }

    func testWhichPinsAreTakenIsTheSameOnBothPhones() throws {
        let all = try XCTUnwrap(JSONSerialization.jsonObject(with: Data(contentsOf: SharedFiles.vectors)) as? [String: Any])
        let cases = try XCTUnwrap((all["phonePins"] as? [String: Any])?["cases"] as? [[String: Any]])
        XCTAssertFalse(cases.isEmpty)

        for one in cases {
            let typed = try XCTUnwrap(one["typed"] as? String)
            XCTAssertEqual(PinKey.digits(typed), one["digits"] as? String)
            XCTAssertEqual(PinKey.problem(with: PinKey.digits(typed)) == nil, one["ok"] as? Bool, typed)
        }
    }
}
