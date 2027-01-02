import Foundation

private let version: UInt8 = 1, nameSize = 64, pieceSize = 4096, maxSize = 16 << 20
private let label = Data("pv1:sync".utf8)

/// What became of the vault that came in. The computer tells the person.
public enum SyncAnswer: UInt8, CaseIterable {
    case saved = 1, older, refused
}

/// The phone's side of a sync: answers one computer after the other until one proves that it holds the
/// same master key, and takes the vault from that one. What goes over, and why: DESIGN.md, "Sync".
public final class SyncFromComputer {
    private let accept: () throws -> SyncLink
    private let psk: Data, name: Data, privateKey: Data?
    private let toProve: TimeInterval, toAnswer: TimeInterval

    /// `privateKey` is for the tests only.
    public init(
        accept: @escaping () throws -> SyncLink, masterKey: Data, name: String,
        toProve: TimeInterval = 10, toAnswer: TimeInterval = 120, privateKey: Data? = nil
    ) {
        self.accept = accept
        psk = Noise.hkdf(masterKey, salt: Data(), info: label, count: 32)
        self.name = padded(name)
        self.toProve = toProve
        self.toAnswer = toAnswer
        self.privateKey = privateKey
    }

    /// Comes back once a vault has come in and `take` has said what became of it. `take` checks it, asks the
    /// person if it has to, and writes it. `coming` hears how much of it is here: 0 % while somebody still has
    /// to press Allow on the computer. Throws, with words for the person, when nothing came of it.
    /// This blocks, so never call it on the main thread.
    public func run(coming: (_ percent: Int) -> Void, take: (_ vault: Data) -> SyncAnswer) throws -> SyncAnswer {
        while true {
            let link = try accept()
            defer { link.close() }
            guard let noise = meet(link) else { continue }
            coming(0)
            let answer = take(try receive(link, noise, coming))
            // When this fails, the computer tells the person to look here, and here it says how it went.
            try? link.send(noise.seal(Data([answer.rawValue])))
            return answer
        }
    }

    /// Both sides prove that they hold the same key. Nil when that fails, whatever the reason is: it was
    /// not your computer then, and the next one gets its turn.
    private func meet(_ link: SyncLink) -> Noise? {
        let until = Date() + toProve
        do {
            let first = try link.read(1 + Noise.keySize + Noise.tagSize, until: until)
            let noise = try Noise(psk: psk, prologue: label + Data([version]), privateKey: privateKey)
            guard first.first == version else {
                try link.send(Data([version]))
                return nil
            }
            guard (try? noise.hear(Data(first.dropFirst()))) != nil else {
                try link.send(Data([0]))
                return nil
            }
            try link.send(Data([version]) + noise.say(name))
            _ = try noise.open(link.read(Noise.tagSize, until: until))
            return noise
        } catch {
            return nil
        }
    }

    private func receive(_ link: SyncLink, _ noise: Noise, _ coming: (Int) -> Void) throws -> Data {
        func next(_ size: Int) throws -> Data {
            try noise.open(link.read(size + Noise.tagSize, until: Date() + toAnswer))
        }
        do {
            let size = try next(4).reduce(0) { $0 << 8 | Int($1) }
            guard size <= maxSize else { throw SyncError("No vault is that big: \(size).") }
            var vault = Data()
            while vault.count < size {
                vault += try next(min(pieceSize, size - vault.count))
                coming(100 * vault.count / size)
            }
            return vault
        } catch {
            throw SyncError("The computer did not send the vault, so nothing has changed on this phone.")
        }
    }
}

/// Cut at a whole character, with zeros after it.
private func padded(_ name: String) -> Data {
    var fits = name
    while fits.utf8.count > nameSize { fits.removeLast() }
    return Data(fits.utf8) + Data(count: nameSize - fits.utf8.count)
}
