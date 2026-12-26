import Foundation
import PassVaultKit
import SwiftUI

/// The newest copy of the vault this phone has opened. Never leaves the device.
struct PhoneState: Codable {
    let vaultId: String
    let highestEpochSeen: Int
    let highestRevisionSeen: Int64
}

/// The phone's copy of the vault and the ways into it.
///
/// Version 1 only reads. Changes are made on the computer and brought over by importing
/// the vault file again, which skips the whole question of merging two edits.
@MainActor
final class PhoneVault: ObservableObject {
    @Published private(set) var entries: [Entry] = []
    @Published private(set) var isOpen = false

    // What is on this phone. look() keeps these right.
    @Published private(set) var hasVault = false
    @Published private(set) var hasFaceId = false
    @Published private(set) var hasPin = false
    @Published private(set) var biometry = Keychain.biometry()

    /// Right after the 12 words opened the vault, and only then: Face ID and the PIN can be set up
    /// or changed. Someone who gets hold of the open phone cannot add a way in of their own.
    @Published var choosingWaysIn = false

    @Published var search = ""

    private var state: PhoneState?
    private var masterKey: Data?

    /// Bumped by lock(). An unlock that was already running checks it before publishing, so
    /// locking during the second Argon2 takes cannot be undone by the work finishing late.
    private var generation = 0

    private let vaultPath: URL
    private let statePath: URL
    private let pin: PinKey

    init() {
        let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        var folder = support.appendingPathComponent("Threeward", isDirectory: true)
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)

        // Keep all of it out of iCloud and iTunes backups. The computer's side is the backup.
        var values = URLResourceValues()
        values.isExcludedFromBackup = true
        try? folder.setResourceValues(values)

