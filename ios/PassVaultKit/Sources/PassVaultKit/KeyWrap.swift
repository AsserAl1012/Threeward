import Foundation

/// One locked-away copy of the master key. The name is authenticated, so each way in opens
/// exactly the slot it expects - we never try slots until one works.
public struct KeySlot: Codable, Equatable, Sendable {
    public let name: String
    public let salt: String   // base64, 16 bytes
    public let blob: String   // base64, nonce(12) || ciphertext || tag(16)

    public init(name: String, salt: String, blob: String) {
        self.name = name
        self.salt = salt
        self.blob = blob
    }
}

public enum KeyWrap {
    public static let recoverySlot = "recovery"

    // ---- the 12 words ----

    public static func unwrapWithPhrase(
        slot: KeySlot, phrase: String, vaultId: String, kdf: KdfSettings
    ) throws -> Data {
        guard slot.name == recoverySlot else { throw VaultError.noSlot(recoverySlot) }

        let (salt, blob) = try decode(slot)
        let key = try Kdf.derive(password: Mnemonic.normalise(phrase), salt: salt, settings: kdf)

        return try Aead.open(key: key, blob: blob, aad: Data("pv1:slot:recovery:\(vaultId)".utf8))
    }

    private static func decode(_ slot: KeySlot) throws -> (salt: Data, blob: Data) {
        guard let salt = Data(base64Encoded: slot.salt), let blob = Data(base64Encoded: slot.blob) else {
            throw VaultError.corrupt("a key slot is not valid base64")
        }
        return (salt, blob)
    }
}
