package io.github.asseral1012.threeward

import android.annotation.SuppressLint
import android.bluetooth.BluetoothAdapter
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothGatt.GATT_SUCCESS
import android.bluetooth.BluetoothGattCharacteristic
import android.bluetooth.BluetoothGattDescriptor
import android.bluetooth.BluetoothGattServerCallback
import android.bluetooth.BluetoothGattService
import android.bluetooth.BluetoothManager
import android.bluetooth.BluetoothProfile
import android.bluetooth.BluetoothStatusCodes
import android.bluetooth.le.AdvertiseCallback
import android.bluetooth.le.AdvertiseData
import android.bluetooth.le.AdvertiseSettings
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.os.Build
import android.os.ParcelUuid
import io.github.asseral1012.threeward.sync.Link
import java.io.IOException
import java.util.UUID
import java.util.concurrent.CompletableFuture
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit.SECONDS

/**
 * This phone's Bluetooth, for a sync: it shows Threeward's service while it waits for a computer, and carries
 * bytes to and from one at a time. Whose computer it is gets decided on top of it: DESIGN.md, "Sync".
 */
@SuppressLint("MissingPermission") // the Sync screen asks for it before it opens this
class BluetoothServer(private val context: Context) : AutoCloseable {
    private val arrivals = LinkedBlockingQueue<Result<Link>>()
    private val linkSizes = ConcurrentHashMap<BluetoothDevice, Int>()
    private val serviceReady = CompletableFuture<Int>()
    @Volatile private var computer: Computer? = null

    private val toPhone = BluetoothGattCharacteristic(
        id(2),
        BluetoothGattCharacteristic.PROPERTY_WRITE,
        BluetoothGattCharacteristic.PERMISSION_WRITE,
    )
    private val fromPhone = BluetoothGattCharacteristic(id(3), BluetoothGattCharacteristic.PROPERTY_INDICATE, 0).apply {
        addDescriptor(BluetoothGattDescriptor(SUBSCRIBE, BluetoothGattDescriptor.PERMISSION_WRITE))
    }

    private val callback = object : BluetoothGattServerCallback() {
        override fun onServiceAdded(status: Int, service: BluetoothGattService) {
            serviceReady.complete(status)
        }

        override fun onMtuChanged(device: BluetoothDevice, mtu: Int) {
            linkSizes[device] = mtu
        }

        // Android tells about every device here, a watch too. A computer that wants to sync subscribes, and unsubscribes when it is done.
        override fun onDescriptorWriteRequest(
            device: BluetoothDevice, requestId: Int, descriptor: BluetoothGattDescriptor,
            preparedWrite: Boolean, responseNeeded: Boolean, offset: Int, value: ByteArray,
        ) {
            val comes = value.contentEquals(BluetoothGattDescriptor.ENABLE_INDICATION_VALUE)
            val known = computer?.takeIf { it.device == device }
            answer(device, requestId, responseNeeded, !comes || computer == null)
            if (!comes) known?.gone()
            else if (computer == null) computer = Computer(device).also { arrivals.put(Result.success(it)) }
        }

        override fun onCharacteristicWriteRequest(
            device: BluetoothDevice, requestId: Int, characteristic: BluetoothGattCharacteristic,
            preparedWrite: Boolean, responseNeeded: Boolean, offset: Int, value: ByteArray,
        ) {
            val from = computer?.takeIf { it.device == device && !preparedWrite }
            answer(device, requestId, responseNeeded, from != null)
            from?.received(value)
        }

        override fun onNotificationSent(device: BluetoothDevice, status: Int) {
            computer?.takeIf { it.device == device }?.arrived?.put(status)
        }

        override fun onConnectionStateChange(device: BluetoothDevice, status: Int, newState: Int) {
            if (newState != BluetoothProfile.STATE_DISCONNECTED) return
            linkSizes.remove(device)
            computer?.takeIf { it.device == device }?.gone()
        }
    }

