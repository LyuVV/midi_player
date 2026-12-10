package com.companyname.midiplayer.midi

import android.Manifest
import androidx.annotation.RequiresApi
import android.bluetooth.BluetoothAdapter
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothGatt
import android.bluetooth.BluetoothGattCallback
import android.bluetooth.BluetoothGattCharacteristic
import android.bluetooth.BluetoothGattDescriptor
import android.bluetooth.BluetoothManager
import android.bluetooth.BluetoothProfile
import android.content.Context
import android.content.pm.PackageManager
import android.hardware.usb.UsbDevice
import android.hardware.usb.UsbManager
import android.media.midi.MidiDevice
import android.media.midi.MidiDeviceInfo
import android.media.midi.MidiManager
import android.media.midi.MidiOutputPort
import android.media.midi.MidiReceiver
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.util.Log
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import java.util.UUID

class MidiController(private val context: Context) {
    private val manager = context.getSystemService(Context.MIDI_SERVICE) as? MidiManager
    private val handler = Handler(Looper.getMainLooper())
    private var device: MidiDevice? = null
    private var port: MidiOutputPort? = null
    private var gatt: BluetoothGatt? = null
    private var bleTimeout: Runnable? = null

    private var runningStatus = 0
    private var expectedData = 0
    private var dataIndex = 0
    private val data = ByteArray(2)

    private val _status = MutableStateFlow("Not connected")
    val status: StateFlow<String> = _status

    private val _isConnected = MutableStateFlow(false)
    val isConnected: StateFlow<Boolean> = _isConnected

    private val _packetCount = MutableStateFlow(0)
    val packetCount: StateFlow<Int> = _packetCount

    private val _batteryLevel = MutableStateFlow<Int?>(null)
    val batteryLevel: StateFlow<Int?> = _batteryLevel

    private val _deviceInfo = MutableStateFlow("No MIDI device connected")
    val deviceInfo: StateFlow<String> = _deviceInfo

