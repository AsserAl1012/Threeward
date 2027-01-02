import Foundation

/// Everything that can go wrong, with a message meant for the person holding the phone.
public enum VaultError: LocalizedError, Equatable {
    case notAVault
    case damaged
    case wrongKey
    case badKeySize(Int)
    case badPhrase(String)
    case newerFormat(Int)

    public var errorDescription: String? {
        switch self {
        case .notAVault:
            return "That file is not a Threeward vault."
        case .damaged:
            return "This vault file is damaged, so it cannot be opened. Another copy of it - the one on your stick, the "
                + "spare copy on your PC, or a backup file - plus your 12 words will get everything back."
        case .wrongKey:
            return "That did not open the vault."
        case .badKeySize(let got):
            return "A key must be 32 bytes, got \(got)."
        case .badPhrase(let why):
            return why
        case .newerFormat(let version):
            return "This vault was written by a newer version of Threeward (format \(version)). Update the app."
        }
    }
}