    /** Nothing above hears of it when Bluetooth is switched off: the phone went on waiting, and nobody could see it. */
    private val switchedOff = object : BroadcastReceiver() {
        override fun onReceive(context: Context, intent: Intent) {
            if (manager.adapter.isEnabled) return
            arrivals.put(Result.failure(IOException("Bluetooth was switched off on this phone.")))
            computer?.gone()
        }
    }

    private val manager = context.getSystemService(BluetoothManager::class.java)
    private val advertiser = manager.adapter?.bluetoothLeAdvertiser ?: throw IOException("This phone's Bluetooth is off, or cannot do this.")
    private val server = manager.openGattServer(context, callback) ?: throw IOException("This phone's Bluetooth is off, or cannot do this.")

    init {
        val service = BluetoothGattService(id(1), BluetoothGattService.SERVICE_TYPE_PRIMARY)
        service.addCharacteristic(toPhone)
        service.addCharacteristic(fromPhone)
        server.addService(service)
        context.registerReceiver(switchedOff, IntentFilter(BluetoothAdapter.ACTION_STATE_CHANGED))
    }

    private fun answer(device: BluetoothDevice, requestId: Int, needed: Boolean, yes: Boolean) {
        if (needed) server.sendResponse(device, requestId, if (yes) GATT_SUCCESS else NOT_NOW, 0, null)
    }

    /** Shows the service until a computer comes. The next one can come once that link is closed. */
    fun accept(): Link {
        if (serviceReady.get(5, SECONDS) != GATT_SUCCESS) throw IOException("This phone could not offer the sync over Bluetooth.")
        arrivals.poll()?.let { return it.getOrThrow() } // the next one is here already, or Bluetooth is off by now
        val showing = object : AdvertiseCallback() {
            override fun onStartFailure(errorCode: Int) =
                arrivals.put(Result.failure(IOException("This phone could not show itself over Bluetooth ($errorCode).")))
        }
        advertiser.startAdvertising(
            AdvertiseSettings.Builder().setAdvertiseMode(AdvertiseSettings.ADVERTISE_MODE_LOW_LATENCY).setConnectable(true).build(),
            AdvertiseData.Builder().addServiceUuid(ParcelUuid(id(1))).build(), // the id and nothing else, so no name
            showing,
        )
        try {
            return arrivals.take().getOrThrow()
        } finally {
            advertiser.stopAdvertising(showing)
        }
    }

    override fun close() {
        context.unregisterReceiver(switchedOff)
        computer?.close()
        server.close()
    }

    private inner class Computer(val device: BluetoothDevice) : Link() {
        /** One entry for every piece the computer has. Android takes the next one only after that. */
        val arrived = LinkedBlockingQueue<Int>()

        override fun send(bytes: ByteArray) {
            val size = minOf((linkSizes[device] ?: 23) - 3, 512)
            for (at in bytes.indices step size) {
                val piece = bytes.copyOfRange(at, minOf(at + size, bytes.size))
                if (!indicate(piece) || arrived.poll(30, SECONDS) != GATT_SUCCESS) throw IOException("The computer is gone.")
            }
        }

        private fun indicate(piece: ByteArray): Boolean =
            if (Build.VERSION.SDK_INT >= 33) {
                server.notifyCharacteristicChanged(device, fromPhone, true, piece) == BluetoothStatusCodes.SUCCESS
            } else {
                @Suppress("DEPRECATION")
                fromPhone.value = piece
                @Suppress("DEPRECATION")
                server.notifyCharacteristicChanged(device, fromPhone, true)
            }

        /** The phone cannot end a link the computer made. From here on it answers that computer's writes with "not now". */
        override fun close() {
            gone()
            if (computer === this) computer = null
        }
    }

    private companion object {
        /** Bluetooth's "unlikely error". Some of the others make the computer ask the phone to pair. */
        const val NOT_NOW = 0x0E

        /** 1 is the service, 2 goes to the phone, 3 comes from the phone. */
        fun id(n: Int): UUID = UUID.fromString("6f80000$n-d43a-434d-aa74-9483d9ac3c88")

        /** Where a computer writes to subscribe. The same for every Bluetooth LE service there is. */
        val SUBSCRIBE: UUID = UUID.fromString("00002902-0000-1000-8000-00805f9b34fb")
    }
}
