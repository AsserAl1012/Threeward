import Foundation

/// The other device, as two plain streams of bytes, one each way: over Bluetooth in the app, through
/// memory in the tests. The bytes come in as pieces cut anywhere, and are read as if they had never
/// been cut. Nothing is checked here, so nothing that comes in is to be trusted: DESIGN.md, "Sync".
open class SyncLink {
    private let changed = NSCondition()
    private var bytes = Data()
    private var isGone = false

    public init() {}

    /// A piece came in. Called by whatever carries the bytes.
    public func received(_ piece: Data) {
        changed.lock()
        bytes.append(piece)
        changed.broadcast()
        changed.unlock()
    }

    /// No more will come. What came in before can still be read.
    public func gone() {
        changed.lock()
        isGone = true
        changed.broadcast()
        changed.unlock()
    }

    /// The next bytes, this many. Throws when they are not all here by then, or when the other
    /// device goes before it has sent them. This blocks, so never call it on the main thread.
    public func read(_ count: Int, until: Date) throws -> Data {
        changed.lock()
        defer { changed.unlock() }
        while bytes.count < count {
            if isGone { throw SyncError("The other device is gone.") }
            if !changed.wait(until: until) { throw SyncError("The other device took too long.") }
        }
        let next = Data(bytes.prefix(count))
        bytes = Data(bytes.dropFirst(count))
        return next
    }

    /// Done when the other device has the bytes. Throws when it is gone.
    open func send(_ bytes: Data) throws { fatalError("Whatever carries the bytes does this.") }

    /// Ends it, for both sides.
    open func close() { fatalError("Whatever carries the bytes does this.") }
}

/// Something about the sync did not work, with words for the person.
public struct SyncError: LocalizedError {
    public let errorDescription: String?

    public init(_ what: String) { errorDescription = what }
}