    private fun subscribeMidi(g: BluetoothGatt, characteristic: BluetoothGattCharacteristic) {
        val cccd = characteristic.getDescriptor(CCCD) ?: return
        g.setCharacteristicNotification(characteristic, true)
        val value = BluetoothGattDescriptor.ENABLE_NOTIFICATION_VALUE
        Log.d(TAG, "subscribing ${characteristic.uuid} value=${value.joinToString { "%02X".format(it) }}")
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            g.writeDescriptor(cccd, value)
        } else {
            @Suppress("DEPRECATION")
            cccd.value = value
            @Suppress("DEPRECATION")
            g.writeDescriptor(cccd)
        }
    }

    private val _events = MutableStateFlow<List<String>>(emptyList())
    val events: StateFlow<List<String>> = _events

    private val _messages = MutableStateFlow<List<MidiMessage>>(emptyList())
    val messages: StateFlow<List<MidiMessage>> = _messages

    private val _incoming = MutableSharedFlow<MidiMessage>(extraBufferCapacity = 256)
    val incoming: SharedFlow<MidiMessage> = _incoming

    @Suppress("DEPRECATION")
    fun deviceNames(): List<String> {
        val names = mutableListOf<String>()
        manager?.devices?.forEach { info ->
            val name = deviceName(info)
            names += name
            Log.d(TAG, "Device: '$name' id=${info.id} type=${info.type} out=${info.outputPortCount} in=${info.inputPortCount}")
        }

        if (hasBlePermission()) {
            @Suppress("MissingPermission")
            val adapter = (context.getSystemService(Context.BLUETOOTH_SERVICE) as? BluetoothManager)?.adapter
            @Suppress("MissingPermission")
            adapter?.bondedDevices?.forEach { bt ->
                if (bt.type == BluetoothDevice.DEVICE_TYPE_LE ||
                    bt.type == BluetoothDevice.DEVICE_TYPE_DUAL ||
                    bt.type == BluetoothDevice.DEVICE_TYPE_UNKNOWN
                ) {
                    bt.name?.takeIf { it.isNotBlank() }?.let { names += it }
                }
            }
        }
        return names.distinct()
    }

    fun usbDeviceCount(): Int = @Suppress("DEPRECATION") manager?.devices?.size ?: 0

    fun hasBlePermission(): Boolean =
        Build.VERSION.SDK_INT < Build.VERSION_CODES.S ||
            context.checkSelfPermission(Manifest.permission.BLUETOOTH_CONNECT) == PackageManager.PERMISSION_GRANTED

    fun connect(name: String) {
        Log.d(TAG, "connect('$name')")
        disconnect()
        val usbInfo = @Suppress("DEPRECATION") manager?.devices?.firstOrNull { deviceName(it) == name }
        if (usbInfo != null) {
            Log.d(TAG, "transport=USB")
            connectUsb(name)
            return
        }

        val ble = if (hasBlePermission()) {
            @Suppress("MissingPermission")
            (context.getSystemService(Context.BLUETOOTH_SERVICE) as? BluetoothManager)?.adapter?.bondedDevices
                ?.firstOrNull { it.name == name }
        } else null

        Log.d(TAG, "transport=${if (ble != null) "BLE" else "NONE"}")
        if (ble != null) connectBle(ble) else {
            _status.value = "MIDI device '$name' is not connected to this phone."
        }
    }

    @Suppress("DEPRECATION")
    private fun connectUsb(name: String) {
        val mgr = manager ?: run {
            _status.value = "MIDI service is not available."
            return
        }
        val info = mgr.devices.firstOrNull { deviceName(it) == name }
        if (info == null) {
            _status.value = "Device '$name' was not found."
            return
        }

        if (info.type == MidiDeviceInfo.TYPE_USB && Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
            val usbDevice: UsbDevice? = info.properties.getParcelable(MidiDeviceInfo.PROPERTY_USB_DEVICE)
            val usbManager = context.getSystemService(Context.USB_SERVICE) as? UsbManager
            if (usbDevice != null && usbManager != null && !usbManager.hasPermission(usbDevice)) {
                _status.value = "USB permission requested. Press Connect again after granting it."
                requestUsbPermission(usbManager, usbDevice)
                return
            }
        }

        _status.value = "Connecting to '$name'..."
        Log.d(TAG, "opening USB info id=${info.id} name='${deviceName(info)}' out=${info.outputPortCount}")
        mgr.openDevice(info, object : MidiManager.OnDeviceOpenedListener {
            override fun onDeviceOpened(opened: MidiDevice?) {
                if (opened == null) {
                    Log.w(TAG, "openDevice returned null for '$name'")
                    _status.value = "Failed to open MIDI device. Check USB permission and cable."
                    return
                }
                val outputPort = if (opened.info.outputPortCount > 0) opened.openOutputPort(0) else null
                if (outputPort == null) {
                    opened.close()
                    _status.value = "MIDI device has no output ports."
                    return
                }
                device = opened
                port = outputPort
                outputPort.connect(receiver)
                Log.d(TAG, "USB port connected: out=${opened.info.outputPortCount}, port=$outputPort")
                _status.value = "Connected: $name"
                _deviceInfo.value = "Name: $name\nTransport: USB MIDI\nInput: ready\nBattery: n/a"
                _isConnected.value = true
            }
        }, handler)
    }

    private fun requestUsbPermission(usbManager: UsbManager, usbDevice: UsbDevice) {
        val intent = android.content.Intent("com.companyname.midiplayer.USB_PERMISSION")
        val flags = android.app.PendingIntent.FLAG_UPDATE_CURRENT or android.app.PendingIntent.FLAG_IMMUTABLE
        val pendingIntent = android.app.PendingIntent.getBroadcast(
            context, 0, intent, flags,
        )
        val receiver = object : android.content.BroadcastReceiver() {
            override fun onReceive(ctx: android.content.Context?, received: android.content.Intent?) {
                val granted = received?.getBooleanExtra(UsbManager.EXTRA_PERMISSION_GRANTED, false) == true
                Log.d(TAG, "USB permission granted=$granted")
                _status.value = if (granted) "USB permission granted. Press Connect again."
                else "USB permission was denied."
                runCatching { context.unregisterReceiver(this) }
            }
        }
        val filter = android.content.IntentFilter("com.companyname.midiplayer.USB_PERMISSION")
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            context.registerReceiver(receiver, filter, android.content.Context.RECEIVER_EXPORTED)
        } else {
            @Suppress("UnspecifiedRegisterReceiverFlag")
            context.registerReceiver(receiver, filter)
        }
        usbManager.requestPermission(usbDevice, pendingIntent)
    }

    @Suppress("MissingPermission")
    private fun connectBle(bt: BluetoothDevice) {
        _status.value = "Connecting BLE to '${bt.name}'..."
        _deviceInfo.value = "Name: ${bt.name}\nAddress: ${bt.address}\nTransport: BLE MIDI"
        val timeout = Runnable {
            if (!_isConnected.value) {
                Log.d(TAG, "BLE connection timed out for '${bt.name}'")
                gatt?.close()
                gatt = null
                _status.value = "BLE connection timed out. The device may be connected to another host or not in MIDI mode."
            }
        }
        handler.postDelayed(timeout, BLE_TIMEOUT_MS)
        bleTimeout = timeout
        val callback = object : BluetoothGattCallback() {
            override fun onConnectionStateChange(g: BluetoothGatt, status: Int, newState: Int) {
                if (status != BluetoothGatt.GATT_SUCCESS) {
                    cancelBleTimeout()
                    _status.value = if (status == 133) {
                        "BLE connection failed (status 133). Disconnect the device from the PC and enable MIDI/BLE mode."
                    } else {
                        "BLE connection failed with status $status (0x${status.toString(16)})"
                    }
                    _isConnected.value = false
                    return
                }
                if (newState == BluetoothProfile.STATE_CONNECTED) {
                    g.discoverServices()
                } else if (newState == BluetoothProfile.STATE_DISCONNECTED) {
                    _status.value = "BLE device disconnected."
                    _isConnected.value = false
                }
            }

            override fun onServicesDiscovered(g: BluetoothGatt, status: Int) {
                Log.d(TAG, "services discovered status=$status count=${g.services.size}")
                if (status != BluetoothGatt.GATT_SUCCESS) {
                    _status.value = "BLE service discovery failed: $status"
                    return
                }
                g.services.forEach { srv ->
                    Log.d(TAG, "service ${srv.uuid}")
                    srv.characteristics.forEach { ch ->
                        Log.d(TAG, "  char ${ch.uuid} props=${ch.properties} descriptors=${ch.descriptors.map { it.uuid }}")
                    }
                }
                val service = g.getService(BLE_SERVICE)
                val characteristic = service?.getCharacteristic(BLE_CHARACTERISTIC)
                Log.d(TAG, "MIDI service=${service != null} characteristic=${characteristic != null}")
                if (service == null || characteristic == null) {
                    _status.value = "BLE MIDI service not found. Check the device mode."
                    return
                }
                subscribeMidi(g, characteristic)

                val battery = g.getService(BLE_BATTERY_SERVICE)?.getCharacteristic(BLE_BATTERY_LEVEL)
                if (battery != null) {
                    @Suppress("DEPRECATION")
                    g.readCharacteristic(battery)
                }
            }

            override fun onDescriptorWrite(g: BluetoothGatt, descriptor: BluetoothGattDescriptor, status: Int) {
                Log.d(TAG, "descriptor write ${descriptor.characteristic?.uuid} status=$status")
                if (status == BluetoothGatt.GATT_SUCCESS) {
                    cancelBleTimeout()
                    _status.value = "Connected: ${bt.name}"
                    _isConnected.value = true
                } else {
                    _status.value = "BLE notification subscription failed: $status"
                }
            }

            @Suppress("DEPRECATION", "OVERRIDE_DEPRECATION")
            override fun onCharacteristicChanged(
                g: BluetoothGatt,
                characteristic: BluetoothGattCharacteristic,
            ) {
                val value = characteristic.value ?: return
                handleBlePacket(characteristic.uuid, value)
            }

            @RequiresApi(Build.VERSION_CODES.TIRAMISU)
            override fun onCharacteristicChanged(
                g: BluetoothGatt,
                characteristic: BluetoothGattCharacteristic,
                value: ByteArray,
            ) {
                handleBlePacket(characteristic.uuid, value)
            }

            @Suppress("DEPRECATION", "OVERRIDE_DEPRECATION")
            override fun onCharacteristicRead(g: BluetoothGatt, characteristic: BluetoothGattCharacteristic, status: Int) {
                if (status == BluetoothGatt.GATT_SUCCESS && characteristic.uuid == BLE_BATTERY_LEVEL) {
                    val value = characteristic.value?.firstOrNull()?.toInt()?.and(0xFF)
                    if (value != null) {
                        _batteryLevel.value = value
                        _deviceInfo.value += "\nBattery: $value%"
                    }
                }
            }

            @RequiresApi(Build.VERSION_CODES.TIRAMISU)
            override fun onCharacteristicRead(
                g: BluetoothGatt,
                characteristic: BluetoothGattCharacteristic,
                value: ByteArray,
                status: Int,
            ) {
                if (status == BluetoothGatt.GATT_SUCCESS && characteristic.uuid == BLE_BATTERY_LEVEL) {
                    val level = value.firstOrNull()?.toInt()?.and(0xFF)
                    if (level != null) {
                        _batteryLevel.value = level
                        _deviceInfo.value += "\nBattery: $level%"
                    }
                }
            }

            override fun onMtuChanged(g: BluetoothGatt, mtu: Int, status: Int) {
                Log.d(TAG, "MTU=$mtu status=$status")
            }
        }
        gatt = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            bt.connectGatt(context, false, callback, BluetoothDevice.TRANSPORT_LE)
        } else {
            @Suppress("DEPRECATION")
            bt.connectGatt(context, false, callback)
        }

    }

    private fun cancelBleTimeout() {
        bleTimeout?.let { handler.removeCallbacks(it) }
        bleTimeout = null
    }

    fun disconnect() {
        cancelBleTimeout()
        port?.close()
        port = null
        device?.close()
        device = null
        gatt?.close()
        gatt = null
        _isConnected.value = false
        _batteryLevel.value = null
        _deviceInfo.value = "No MIDI device connected"
        if (_status.value != "Not connected") _status.value = "Disconnected."
    }

    private val receiver = object : MidiReceiver() {
        override fun onSend(msg: ByteArray?, offset: Int, count: Int, timestamp: Long) {
            if (msg == null) return
            Log.d(TAG, "raw bytes: ${msg.copyOfRange(offset, offset + count).joinToString(" ") { "%02X".format(it) }}")
            _packetCount.value++
            parse(msg, offset, count)
        }
    }

    private fun handleBlePacket(uuid: UUID, value: ByteArray) {
        Log.d(TAG, "BLE packet uuid=$uuid size=${value.size} ${value.joinToString(" ") { "%02X".format(it) }}")
        _packetCount.value++
        if (value.isEmpty()) return
        if (value[0].toInt() and 0x80 != 0 && value.size >= 3) {
            parse(value, 2, value.size - 2)
        } else {
            parse(value, 0, value.size)
        }
    }

    private fun parse(bytes: ByteArray, offset: Int, count: Int) {
        for (i in offset until offset + count) {
            val b = bytes[i].toInt() and 0xFF
            if (b and 0x80 != 0) {
                if (b >= 0xF0) {
                    runningStatus = 0
                    continue
                }
                runningStatus = b
                dataIndex = 0
                expectedData = if (((b shr 4) and 0x0F) == 0xC || ((b shr 4) and 0x0F) == 0xD) 1 else 2
                continue
            }
            if (runningStatus == 0) continue
            data[dataIndex++] = b.toByte()
            if (dataIndex >= expectedData) {
                val d1 = data[0].toInt() and 0xFF
                val d2 = if (expectedData > 1) data[1].toInt() and 0xFF else 0
                emit(runningStatus, d1, d2)
                dataIndex = 0
            }
        }
    }

    private fun emit(status: Int, d1: Int, d2: Int) {
        val channel = status and 0x0F
        val kind = when (status shr 4) {
            0x8 -> MidiKind.NOTE_OFF
            0x9 -> MidiKind.NOTE_ON
            0xB -> MidiKind.CONTROL_CHANGE
            0xC -> MidiKind.PROGRAM_CHANGE
            0xE -> MidiKind.PITCH_BEND
            else -> return
        }
        val message = when (kind) {
            MidiKind.PITCH_BEND -> MidiMessage(kind, channel, (d2 shl 7) or d1, 0)
            else -> MidiMessage(kind, channel, d1, d2)
        }
        Log.d(TAG, "message: ${MidiFormatter.short(message)}")
        _messages.value = (_messages.value + message).takeLast(500)
        _events.value = (_events.value + MidiFormatter.detailed(message)).takeLast(500)
        _incoming.tryEmit(message)
    }

    fun clearLog() {
        _events.value = emptyList()
        _messages.value = emptyList()
        _packetCount.value = 0
    }

    fun appendEvent(text: String, isError: Boolean = false) {
        val prefix = if (isError) "ERROR " else "INFO  "
        _events.value = (_events.value + "$prefix $text").takeLast(500)
    }

    /** Injects a synthetic message for debugging without hardware (debug builds only). */
    fun injectTestMessage(message: MidiMessage) {
        Log.d(TAG, "test message: ${MidiFormatter.short(message)}")
        _messages.value = (_messages.value + message).takeLast(500)
        _events.value = (_events.value + MidiFormatter.detailed(message)).takeLast(500)
        _incoming.tryEmit(message)
    }

    private fun deviceName(info: MidiDeviceInfo): String {
        val name = info.properties.getString(MidiDeviceInfo.PROPERTY_NAME)
        return name?.takeIf { it.isNotBlank() }
            ?: info.properties.getString(MidiDeviceInfo.PROPERTY_PRODUCT)
            ?: "MIDI device ${info.id}"
    }

    fun close() {
        disconnect()
    }

    companion object {
        private const val TAG = "MidiDebug"
        private const val BLE_TIMEOUT_MS = 20_000L
        private val BLE_SERVICE: UUID = UUID.fromString("03b80e5a-ede8-4b33-a751-6ce34ec4c700")
        private val BLE_CHARACTERISTIC: UUID = UUID.fromString("7772e5db-3868-4112-a1a9-f2669d106bf3")
        private val CCCD: UUID = UUID.fromString("00002902-0000-1000-8000-00805f9b34fb")
        private val BLE_BATTERY_SERVICE: UUID = UUID.fromString("0000180f-0000-1000-8000-00805f9b34fb")
        private val BLE_BATTERY_LEVEL: UUID = UUID.fromString("00002a19-0000-1000-8000-00805f9b34fb")
    }
}
