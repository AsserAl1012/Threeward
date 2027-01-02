import CryptoKit
import Foundation

/// Something went wrong, said in a sentence for the person holding the phone.
public struct PhoneError: LocalizedError, Equatable {
    public let errorDescription: String?

    public init(_ message: String) { errorDescription = message }
}

/// What a PIN needs from the phone's security chip.
public protocol PinChip: Sendable {
    /// A new key made in the chip. What comes out is a copy only this chip can use.
    func newKey() throws -> Data

    /// Always the same answer to the same point, and nobody can work it out without this chip.
    func answer(_ key: Data, _ point: P256.KeyAgreement.PublicKey) throws -> SharedSecret
}

#if os(macOS)
/// Not every Mac has such a chip, so an ordinary key stands in for it when the tests run on one. The app
/// never does this: it is built with the other PhoneChip below.
public struct PhoneChip: PinChip {
    public init() {}

    public func newKey() -> Data { P256.KeyAgreement.PrivateKey().rawRepresentation }

    public func answer(_ key: Data, _ point: P256.KeyAgreement.PublicKey) throws -> SharedSecret {
        try P256.KeyAgreement.PrivateKey(rawRepresentation: key).sharedSecretFromKeyAgreement(with: point)
    }
}
#else
/// The Secure Enclave. By Apple's default its keys answer only while the phone is unlocked.
public struct PhoneChip: PinChip {
    public init() {}

    public func newKey() throws -> Data { try SecureEnclave.P256.KeyAgreement.PrivateKey().dataRepresentation }

    public func answer(_ key: Data, _ point: P256.KeyAgreement.PublicKey) throws -> SharedSecret {
        try SecureEnclave.P256.KeyAgreement.PrivateKey(dataRepresentation: key).sharedSecretFromKeyAgreement(with: point)
    }
}
#endif

/// A PIN as a way in: DESIGN.md, "The phone's own PIN slot". The master key, locked in `file` by the PIN
/// and the phone's security chip together, so every guess has to be made on this phone. Chips do not count
/// wrong guesses for an app, so this does. PinKey.kt in the Android app follows the same rules.
public struct PinKey: Sendable {
    public static let length = 6...12
    public static let maxTries = 10

    private struct Slot: Codable {
        var tries: Int
        let chipKey: Data
        let salt: Data
        let blob: Data
    }

    private let file: URL
    private let chip: any PinChip
    private let kdf: KdfSettings

    public init(file: URL, chip: any PinChip = PhoneChip(), kdf: KdfSettings = .standard) {
        self.file = file
        self.chip = chip
        self.kdf = kdf

        // A file that cannot be read at all is left alone: iOS keeps it shut while the phone is locked.
        if let data = try? Data(contentsOf: file), Self.slot(in: data) == nil { forget() }
    }

    public var isSetUp: Bool { FileManager.default.fileExists(atPath: file.path) }

    public func save(_ pin: String, masterKey: Data, vaultId: String) throws {
        forget()
        let chipKey = try chip.newKey()
        let salt = try Random.bytes(KdfSettings.saltSize)
        let blob = try Aead.seal(key: key(pin, chipKey, salt), plaintext: masterKey, aad: Self.aad(vaultId))
        try write(Slot(tries: 0, chipKey: chipKey, salt: salt, blob: blob))
    }

