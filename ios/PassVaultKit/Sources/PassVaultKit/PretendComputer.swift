import Foundation

/// Throwaway: plays the computer in memory, for pictures in the Simulator, which has no Bluetooth. It stands where
/// BluetoothPeripheral does. The test puts a vault, and what to do with it, into the folder -pretendComputer names.
public final class PretendComputer {
    private final class Wire: SyncLink {
        var other: Wire!
        override func send(_ bytes: Data) throws { other.received(bytes) }
        override func close() {
            gone()
            other.gone()
        }
    }

    private let changed = NSCondition()
    private var problem: String?
    private var phone: Wire?

    public init() {}

    public func accept() throws -> SyncLink {
        let folder = URL(fileURLWithPath: UserDefaults.standard.string(forKey: "pretendComputer")!)
        let does = try String(contentsOf: folder.appendingPathComponent("does"), encoding: .utf8)
        let vault = try Data(contentsOf: folder.appendingPathComponent("vault"))
        let key = try VaultFile.unlockWithPhrase(vault, phrase: "robot update wood buffalo behind later dismiss loyal brass trust eye shadow")
        changed.lock()
        defer { changed.unlock() }
        let until = Date() + 3   // nobody is there at first
        while problem == nil && changed.wait(until: until) {}
        if let problem { throw SyncError(problem) }
        let computer = Wire(), phone = Wire()
        computer.other = phone
        phone.other = computer
        self.phone = phone
        Thread.detachNewThread {
            do { try Self.play(computer, key, vault, does, folder) } catch { print("the computer: \(error.localizedDescription)") }
        }
        return phone
    }

    public func stop(_ why: String = "The sync was ended on this phone.") {
        changed.lock()
        problem = problem ?? why
        let last = phone
        changed.broadcast()
        changed.unlock()
        last?.gone()
    }

    private static func play(_ link: Wire, _ key: Data, _ vault: Data, _ does: String, _ folder: URL) throws {
        let until = Date() + 300, label = Data("pv1:sync".utf8)
        let noise = try Noise(psk: Noise.hkdf(key, salt: Data(), info: label, count: 32), prologue: label + Data([1]))
        try link.send(Data([1]) + noise.say(Data()))
        _ = try link.read(1, until: until)
        _ = try noise.hear(link.read(112, until: until))
        try link.send(noise.seal(Data()))
        Thread.sleep(forTimeInterval: 6)   // somebody has to press Allow
        try link.send(noise.seal(withUnsafeBytes(of: UInt32(vault.count).bigEndian) { Data($0) }))
        for start in stride(from: 0, to: vault.count, by: 4096) {
            if does == "drop" && start > vault.count / 2 { return link.close() }
            try link.send(noise.seal(vault[start..<min(start + 4096, vault.count)]))
            Thread.sleep(forTimeInterval: 1)
        }
        let answer = try noise.open(link.read(17, until: until))[0]
        try Data([answer + 48]).write(to: folder.appendingPathComponent("answer"))
    }
}
