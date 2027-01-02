import Foundation

// What the phone does with a vault that came in over Bluetooth: DESIGN.md, "Sync". SyncRules.kt in the Android app
// follows the same rules.

/// What became of it: the answer for the computer, and what is in it if it was taken, or else why it was not.
public struct Taken {
    public let answer: SyncAnswer
    public let entries: [Entry]?
    public let words: String
}

/// Credentials here that are not in `coming`, or in an earlier version. One that was deleted here and comes back is nothing lost.
func lost(_ here: [Entry], in coming: [Entry]) -> [Entry] {
    let there = Dictionary(grouping: coming, by: \.id)
    return here.filter { mine in !mine.deleted && !(there[mine.id] ?? []).contains { $0.updatedAt >= mine.updatedAt } }
}

extension VaultCopy {
    /// Checks the vault the computer `sent` and puts it in the place of the one here, which has the credentials in
    /// `here`. `replace` hears which of them would be lost, and says whether to go on.
    public func take(_ sent: Data, masterKey: Data, here: [Entry], replace: (_ lost: [Entry]) throws -> Bool) -> Taken {
        func no(_ answer: SyncAnswer, _ words: String) -> Taken { Taken(answer: answer, entries: nil, words: words) }
        do {
            let header = try VaultFile.readHeader(sent)
            let coming = try VaultFile.readEntries(sent, masterKey: masterKey)
            let current = try VaultFile.readHeader(read())
            guard header.vaultId == current.vaultId, header.epoch == current.epoch else {
                throw PhoneError("It is a different vault than the one on this phone.")
            }

            if try records.isOlder(header) {
                return no(.older, "The vault on your computer is older than one this phone has already opened. Somebody may have "
                    + "put an old copy back on the stick. It would quietly undo password changes, so nothing has changed on this phone.")
            }
            let gone = lost(here, in: coming)
            if try !gone.isEmpty && !replace(gone) { return no(.refused, "Nothing has changed on this phone.") }

            // The vault first. The other way round, being stopped in between would make the copy here look like an
            // old one put back.
            try write(sent, to: file)
            try records.opened(header)
            return Taken(answer: .saved, entries: coming, words: "")
        } catch {
            return no(.refused, "The vault from your computer was not taken. " + error.localizedDescription)
        }
    }
}
