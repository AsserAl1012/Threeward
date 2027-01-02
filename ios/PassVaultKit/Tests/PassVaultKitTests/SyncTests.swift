import XCTest
@testable import PassVaultKit

/// Both ends of a link, in memory. What one sends reaches the other in pieces of this many bytes.
private final class Wire: SyncLink {
    private let cut: Int
    private var other: Wire!

    /// Everything this end has sent.
    private(set) var sent = Data()
    /// The link drops once this end has sent this many bytes.
    var dropsAfter = Int.max
    /// This byte of all that this end sends is changed on its way.
    var changes = -1

    private init(cut: Int) { self.cut = cut }

    static func pair(cut: Int = 20) -> (computer: Wire, phone: Wire) {
        let computer = Wire(cut: cut), phone = Wire(cut: cut)
        computer.other = phone
        phone.other = computer
        return (computer, phone)
    }

    override func send(_ bytes: Data) throws {
        if sent.count + bytes.count > dropsAfter {
            close()
            throw SyncError("The link dropped.")
        }
        var onItsWay = [UInt8](bytes)
        let at = changes - sent.count
        if onItsWay.indices.contains(at) { onItsWay[at] &+= 1 }
        sent += bytes
        for start in stride(from: 0, to: onItsWay.count, by: cut) {
            other.received(Data(onItsWay[start..<min(start + cut, onItsWay.count)]))
        }
    }

    override func close() {
        gone()
        other.gone()
    }
}

/// Something that goes on meanwhile, in a thread of its own.
private final class Meanwhile<T> {
    private let done = DispatchSemaphore(value: 0)
    private var result: Result<T, Error>!

    init(_ work: @escaping () throws -> T) {
        Thread.detachNewThread {
            self.result = Result(catching: work)
            self.done.signal()
        }
    }

    func get() throws -> T {
        done.wait()
        done.signal()
        return try result.get()
    }
}

/// The phone's side of the sync, with pretend computers in memory: good ones, wrong ones and broken ones.
final class SyncTests: XCTestCase {
    private let key = try! Random.bytes(32), vault = try! Random.bytes(10_000)
    private var heard: [Int] = []
    private var taken: Data?

    private func shared(_ part: String) throws -> [String: Any] {
        let json = try JSONSerialization.jsonObject(with: Data(contentsOf: SharedFiles.folder.appendingPathComponent("sync-vectors.json")))
        return try XCTUnwrap((json as? [String: Any])?[part] as? [String: Any])
    }

    private func hex(_ of: [String: Any], _ name: String) throws -> Data {
        let text = Array(try XCTUnwrap(of[name] as? String))
        return Data(stride(from: 0, to: text.count, by: 2).map { UInt8(String(text[$0...$0 + 1]), radix: 16)! })
    }

    /// Syncs with the computers behind these links, one after the other. Then no other comes.
    private func phone(
        _ links: Wire..., key: Data? = nil, name: String = "iPhone", privateKey: Data? = nil, answer: SyncAnswer = .saved
    ) throws -> SyncAnswer {
        var waiting = links
        return try SyncFromComputer(
            accept: {
                if waiting.isEmpty { throw SyncError("No other computer comes.") }
                return waiting.removeFirst()
            },
            masterKey: key ?? self.key, name: name, toProve: 3, toAnswer: 5, privateKey: privateKey // for a busy Mac too
        ).run(coming: { heard.append($0) }, take: { taken = $0; return answer })
    }

