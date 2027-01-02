import Foundation
import PassVaultKit
import SwiftUI
import UIKit

/// What went wrong, or that it went right. Each one is new, also when it says the same as the last.
struct News: Equatable {
    let id = UUID()
    let text: String
    var isGood = true
}

/// The phone's copy of the vault and the ways into it.
///
/// Version 1 only reads. Changes are made on the computer and brought over by a sync, or by importing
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

    /// Shown under the title, where it is in view on a small iPhone too, and read out by VoiceOver.
    @Published var news: News?

    @Published var search = ""

    private var masterKey: Data?

    /// Bumped by lock(). An unlock that was already running checks it before publishing, so
    /// locking during the second Argon2 takes cannot be undone by the work finishing late.
    /// UnlockView throws away what was typed when it changes.
    @Published private(set) var generation = 0

    private let folder: URL
    private let copy: VaultCopy
    private let pin: PinKey

    init() {
        let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        var folder = support.appendingPathComponent("Threeward", isDirectory: true)
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)

        // Keep all of it out of iCloud and iTunes backups. The computer's side is the backup.
        var values = URLResourceValues()
        values.isExcludedFromBackup = true
        try? folder.setResourceValues(values)

        self.folder = folder
        copy = VaultCopy(folder: folder)
        pin = PinKey(file: folder.appendingPathComponent("pin.json"))
        look()
    }

    var shown: [Entry] {
        entries
            .filter { !$0.deleted && $0.matches(search) }
            .sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }

    // ---- bringing a vault over from the computer ----

    /// Copy in a vault file the person picked. VaultCopy says which ones it refuses.
    func importVault(from url: URL) throws {
        let reachable = url.startAccessingSecurityScopedResource()
        defer {
            if reachable { url.stopAccessingSecurityScopedResource() }
            look()
        }

        // A video picked by mistake must not use up all the memory.
        if let size = try url.resourceValues(forKeys: [.fileSizeKey]).fileSize, size > 64 << 20 {
            throw PhoneError("That file is far too big to be a Threeward vault.")
        }
        try copy.bringIn(Data(contentsOf: url)) {
            Keychain.forgetMasterKey()
            pin.forget()
        }
    }

    // ---- the newest vault, over Bluetooth ----

    private var radio: BluetoothPeripheral?

    /// Waits for a computer with this vault open and takes the vault it sends: DESIGN.md, "Sync". `coming` hears how
    /// much of it is here, 0 % while somebody still has to press Allow there.
    func syncFromComputer(coming: @escaping @MainActor (_ percent: Int) -> Void) async throws {
        let key = try openKey().wipedAfterUse(), here = entries, g = generation
        let name = UIDevice.current.name, radio = BluetoothPeripheral()
        self.radio = radio
        defer { if self.radio === radio { endSync() } }

        let taken: Taken = try await inItsOwnThread { [copy] in
            var taken: Taken!
            _ = try SyncFromComputer(accept: radio.accept, masterKey: key, name: name).run(
                coming: { percent in
                    DispatchQueue.main.async {
                        // Your computer going on with it counts as use: being left alone must not cut off a big vault.
                        self.touched()
                        coming(percent)
                    }
                },
                take: { sent in
                    taken = copy.take(sent, masterKey: key, here: here) { lost in try self.mayGo(lost) { self.radio === radio } }
                    return taken.answer
                })
            return taken
        }
        guard g == generation else { return }   // locked meanwhile
        guard let new = taken.entries else { throw PhoneError(taken.words) }
        entries = new
    }

    func endSync() {
        radio?.stop()
        radio = nil
        answer(nil)
    }

    // ---- a vault that came in and lacks something of the one here ----

    /// The app asks about it, and bringing it in waits for the answer.
    @Published private(set) var question: Question?

    /// Not on the main thread: this blocks until there is an answer. Throws if the app was locked meanwhile, or the page left.
    private nonisolated func mayGo(_ lost: [Entry], isWanted: @escaping @MainActor () -> Bool) throws -> Bool {
        let question = Question(lost)
        DispatchQueue.main.async {
            if isWanted() { self.question = question } else { question.answer(nil) }
        }
        return try question.wait()
    }

    /// nil: nobody is there to answer it any more.
    func answer(_ goOn: Bool?) {
        question?.answer(goOn)
        question = nil
    }

    /// For what waits for minutes. Swift has only a few threads of its own.
    private nonisolated func inItsOwnThread<T>(_ work: @escaping () throws -> T) async throws -> T {
        try await withCheckedThrowingContinuation { done in
            Thread.detachNewThread { done.resume(with: Result(catching: work)) }
        }
    }

    // ---- the ways in ----
    //
    // Each stays on the main actor and pushes only its slow call off, so published state is
    // never written from a background thread. Argon2id takes about a second on a phone.

    func openWithPhrase(_ phrase: String) async throws {
        try Mnemonic.parse(phrase)   // gives a per-word message on a typo

        let g = generation
        let vault = try copy.read()
        let key = try await Task.detached(priority: .userInitiated) {
            do {
                return try VaultFile.unlockWithPhrase(vault, phrase: phrase)
            } catch VaultError.wrongKey {
                throw PhoneError("Those 12 words are a valid phrase, but they do not open this vault.")
            }
        }.value
        try await finishOpening(key: key, generation: g)

        look()
        choosingWaysIn = isOpen
        if isOpen { news = News(text: "Your vault is open.") }
    }

    func openWithFaceId() async throws {
        defer { look() }   // gone if the phone's faces or fingerprints changed

        let g = generation
        guard let key = try await Keychain.loadMasterKey() else { return }
        try await finishOpening(key: key, generation: g)
    }

    func openWithPin(_ typed: String) async throws {
        defer { look() }   // gone after the tenth wrong one

        let g = generation
        let vaultId = try VaultFile.readHeader(copy.read()).vaultId
        let key = try await Task.detached(priority: .userInitiated) { [pin] in
            try pin.load(typed, vaultId: vaultId)
        }.value
        try await finishOpening(key: key, generation: g)
    }

    func turnOnFaceId() async throws {
        defer { look() }
        // Tried once now, so that nobody finds out later that it does not know them. iOS also asks here
        // whether the app may use Face ID at all.
        if try await Keychain.ask() != nil {
            try Keychain.saveMasterKey(openKey())
            news = News(text: "\(biometry.name) is on.")
        }
    }

    func turnOnPin(_ chosen: String) async throws {
        if let problem = PinKey.problem(with: chosen) { throw PhoneError(problem) }
        defer { look() }

        let key = try openKey()
        let vaultId = try VaultFile.readHeader(copy.read()).vaultId
        try await Task.detached(priority: .userInitiated) { [pin] in
            try pin.save(chosen, masterKey: key, vaultId: vaultId)
        }.value
        news = News(text: "A PIN is on.")
    }

    func turnOffFaceId() {
        Keychain.forgetMasterKey()
        look()
        news = News(text: "\(biometry.name) is off.")
    }

    func turnOffPin() {
        pin.forget()
        look()
        news = News(text: "The PIN is off.")
    }

    func lock() {
        generation += 1
        endSync()

        // Zero in place. `var copy = masterKey` then resetBytes would wipe a fresh copy and
        // leave the real bytes untouched, because Data is copy-on-write.
        if let count = masterKey?.count { masterKey?.resetBytes(in: 0..<count) }
        masterKey = nil

        entries = []
        search = ""
        news = nil   // it can quote one of the 12 words
        isOpen = false
        choosingWaysIn = false
    }

    /// Wipe everything this app holds. The computer's side and your 12 words are untouched.
    func forgetEverything() throws {
        lock()
        Keychain.forgetMasterKey()
        defer { look() }
        for file in try FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil) {
            try FileManager.default.removeItem(at: file)
        }
    }

    // ---- five minutes without a touch ----

    private var lastTouch = ContinuousClock.now

    private static let timeAlone: Duration = {
        #if DEBUG
        // Debug builds only: the play-test in UITests cannot wait that long, so it starts the app with
        // -lockAfter <seconds>. Release builds do not contain this.
        let sooner = UserDefaults.standard.integer(forKey: "lockAfter")
        if sooner > 0 { return .seconds(sooner) }
        #endif
        return .seconds(5 * 60)
    }()

    func touched() { lastTouch = .now }

    /// Runs while the vault is open, and locks it once nobody has touched the app for that long.
    func lockWhenLeftAlone() async throws {
        touched()
        while ContinuousClock.now < lastTouch + Self.timeAlone {
            try await Task.sleep(until: lastTouch + Self.timeAlone, clock: .continuous)
        }
        lock()
        news = News(text: "Locked, because nobody used it for a while.")
    }

    // ---- plumbing ----

    /// Look again at what is on this phone.
    private func look() {
        hasVault = copy.exists
        hasFaceId = hasVault && Keychain.hasMasterKey
        hasPin = hasVault && pin.isSetUp
        biometry = Keychain.biometry()
    }

    private func openKey() throws -> Data {
        guard let masterKey else { throw PhoneError("Open the vault with your 12 words first.") }
        return masterKey
    }

    private func finishOpening(key: Data, generation g: Int) async throws {
        let opened = try await inItsOwnThread { [copy] in
            try copy.entries(masterKey: key) { lost in try self.mayGo(lost) { self.generation == g } }
        }
        // Locked while this was working - throw the result away rather than quietly
        // unlocking an app that is sitting in the background.
        guard g == generation else { return }

        entries = opened
        masterKey = key
        isOpen = true
    }
}

private extension Data {
    /// A copy that is wiped as soon as nobody uses it any more. A sync has the key for minutes, and lock() can only wipe
    /// one that nobody else has.
    func wipedAfterUse() -> Data {
        let memory = UnsafeMutableRawBufferPointer.allocate(byteCount: count, alignment: 1)
        copyBytes(to: memory)
        return Data(bytesNoCopy: memory.baseAddress!, count: count, deallocator: .custom { memory, count in
            memset_s(memory, count, 0, count)
            memory.deallocate()
        })
    }
}
