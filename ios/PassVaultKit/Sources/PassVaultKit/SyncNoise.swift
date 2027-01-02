import CryptoKit
import Foundation

/// How two devices that hold the same secret key prove that to each other, and seal what they say
/// after it: the Noise handshake NNpsk0. It is a published one (noiseprotocol.org, revision 34),
/// followed step by step and tested against public values: tests/sync-vectors.json. The short names
/// are the ones in its description.
final class Noise {
    /// The length of a public key, and what a message grows by when it is sealed.
    static let keySize = 32, tagSize = 16

    private let own: Curve25519.KeyAgreement.PrivateKey
    private var h = Data("Noise_NNpsk0_25519_AESGCM_SHA256".utf8) // 32 bytes long, so it is not hashed
    private var ck: Data
    private var theirPublic: Data?
    private var said = false
    private var handshake: Sealer!, mine: Sealer!, theirs: Sealer!

    /// `privateKey` is for the tests only. Otherwise there is a new one for every connection.
    init(psk: Data, prologue: Data, privateKey: Data? = nil) throws {
        own = try privateKey.map { try Curve25519.KeyAgreement.PrivateKey(rawRepresentation: $0) }
            ?? Curve25519.KeyAgreement.PrivateKey()
        ck = h
        mixHash(prologue)
        let made = keys(psk, 3) // psk: MixKeyAndHash
        ck = made[0]
        mixHash(made[1])
        handshake = Sealer(made[2])
    }

    /// This side's message of the handshake, with something to say in it. The one who starts says it first.
    func say(_ payload: Data) throws -> Data {
        let ownPublic = own.publicKey.rawRepresentation
        mixPublic(ownPublic)
        said = true
        if let theirPublic { try mixKey(agree(theirPublic)) }
        let box = try handshake.seal(payload, h)
        mixHash(box)
        if theirPublic != nil { split(started: false) }
        return ownPublic + box
    }

    /// The other side's message of the handshake. Throws when it does not hold the same key.
    func hear(_ message: Data) throws -> Data {
        guard message.count >= Noise.keySize + Noise.tagSize else { throw VaultError.wrongKey }
        let key = Data(message.prefix(Noise.keySize)), box = Data(message.dropFirst(Noise.keySize))
        theirPublic = key
        mixPublic(key)
        if said { try mixKey(agree(key)) }
        let payload = try handshake.open(box, h)
        mixHash(box)
        if said { split(started: true) }
        return payload
    }

    /// After the handshake. Every message has the next number in it, so none can be left out, repeated or moved.
    func seal(_ message: Data) throws -> Data { try mine.seal(message, Data()) }

    func open(_ box: Data) throws -> Data { try theirs.open(box, Data()) }

    static func hkdf(_ key: Data, salt: Data, info: Data, count: Int) -> Data {
        HKDF<SHA256>.deriveKey(inputKeyMaterial: SymmetricKey(data: key), salt: salt, info: info, outputByteCount: count)
            .withUnsafeBytes { Data($0) }
    }

    private func mixHash(_ data: Data) { h = Data(SHA256.hash(data: h + data)) }

    private func mixPublic(_ key: Data) { // e, in a handshake with a psk
        mixHash(key)
        mixKey(key)
    }

    private func mixKey(_ input: Data) {
        let made = keys(input, 2)
        ck = made[0]
        handshake = Sealer(made[1])
    }

    private func agree(_ key: Data) throws -> Data { // ee
        try own.sharedSecretFromKeyAgreement(with: .init(rawRepresentation: key)).withUnsafeBytes { Data($0) }
    }

    private func split(started: Bool) {
        let made = keys(Data(), 2).map { Sealer($0) }
        mine = started ? made[0] : made[1]
        theirs = started ? made[1] : made[0]
    }

    private func keys(_ input: Data, _ count: Int) -> [Data] {
        let all = Noise.hkdf(input, salt: ck, info: Data(), count: count * Noise.keySize)
        return (0..<count).map { Data(all.dropFirst($0 * Noise.keySize).prefix(Noise.keySize)) }
    }

    /// One key, and the number of its next message.
    private struct Sealer {
        private let key: SymmetricKey
        private var n: UInt64 = 0

        init(_ key: Data) { self.key = SymmetricKey(data: key) }

        mutating func seal(_ plain: Data, _ ad: Data) throws -> Data {
            let box = try AES.GCM.seal(plain, using: key, nonce: next(), authenticating: ad)
            return Data(box.ciphertext) + box.tag
        }

        mutating func open(_ box: Data, _ ad: Data) throws -> Data {
            guard box.count >= Noise.tagSize else { throw VaultError.wrongKey }
            let sealed = try AES.GCM.SealedBox(nonce: next(), ciphertext: box.dropLast(Noise.tagSize), tag: box.suffix(Noise.tagSize))
            return try AES.GCM.open(sealed, using: key, authenticating: ad)
        }

        private mutating func next() throws -> AES.GCM.Nonce {
            defer { n += 1 }
            return try AES.GCM.Nonce(data: Data(count: 4) + Swift.withUnsafeBytes(of: n.bigEndian) { Data($0) })
        }
    }
}
