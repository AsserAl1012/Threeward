import Foundation

/// The newest epoch and revision of each vault this phone has opened, kept in `file`. Only opening a vault
/// proves its header is genuine, so only opening raises them: a copy with an edited header never opens, and so
/// can never make the real copies look old. Records in the Android app (Rules.kt) follows the same rules.
public struct Records {
    private struct Newest: Codable {
        let epoch: Int
        let revision: Int64
    }

    private let file: URL

    public init(file: URL) { self.file = file }

    /// True for an older copy of a vault this phone has opened - an old copy put back.
    public func isOlder(_ header: VaultHeader) throws -> Bool {
        guard let newest = try read()[header.vaultId] else { return false }
        return VaultFile.isRollback(header, highestEpochSeen: newest.epoch, highestRevisionSeen: newest.revision)
    }

    /// After the vault with this header opened: remember it if it is the newest copy yet.
    public func opened(_ header: VaultHeader) throws {
        var seen = try read()
        // Not newer: nothing to write. A phone with no space left must still open its vault.
        if let newest = seen[header.vaultId], (header.epoch, header.revision) <= (newest.epoch, newest.revision) { return }
        seen[header.vaultId] = Newest(epoch: header.epoch, revision: header.revision)
        try JSONEncoder().encode(seen).write(to: file, options: [.atomic, .completeFileProtection])
    }

    /// By vault id. A damaged file is an error: taken for "nothing opened yet", it would let an old copy in.
    private func read() throws -> [String: Newest] {
        guard FileManager.default.fileExists(atPath: file.path) else { return [:] }
        let written = try Data(contentsOf: file)
        do {
            return try JSONDecoder().decode([String: Newest].self, from: written)
        } catch {
            throw PhoneError("This phone's record of your vault is damaged. Use Forget this phone, then bring your vault over again.")
        }
    }
}
