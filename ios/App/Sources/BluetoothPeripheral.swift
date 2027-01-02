import CoreBluetooth
import PassVaultKit

/// This phone's Bluetooth, for a sync: it shows Threeward's service while it waits for a computer, and carries bytes
/// to and from one at a time. Whose computer it is gets decided on top of it: DESIGN.md, "Sync".
/// BluetoothServer.kt does the same on Android.
final class BluetoothPeripheral: NSObject, CBPeripheralManagerDelegate {
    private let toPhone = CBMutableCharacteristic(type: id(2), properties: .write, value: nil, permissions: .writeable)
    private let fromPhone = CBMutableCharacteristic(type: id(3), properties: .indicate, value: nil, permissions: .readable)

    /// iOS calls from here, and the manager is only used here.
    private let queue = DispatchQueue(label: "bluetooth")
    private var manager: CBPeripheralManager!

    /// Guards the four below, and wakes the sync when one of them changes.
    private let changed = NSCondition()
    private var isOffered = false
    private var hasRoom = true
    private var computer: Computer?
    private var problem: String?   // this is over, and why

    /// The first time, iOS asks here whether the app may use Bluetooth. It also says so when Bluetooth is off.
    override init() {
        super.init()
        manager = CBPeripheralManager(delegate: self, queue: queue, options: [CBPeripheralManagerOptionShowPowerAlertKey: true])
    }

    /// Shows the service until a computer comes. The next one can come once that link is closed. This blocks.
    func accept() throws -> SyncLink {
        try wait { isOffered }
        queue.sync { manager.startAdvertising([CBAdvertisementDataServiceUUIDsKey: [id(1)]]) }   // the id and nothing else, so no name
        defer { queue.sync { manager.stopAdvertising() } }
        try wait { computer != nil }
        return computer!
    }

    /// Ends it at once, whatever it is doing. From any thread.
    func stop(_ why: String = "The sync was ended on this phone.") {
        var last: Computer?
        change {
            problem = problem ?? why
            last = computer
        }
        last?.gone()
        queue.async { [self] in
            manager.stopAdvertising()
            manager.removeAllServices()
        }
    }

    /// Until this is so, or until that time. Throws when it is over.
    private func wait(until: Date = .distantFuture, for this: () -> Bool) throws {
        changed.lock()
        defer { changed.unlock() }
        while problem == nil && !this() && changed.wait(until: until) {}
        if let problem { throw SyncError(problem) }
    }

    private func change(_ what: () -> Void) {
        changed.lock()
        what()
        changed.broadcast()
        changed.unlock()
    }

    private func known(_ central: CBCentral) -> Computer? {
        changed.lock()
        defer { changed.unlock() }
        return computer?.central.identifier == central.identifier ? computer : nil
    }

    // ---- what iOS says ----

    func peripheralManagerDidUpdateState(_ manager: CBPeripheralManager) {
        switch manager.state {
        case .unknown: break   // it says more in a moment
        case .unauthorized where CBPeripheralManager.authorization == .notDetermined: break   // the person has not answered yet
        case .poweredOn:
            let service = CBMutableService(type: id(1), primary: true)
            service.characteristics = [toPhone, fromPhone]
            manager.add(service)
        case .unauthorized: stop("Threeward may not use Bluetooth. Allow it in your phone's settings, under Privacy & Security.")
        case .unsupported: stop("This phone's Bluetooth cannot do this.")
        default: stop("Bluetooth is off on this phone. Switch it on, then try again.")
        }
    }

    func peripheralManager(_: CBPeripheralManager, didAdd: CBService, error: Error?) {
        if let error { stop("This phone could not offer the sync over Bluetooth. " + error.localizedDescription) } else { change { isOffered = true } }
    }

    func peripheralManagerDidStartAdvertising(_: CBPeripheralManager, error: Error?) {
        if let error { stop("This phone could not show itself over Bluetooth. " + error.localizedDescription) }
    }

    // iOS never says that a computer has connected. One that wants to sync subscribes, and unsubscribes when it is done.
    // When the link drops, iOS says that it has unsubscribed.
    func peripheralManager(_: CBPeripheralManager, central: CBCentral, didSubscribeTo: CBCharacteristic) {
        change { if computer == nil { computer = Computer(central, self) } }
    }

    func peripheralManager(_: CBPeripheralManager, central: CBCentral, didUnsubscribeFrom: CBCharacteristic) {
        guard let computer = known(central) else { return }
        change { computer.isHere = false }
        computer.gone()
    }

    func peripheralManager(_ manager: CBPeripheralManager, didReceiveWrite requests: [CBATTRequest]) {
        let computer = known(requests[0].central)
        // "Unlikely error" is for a computer that is not the one in hand. Some of the others make it ask the phone to pair.
        manager.respond(to: requests[0], withResult: computer == nil ? .unlikelyError : .success)
        for request in requests { computer?.received(request.value ?? Data()) }
    }

    func peripheralManagerIsReady(toUpdateSubscribers: CBPeripheralManager) {
        change { hasRoom = true }
    }

    private final class Computer: SyncLink {
        let central: CBCentral
        var isHere = true
        private unowned let radio: BluetoothPeripheral

        init(_ central: CBCentral, _ radio: BluetoothPeripheral) {
            self.central = central
            self.radio = radio
        }

        override func send(_ bytes: Data) throws {
            var rest = bytes
            while !rest.isEmpty {
                let piece = Data(rest.prefix(min(central.maximumUpdateValueLength, 512)))
                radio.change { radio.hasRoom = false }
                if radio.queue.sync(execute: { radio.manager.updateValue(piece, for: radio.fromPhone, onSubscribedCentrals: [central]) }) {
                    rest = rest.dropFirst(piece.count)
                } else {
                    // iOS has no room for it now, and says when it has.
                    try radio.wait { radio.hasRoom || !isHere }
                    if !isHere { throw SyncError("The computer is gone.") }
                }
            }
        }

        /// iOS does not say when the last piece is over there. The computer leaves when it has it, so this gives it three
        /// seconds. The phone cannot end a link the computer made: from here on it answers that computer's writes with an error.
        override func close() {
            try? radio.wait(until: Date() + 3) { !isHere }
            radio.change { radio.computer = nil }
        }
    }
}

/// 1 is the service, 2 goes to the phone, 3 comes from the phone.
private func id(_ n: Int) -> CBUUID { CBUUID(string: "6F80000\(n)-D43A-434D-AA74-9483D9AC3C88") }