    /// What the computer apps do, without any of their care. Gives the phone's name and its answer.
    private func computer(
        _ link: Wire, key: Data? = nil, vault: Data? = nil, size: UInt32? = nil, privateKey: Data? = nil
    ) -> Meanwhile<(name: String, answer: UInt8)> {
        let key = key ?? self.key, vault = vault ?? self.vault
        return Meanwhile {
            let until = Date() + 30, label = Data("pv1:sync".utf8)
            let noise = try Noise(psk: Noise.hkdf(key, salt: Data(), info: label, count: 32), prologue: label + Data([1]), privateKey: privateKey)
            try link.send(Data([1]) + noise.say(Data()))
            let version = try link.read(1, until: until)
            if version != Data([1]) { throw SyncError("The phone says \(version[0]).") }
            let name = try noise.hear(link.read(112, until: until))
            try link.send(noise.seal(Data()))
            try link.send(noise.seal(withUnsafeBytes(of: (size ?? UInt32(vault.count)).bigEndian) { Data($0) }))
            for start in stride(from: 0, to: vault.count, by: 4096) {
                try link.send(noise.seal(vault[start..<min(start + 4096, vault.count)]))
            }
            return (String(decoding: name.filter { $0 != 0 }, as: UTF8.self), try noise.open(link.read(17, until: until))[0])
        }
    }

    private func nothingComes(_ link: Wire, line: UInt = #line) {
        XCTAssertThrowsError(try phone(link), line: line)
        XCTAssertNil(taken, line: line)
    }

    func testWhereThePiecesAreCutMeansNothing() throws {
        for cut in [1, 20, 512, 20_000] {
            let (computer, phone) = Wire.pair(cut: cut)
            try computer.send(vault)
            var got = Data()
            for count in [0, 1, 64, 935, 9000] { got += try phone.read(count, until: Date() + 1) }
            XCTAssertEqual(got, vault)
        }
    }

    func testWhatCameInBeforeTheOtherSideWentCanStillBeRead() throws {
        let (computer, phone) = Wire.pair()
        try computer.send(Data([1, 2, 3]))
        computer.close()
        XCTAssertEqual(try phone.read(2, until: Date() + 1), Data([1, 2]))
        XCTAssertThrowsError(try phone.read(2, until: Date() + 1))
    }

    func testNobodyWaitsForEver() throws {
        let (computer, phone) = Wire.pair()
        try computer.send(Data([1]))
        XCTAssertThrowsError(try phone.read(2, until: Date() + 0.1))
    }

    func testTheHandshakeSaysAndHearsWhatThePublicValuesSay() throws {
        let file = try shared("noise")
        func side(_ privateKey: String) throws -> Noise {
            try Noise(psk: hex(file, "psk"), prologue: hex(file, "prologue"), privateKey: hex(file, privateKey))
        }
        let starter = try side("starterPrivateKey"), other = try side("otherPrivateKey")
        let messages = try XCTUnwrap(file["messages"] as? [[String: Any]])
        XCTAssertEqual(messages.count, 6)
        for (number, message) in messages.enumerated() {
            let (from, to) = number % 2 == 0 ? (starter, other) : (other, starter)
            let payload = try hex(message, "payload")
            let sent = try number < 2 ? from.say(payload) : from.seal(payload)
            XCTAssertEqual(sent, try hex(message, "sent"))
            XCTAssertEqual(try number < 2 ? to.hear(sent) : to.open(sent), payload)
        }
    }

    func testOneWholeSyncGoesOverByteForByteAsTheSharedFileSays() throws {
        let file = try shared("sync")
        let name = try XCTUnwrap(file["name"] as? String), size = try XCTUnwrap(file["vaultSize"] as? Int)
        let vault = Data((0..<size).map { UInt8($0 % 251) })
        let (computer, phone) = Wire.pair()
        let said = try self.computer(computer, key: hex(file, "masterKey"), vault: vault, privateKey: hex(file, "computerPrivateKey"))
        XCTAssertEqual(try self.phone(phone, key: hex(file, "masterKey"), name: name, privateKey: hex(file, "phonePrivateKey")), .saved)

        XCTAssertEqual(taken, vault)
        XCTAssertEqual(try said.get().name, name)
        XCTAssertEqual(try said.get().answer, 1)
        XCTAssertEqual(computer.sent, try hex(file, "computerSends"))
        XCTAssertEqual(phone.sent, try hex(file, "phoneSends"))
        XCTAssertEqual(heard, [0, 81, 100])
    }