        vaultPath = folder.appendingPathComponent("vault.pv")
        statePath = folder.appendingPathComponent("phone.json")
        pin = PinKey(file: folder.appendingPathComponent("pin.json"))
        state = (try? Data(contentsOf: statePath)).flatMap { try? JSONDecoder().decode(PhoneState.self, from: $0) }
        look()
    }

    var shown: [Entry] {
        entries
            .filter { !$0.deleted && $0.matches(search) }
            .sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }

    // ---- bringing a vault over from the computer ----

    /// Copy in a vault file the user picked. Refuses one older than we have already seen,
    /// which is what stops an old copy quietly undoing a password change.
    func importVault(from url: URL) throws {
        let reachable = url.startAccessingSecurityScopedResource()
        defer { if reachable { url.stopAccessingSecurityScopedResource() } }

        // A video picked by mistake must not use up all the memory.
        if let size = try url.resourceValues(forKeys: [.fileSizeKey]).fileSize, size > 64 << 20 {
            throw PhoneError("That file is far too big to be a Threeward vault.")
        }
        let incoming = try Data(contentsOf: url)
        let header = try VaultFile.readHeader(incoming)
        if isOld(header) { throw VaultError.olderThanWeHaveSeen }

        // A different vault, or one re-keyed after a theft, has a new master key: Face ID and the PIN no
        // longer fit. The copy here may be damaged - that is one reason to bring a new one - so a header
        // that cannot be read counts as different.
        let current = (try? Data(contentsOf: vaultPath)).flatMap { try? VaultFile.readHeader($0) }
        if current?.vaultId != header.vaultId || current?.epoch != header.epoch {
            Keychain.forgetMasterKey()
            pin.forget()
        }

        // Atomic, or a kill mid-write leaves a half file that nothing can open and no
        // screen can replace.
        try incoming.write(to: vaultPath, options: [.atomic, .completeFileProtection])
        look()
    }

    // ---- the ways in ----
    //
    // Each stays on the main actor and pushes only its slow call off, so published state is
    // never written from a background thread. Argon2id takes about a second on a phone, and
    // the Face ID read blocks until the person answers the prompt.

    func openWithPhrase(_ phrase: String) async throws {
        try Mnemonic.parse(phrase)   // gives a per-word message on a typo

        let g = generation
        let vault = try Data(contentsOf: vaultPath)
        let key = try await Task.detached(priority: .userInitiated) {
            try VaultFile.unlockWithPhrase(vault, phrase: phrase)
        }.value
        try finishOpening(vault: vault, key: key, generation: g)

        look()
        choosingWaysIn = isOpen
    }

    func openWithFaceId() async throws {
        defer { look() }   // gone if the phone's faces or fingerprints changed

        let g = generation
        guard let key = try await Task.detached(priority: .userInitiated, operation: { try Keychain.loadMasterKey() }).value
        else { return }
        try finishOpening(vault: Data(contentsOf: vaultPath), key: key, generation: g)
    }

    func openWithPin(_ typed: String) async throws {
        defer { look() }   // gone after the tenth wrong one

        let g = generation
        let vault = try Data(contentsOf: vaultPath)
        let vaultId = try VaultFile.readHeader(vault).vaultId
        let key = try await Task.detached(priority: .userInitiated) { [pin] in
            try pin.load(typed, vaultId: vaultId)
        }.value
        try finishOpening(vault: vault, key: key, generation: g)
    }

    func turnOnFaceId() throws {
        defer { look() }
        try Keychain.saveMasterKey(openKey())
    }

    func turnOnPin(_ chosen: String) async throws {
        if let problem = PinKey.problem(with: chosen) { throw PhoneError(problem) }
        defer { look() }

        let key = try openKey()
        let vaultId = try VaultFile.readHeader(Data(contentsOf: vaultPath)).vaultId
        try await Task.detached(priority: .userInitiated) { [pin] in
            try pin.save(chosen, masterKey: key, vaultId: vaultId)
        }.value
    }

    func turnOffFaceId() {
        Keychain.forgetMasterKey()
        look()
    }

    func turnOffPin() {
        pin.forget()
        look()
    }

    func lock() {
        generation += 1

        // Zero in place. `var copy = masterKey` then resetBytes would wipe a fresh copy and
        // leave the real bytes untouched, because Data is copy-on-write.
        if let count = masterKey?.count { masterKey?.resetBytes(in: 0..<count) }
        masterKey = nil

        entries = []
        search = ""
        isOpen = false
        choosingWaysIn = false
    }

    /// Wipe everything this app holds. The computer's side and your 12 words are untouched.
    func forgetEverything() {
        lock()
        Keychain.forgetMasterKey()
        pin.forget()
        try? FileManager.default.removeItem(at: vaultPath)
        try? FileManager.default.removeItem(at: statePath)
        state = nil
        look()
    }

    // ---- plumbing ----

    /// Look again at what is on this phone.
    private func look() {
        hasVault = FileManager.default.fileExists(atPath: vaultPath.path)
        hasFaceId = hasVault && Keychain.hasMasterKey
        hasPin = hasVault && pin.isSetUp
        biometry = Keychain.biometry()
    }

    private func openKey() throws -> Data {
        guard let masterKey else { throw PhoneError("Open the vault with your 12 words first.") }
        return masterKey
    }

    /// True for an older copy of the vault this phone has opened.
    private func isOld(_ header: VaultHeader) -> Bool {
        guard let state, state.vaultId == header.vaultId else { return false }
        return VaultFile.isRollback(header, highestEpochSeen: state.highestEpochSeen, highestRevisionSeen: state.highestRevisionSeen)
    }

    private func finishOpening(vault: Data, key: Data, generation g: Int) throws {
        // Locked while this was working - throw the result away rather than quietly
        // unlocking an app that is sitting in the background.
        guard g == generation else { return }

        let loaded = try VaultFile.readEntries(vault, masterKey: key)
        let header = try VaultFile.readHeader(vault)

        masterKey = key
        entries = loaded
        isOpen = true

        // How new it is gets recorded only now. The header is plain text, and only the body opening
        // proves it: a backup with an edited header used to set the numbers sky-high, fail to open,
        // and then have every genuine copy refused as older.
        if !isOld(header) {
            state = PhoneState(vaultId: header.vaultId, highestEpochSeen: header.epoch, highestRevisionSeen: header.revision)
            try? JSONEncoder().encode(state).write(to: statePath, options: [.atomic, .completeFileProtection])
        }
    }
}
