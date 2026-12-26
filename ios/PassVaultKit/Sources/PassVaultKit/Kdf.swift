import Clibsodium
import Foundation

/// Argon2id settings, read from the vault header rather than hard-coded.
public struct KdfSettings: Codable, Equatable, Sendable {
    public let algo: String
    public let iterations: Int
    public let memoryKiB: Int
    public let parallelism: Int
    public let outputBytes: Int

    public static let saltSize = 16

    /// The most a slot may ask for, the same in every app (DESIGN.md, "Key derivation"). Every
    /// vault so far uses 3 and 65536; the room above is for raising the cost one day.
    public static let maxIterations = 10
    public static let maxMemoryKiB = 262_144

    /// 64 MiB, 3 passes, single threaded. Must match KdfSettings.Default on the C# side.
    public static let standard = KdfSettings(
        algo: "argon2id", iterations: 3, memoryKiB: 65536, parallelism: 1, outputBytes: 32
    )

    public init(algo: String, iterations: Int, memoryKiB: Int, parallelism: Int, outputBytes: Int) {
        self.algo = algo
        self.iterations = iterations
        self.memoryKiB = memoryKiB
        self.parallelism = parallelism
        self.outputBytes = outputBytes
    }

    /// libsodium wants memory in BYTES. The header stores KiB, like the Windows library does.
    /// Getting this wrong still "works" on both sides while being 1024x weaker, so it lives
    /// in one place and nowhere else.
    var memoryBytes: Int { memoryKiB * 1024 }

    /// Whether a slot with these settings may be tried at all: argon2id, 1 to 10 passes, 8 KiB to
    /// 256 MiB, one lane, a 32-byte key. Anything else is a damaged file - the same settings test
    /// as KeyWrap.CanTry in C# and KeyWrap.canTry in Kotlin. Without the upper limits an edited
    /// header could make the phone run out of memory, or work for hours, before the key is tried.
    ///
    /// One lane because libsodium's argon2id is single lane: with any other parallelism this side
    /// simply cannot make the same key.
    public var isWithinLimits: Bool {
        algo == "argon2id" && parallelism == 1 && outputBytes == Aead.keySize
            && (1...Self.maxIterations).contains(iterations)
            && (8...Self.maxMemoryKiB).contains(memoryKiB)
    }
}

public enum Kdf {
    private static let ready: Bool = {
        sodium_init() >= 0
    }()

    public static func derive(secret: Data, salt: Data, settings: KdfSettings) throws -> Data {
        guard ready else { throw VaultError.corrupt("libsodium would not start") }

        // Every slot, phrase or PIN, is tried through here, so this is where the limits hold:
        // before Argon2 runs, and before a negative or huge number from the header is used.
        guard settings.isWithinLimits else { throw VaultError.corrupt("the settings for making its key are out of range") }
        guard salt.count == KdfSettings.saltSize else { throw VaultError.corrupt("salt must be 16 bytes") }

        var out = [UInt8](repeating: 0, count: settings.outputBytes)
        let secretBytes = [UInt8](secret)
        let saltBytes = [UInt8](salt)

        // Every pointer stays inside its own closure. Returning one out of
        // withMemoryRebound would be a dangling pointer, so the calls nest instead.
        let result = out.withUnsafeMutableBufferPointer { outBuffer -> Int32 in
            secretBytes.withUnsafeBufferPointer { secretBuffer in
                secretBuffer.baseAddress!.withMemoryRebound(
                    to: CChar.self, capacity: secretBytes.count
                ) { secretPointer in
                    saltBytes.withUnsafeBufferPointer { saltBuffer in
                        crypto_pwhash(
                            outBuffer.baseAddress!,
                            UInt64(settings.outputBytes),
                            secretPointer,
                            UInt64(secretBytes.count),
                            saltBuffer.baseAddress!,
                            UInt64(settings.iterations),
                            settings.memoryBytes,
                            crypto_pwhash_ALG_ARGON2ID13
                        )
                    }
                }
            }
        }

        guard result == 0 else { throw VaultError.corrupt("Argon2id failed - probably out of memory") }
        return Data(out)
    }

    public static func derive(password: String, salt: Data, settings: KdfSettings) throws -> Data {
        try derive(secret: Data(password.utf8), salt: salt, settings: settings)
    }
}