    /// The master key. The tenth wrong PIN in a row deletes the PIN.
    public func load(_ pin: String, vaultId: String) throws -> Data {
        guard let data = try? Data(contentsOf: file), var slot = Self.slot(in: data) else {
            throw PhoneError("The PIN no longer works on this phone. Use your 12 words, then choose a new one.")
        }
        // Written down before the try, so closing the app in the middle of it wins nothing back.
        slot.tries += 1
        try write(slot)

        let masterKey: Data
        do {
            masterKey = try Aead.open(key: key(pin, slot.chipKey, slot.salt), blob: slot.blob, aad: Self.aad(vaultId))
        } catch VaultError.wrongKey {
            let left = Self.maxTries - slot.tries
            if left > 0 { throw PhoneError("Wrong PIN. After \(left) more wrong \(left == 1 ? "try" : "tries") the PIN is deleted.") }
            forget()
            throw PhoneError("That was the tenth wrong PIN in a row, so the PIN is deleted. Use your 12 words, then choose a new one.")
        } catch {
            // No answer from the chip, so no PIN was judged: this was not a try.
            slot.tries -= 1
            try write(slot)
            throw PhoneError("This phone's security chip gave no answer, so that did not count as a try. "
                + "If it keeps doing this, use your 12 words. (\(error.localizedDescription))")
        }
        slot.tries = 0
        try write(slot)
        return masterKey
    }

    public func forget() {
        try? FileManager.default.removeItem(at: file)
    }

    // ---- which PINs ----

    /// The digits in what was typed, as 0 to 9. An Arabic keypad types other characters for them, and they
    /// mean the same.
    public static func digits(_ typed: String) -> String {
        typed.unicodeScalars.compactMap { (scalar) -> String? in
            guard scalar.properties.numericType == .decimal, let value = scalar.properties.numericValue else { return nil }
            return String(Int(value))
        }.joined()
    }

    /// Why a new PIN will not do, or nil if it will. A thief has ten tries, so the PINs tried first are not taken.
    public static func problem(with pin: String) -> String? {
        let digits = pin.compactMap(\.wholeNumberValue)
        let steps = Set(zip(digits.dropFirst(), digits).map { $0 - $1 })

        if !length.contains(pin.count) { return "A PIN is \(length.lowerBound) to \(length.upperBound) digits." }
        if Set(digits).count < 4 || steps == [1] || steps == [-1] {
            return "Too easy to guess. Use at least 4 different digits, and not a run like 123456."
        }
        return nil
    }

    // ---- plumbing ----

    private func key(_ pin: String, _ chipKey: Data, _ salt: Data) throws -> Data {
        let stretched = try Kdf.derive(password: pin, salt: salt, settings: kdf)
        return try Self.key(from: chip.answer(chipKey, Self.point(stretched)), salt: salt)
    }

    /// Argon2's result as a point on the chip's curve. From a hash, so that nobody knows a private key for it:
    /// with one, the public half of the chip key would be enough to guess PINs without the chip.
    static func point(_ stretched: Data) throws -> P256.KeyAgreement.PublicKey {
        for n in UInt8.min...UInt8.max {
            let x = Data(SHA256.hash(data: stretched + [n]))
            // About every second x is on the curve. The 2 in front asks for the even one of its two points.
            if let point = try? P256.KeyAgreement.PublicKey(compressedRepresentation: Data([2]) + x) { return point }
        }
        throw PhoneError("No key could be made from that PIN.") // 256 misses in a row: it will not happen
    }

    static func key(from answer: SharedSecret, salt: Data) -> Data {
        answer.hkdfDerivedSymmetricKey(
            using: SHA256.self, salt: salt, sharedInfo: Data("pv1:phone-pin".utf8), outputByteCount: Aead.keySize
        ).withUnsafeBytes { Data($0) }
    }

    private static func aad(_ vaultId: String) -> Data { Data("pv1:slot:phone-pin:\(vaultId)".utf8) }

    private func write(_ slot: Slot) throws {
        try JSONEncoder().encode(slot).write(to: file, options: [.atomic, .completeFileProtection])
        // All the way into the storage, or a forced restart could bring back a count with fewer tries on it.
        let written = try FileHandle(forUpdating: file)
        defer { try? written.close() }
        guard fcntl(written.fileDescriptor, F_FULLFSYNC) == 0 else { throw CocoaError(.fileWriteUnknown) }
    }

    /// Nil if this PIN is over: a damaged file, or the app was closed in the middle of the tenth try.
    private static func slot(in data: Data) -> Slot? {
        guard let slot = try? JSONDecoder().decode(Slot.self, from: data), slot.tries < maxTries else { return nil }
        return slot
    }
}