    func testAVaultOfAnySizeArrivesWhole() throws {
        for size in [0, 1, 4096, 4097] {
            let (computer, phone) = Wire.pair(cut: 512)
            _ = self.computer(computer, vault: Data(vault.prefix(size)))
            _ = try self.phone(phone)
            XCTAssertEqual(taken, Data(vault.prefix(size)))
        }
    }

    func testTheComputerHearsWhatBecameOfIt() throws {
        for answer in SyncAnswer.allCases {
            let (computer, phone) = Wire.pair()
            let said = self.computer(computer)
            XCTAssertEqual(try self.phone(phone, answer: answer), answer)
            XCTAssertEqual(try said.get().answer, answer.rawValue)
        }
        XCTAssertEqual(SyncAnswer.allCases.map(\.rawValue), [1, 2, 3])
    }

    func testALongNameIsCutAtAWholeCharacter() throws {
        func e(_ count: Int) -> String { String(repeating: "é", count: count) }
        for (name, expected) in [(e(40), e(32)), ("a" + e(40), "a" + e(31)), ("", "")] {
            let (computer, phone) = Wire.pair()
            let said = self.computer(computer)
            _ = try self.phone(phone, name: name)
            XCTAssertEqual(try said.get().name, expected)
        }
    }

    func testGoesPastEveryWrongComputerToTheRightOne() throws {
        let links = (0..<6).map { _ in Wire.pair() }
        let stranger = try computer(links[0].computer, key: Random.bytes(32)) // another vault
        try links[1].computer.send(Data([9]) + Data(count: 48)) // another version
        try links[2].computer.send(Data([1]) + Random.bytes(48)) // rubbish
        links[3].computer.close() // gone at once
        // links[4] never says anything
        let mine = computer(links[5].computer)

        XCTAssertEqual(try phone(links[0].phone, links[1].phone, links[2].phone, links[3].phone, links[4].phone, links[5].phone), .saved)
        XCTAssertEqual(taken, vault)
        XCTAssertEqual(try mine.get().answer, 1)
        XCTAssertThrowsError(try stranger.get()) { XCTAssertEqual($0.localizedDescription, "The phone says 0.") }
        XCTAssertEqual(links.prefix(5).map { $0.phone.sent }, [Data([0]), Data([1]), Data([0]), Data(), Data()]) // and they got no more than that
    }

    func testAnOldRecordingProvesNothing() throws {
        let (computer, phone) = Wire.pair()
        _ = self.computer(computer)
        _ = try self.phone(phone)

        taken = nil
        heard = []
        let (recording, again) = Wire.pair()
        try recording.send(computer.sent)
        nothingComes(again)
        XCTAssertEqual(heard, [])
    }

    func testAChangedByteInTheProofEndsIt() {
        for at in [0, 1, 48, 49, 64] { // the version, the computer's public key, the first message, the third one
            let (computer, phone) = Wire.pair()
            computer.changes = at
            _ = self.computer(computer)
            nothingComes(phone)
            XCTAssertEqual(heard, [])
        }
    }

    func testAChangedByteInTheVaultEndsIt() {
        for at in [65, 85, 85 + 4112, 85 + 10_047] { // its length, its first byte, its second message, its last byte
            let (computer, phone) = Wire.pair()
            computer.changes = at
            _ = self.computer(computer)
            nothingComes(phone)
            XCTAssertEqual(heard.first, 0)
            heard = []
        }
    }

    func testHalfAVaultIsNone() {
        for after in [65, 85, 85 + 4112] {
            let (computer, phone) = Wire.pair()
            computer.dropsAfter = after
            _ = self.computer(computer)
            nothingComes(phone)
        }
    }

    func testNoVaultIsBiggerThan16MiB() {
        for size in [UInt32(16 << 20) + 1, UInt32.max] {
            let (computer, phone) = Wire.pair()
            _ = self.computer(computer, size: size)
            nothingComes(phone)
        }
    }

    func testCancelEndsItAtOnce() {
        let (_, phone) = Wire.pair()
        let waiting = Meanwhile { try phone.read(1, until: Date() + 60) }
        phone.close()
        XCTAssertThrowsError(try waiting.get())
    }
}
