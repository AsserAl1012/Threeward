import Foundation

/// The phone's copy of the vault file, and the rules for bringing one over: DESIGN.md, "A phone's copy of the
/// vault". PhoneVault.kt in the Android app follows the same ones.
public struct VaultCopy {
    private let file: URL
    /// The copy from before the last one that came in, kept until that one has opened.
    private let before: URL
    private let records: Records

    public init(folder: URL) {
        file = folder.appendingPathComponent("vault.pv")
        before = folder.appendingPathComponent("before.pv")
        records = Records(file: folder.appendingPathComponent("seen.json"))
    }

    public var exists: Bool { isThere(file) }

    public func read() throws -> Data { try Data(contentsOf: file) }

    /// Refuses a file that is not a vault, an older copy, and another vault than the one here. `ifRekeyed` is
    /// called when this one has a new master key, so that Face ID and the PIN no longer fit.
    public func bringIn(_ incoming: Data, ifRekeyed: () -> Void) throws {
        let header = try VaultFile.readHeader(incoming)
        if try records.isOlder(header) {
            throw PhoneError("This is an older copy of your vault than one this phone has already opened. An old copy would "
                + "quietly undo password changes, so it was not brought in. Make a new backup on your computer and use that one. "
                + "If you are sure this is your newest one, press Forget this phone, then bring it over again.")
        }

        // The copy here may be damaged, and that is one reason to bring a new one: then any vault will do.
        let current = (try? read()).flatMap { try? VaultFile.readHeader($0) }
        if let current {
            guard current.vaultId == header.vaultId else {
                throw PhoneError("That is a different vault than the one on this phone. To use it here, press Forget this phone first.")
            }
            // Only opening the new file shows whether all of it arrived. Until then the old one stays.
            if !isThere(before) { try write(read(), to: before) }
        }
        if current?.epoch != header.epoch { ifRekeyed() }
        try write(incoming, to: file)
    }

    /// The credentials in it. Opening is what proves a file genuine and whole, so only then is it written down as
    /// the newest one, and the copy from before let go.
    public func entries(masterKey: Data) throws -> [Entry] {
        let vault = try read()
        let entries: [Entry]
        do {
            entries = try VaultFile.readEntries(vault, masterKey: masterKey)
        } catch {
            guard isThere(before) else { throw error }
            try write(Data(contentsOf: before), to: file)
            try FileManager.default.removeItem(at: before)
            throw PhoneError("The vault file you brought over is damaged, so the copy from before is back. Bring the file over "
                + "again. If that file had new 12 words, the copy from before still opens with the old ones.")
        }
        try records.opened(VaultFile.readHeader(vault))
        if isThere(before) { try FileManager.default.removeItem(at: before) }
        return entries
    }

    private func isThere(_ url: URL) -> Bool { FileManager.default.fileExists(atPath: url.path) }

    /// Atomic, or a kill mid-write leaves a half file.
    private func write(_ vault: Data, to url: URL) throws {
        try vault.write(to: url, options: [.atomic, .completeFileProtection])
    }
}
