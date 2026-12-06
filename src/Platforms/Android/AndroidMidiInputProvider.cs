using System.Runtime.Versioning;
using Android.App;
using Android.Bluetooth;
using Android.Content;
using Android.Hardware.Usb;
using Android.Media.Midi;
using Android.OS;
using Microsoft.Extensions.Logging;
using MidiPlayer.Services;

namespace MidiPlayer.Platforms.Android;

[SupportedOSPlatform("android23.0")]
public sealed class AndroidMidiInputProvider : IMidiInputProvider
{
    private const string ActionUsbPermission = "com.companyname.midiplayer.USB_PERMISSION";
    private const int BleConnectTimeoutMs = 30000;
    private static readonly Java.Util.UUID BleMidiServiceUuid = Java.Util.UUID.FromString("03b80e5a-ede8-4b33-a751-6ce34ec4c700")!;
    private static readonly Java.Util.UUID BleMidiCharacteristicUuid = Java.Util.UUID.FromString("7772e5db-3868-4112-a1a9-f2669d106bf3")!;
    private static readonly Java.Util.UUID ClientCharacteristicConfigUuid = Java.Util.UUID.FromString("00002902-0000-1000-8000-00805f9b34fb")!;

    private readonly ILogger<AndroidMidiInputProvider> _logger;
    private readonly MidiManager? _manager;
    private readonly OpenListener _openListener;
    private readonly PortReceiver _portReceiver;
    private readonly DeviceCallback _deviceCallback;
    private readonly BleGattCallback _bleCallback;
    private UsbPermissionReceiver? _usbReceiver;
    private TaskCompletionSource? _usbPermissionCompletion;
    private MidiDeviceInfo? _pendingDevice;
    private MidiDevice? _device;
    private MidiOutputPort? _port;
    private BluetoothGatt? _bleGatt;
    private TaskCompletionSource? _bleConnectCompletion;
    private byte _runningStatus;
    private int _expectedDataBytes;
    private int _dataIndex;
    private readonly byte[] _dataBuffer = new byte[2];

    public AndroidMidiInputProvider(ILogger<AndroidMidiInputProvider> logger)
    {
        _logger = logger;
        _manager = (MidiManager?)global::Android.App.Application.Context.GetSystemService(Context.MidiService);
        _openListener = new OpenListener(this);
        _portReceiver = new PortReceiver(this);
        _deviceCallback = new DeviceCallback(this);
        _bleCallback = new BleGattCallback(this);
        _manager?.RegisterDeviceCallback(_deviceCallback, null);
    }

    public event EventHandler<MidiMessage>? MessageReceived;

    public event EventHandler? DeviceListChanged;

    public event EventHandler<string>? ErrorOccurred;

    public bool IsConnected =>
        (_device is not null && _port is not null) ||
        (_bleGatt is not null && _bleConnectCompletion is null);

    public IReadOnlyList<string> GetDeviceNames()
    {
        var names = new List<string>();

        try
        {
            names.AddRange(_manager?.GetDevices()?.Select(GetDeviceName).OfType<string>() ?? []);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enumerate MIDI devices");
        }

        try
        {
            var adapter = BluetoothAdapter.DefaultAdapter;
            if (adapter?.IsEnabled == true)
            {
                var bonded = adapter.BondedDevices ?? [];

                names.AddRange(bonded
                    .Where(d => d.Type is BluetoothDeviceType.Le or BluetoothDeviceType.Dual or BluetoothDeviceType.Unknown)
                    .Select(d => d.Name)
                    .OfType<string>()
                    .Where(n => !string.IsNullOrWhiteSpace(n)));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enumerate BLE devices");
        }

        return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task ConnectAsync(string deviceName)
    {
        Disconnect();

        var bleDevice = FindBondedBleDevice(deviceName);
        if (bleDevice is not null)
        {
            await ConnectBleAsync(bleDevice);
            return;
        }

        var manager = _manager ?? throw new InvalidOperationException("MIDI service is not available on this device.");
        var info = manager.GetDevices()?.FirstOrDefault(d => string.Equals(GetDeviceName(d), deviceName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"MIDI device '{deviceName}' was not found.");

        await WaitForUsbPermissionAsync(info);
        _pendingDevice = info;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _openListener.Completion = completion;
        manager.OpenDevice(info, _openListener, null);
        await completion.Task;
    }

    private static BluetoothDevice? FindBondedBleDevice(string deviceName)
    {
        var adapter = BluetoothAdapter.DefaultAdapter;
        return adapter?.BondedDevices?.FirstOrDefault(d =>
            d.Type is BluetoothDeviceType.Le or BluetoothDeviceType.Dual or BluetoothDeviceType.Unknown &&
            string.Equals(d.Name, deviceName, StringComparison.OrdinalIgnoreCase));
    }

    private async Task ConnectBleAsync(BluetoothDevice device)
    {
        global::Android.Util.Log.Info("BleMidi", $"connecting BLE MIDI to '{device.Name}'");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _bleConnectCompletion = completion;
        _bleGatt = device.ConnectGatt(global::Android.App.Application.Context, false, _bleCallback, BluetoothTransports.Le);

        var completed = await Task.WhenAny(completion.Task, Task.Delay(BleConnectTimeoutMs)) == completion.Task;
        if (!completed || completion.Task.IsFaulted)
        {
            _bleGatt?.Close();
            _bleGatt = null;
            _bleConnectCompletion = null;
            const string message = "BLE MIDI connection timed out. Check that the device is on, in MIDI/DAW mode and not connected to another host.";
            ErrorOccurred?.Invoke(this, message);
            throw new InvalidOperationException(message);
        }

        _logger.LogInformation("Connected to BLE MIDI device '{Name}'", device.Name);
    }

    private void OnBleReady()
    {
        var completion = _bleConnectCompletion;
        _bleConnectCompletion = null;
        completion?.TrySetResult();
    }

    private void OnBleFailed(Exception ex)
    {
        var completion = _bleConnectCompletion;
        _bleConnectCompletion = null;
        ErrorOccurred?.Invoke(this, ex.Message);
        completion?.TrySetException(ex);
    }

    private void OnBleDisconnected()
    {
        var completion = _bleConnectCompletion;
        _bleConnectCompletion = null;
        ErrorOccurred?.Invoke(this, "BLE MIDI device disconnected.");
        completion?.TrySetException(new InvalidOperationException("BLE device disconnected."));
        if (_bleGatt is not null)
        {
            _bleGatt.Close();
            _bleGatt = null;
        }

        DeviceListChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnBleMidiData(byte[] data, int offset, int count)
    {
        if (count < 2)
            return;

        OnPortData(data, offset + 2, count - 2);
    }

    private Task WaitForUsbPermissionAsync(MidiDeviceInfo info)
    {
        if (info.Type != MidiDeviceType.Usb)
            return Task.CompletedTask;

        var context = global::Android.App.Application.Context;
        var usbManager = (UsbManager?)context.GetSystemService(Context.UsbService);
        var usbDevice = info.Properties?.GetParcelable(MidiDeviceInfo.PropertyUsbDevice) as UsbDevice;
        if (usbManager is null || usbDevice is null || usbManager.HasPermission(usbDevice))
            return Task.CompletedTask;

        _usbReceiver ??= new UsbPermissionReceiver(this);
        context.RegisterReceiver(_usbReceiver, new IntentFilter(ActionUsbPermission));
        var pendingIntent = PendingIntent.GetBroadcast(context, 0, new Intent(ActionUsbPermission),
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _usbPermissionCompletion = completion;
        usbManager.RequestPermission(usbDevice, pendingIntent);
        return completion.Task;
    }

    private void OnUsbPermissionResult(bool granted)
    {
        var completion = _usbPermissionCompletion;
        _usbPermissionCompletion = null;
        if (granted)
        {
            completion?.TrySetResult();
        }
        else
        {
            ErrorOccurred?.Invoke(this, "USB permission was denied.");
            completion?.TrySetException(new UnauthorizedAccessException("USB permission was denied."));
        }
    }

    public void Disconnect()
    {
        _openListener.Completion = null;

        try
        {
            _port?.Close();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to close MIDI output port");
        }

        try
        {
            _device?.Close();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to close MIDI device");
        }

        _port = null;
        _device = null;

        if (_bleGatt is not null)
        {
            try
            {
                _bleGatt.Close();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Failed to close BLE GATT connection");
            }

            _bleGatt = null;
        }

        _bleConnectCompletion = null;
        _logger.LogInformation("Disconnected from MIDI input device");
    }

    public void Dispose()
    {
        if (_manager is not null)
            _manager.UnregisterDeviceCallback(_deviceCallback);

        if (_usbReceiver is not null)
        {
            try
            {
                global::Android.App.Application.Context.UnregisterReceiver(_usbReceiver);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Failed to unregister USB permission receiver");
            }

            _usbReceiver = null;
        }

        Disconnect();
    }

    private void OnDeviceOpened(MidiDevice? device)
    {
        var completion = _openListener.Completion;
        _openListener.Completion = null;
        _pendingDevice = null;

        if (device is null)
        {
            _logger.LogError("Failed to open MIDI device");
            ErrorOccurred?.Invoke(this, "Failed to open MIDI device. Check Bluetooth pairing and permissions.");
            completion?.TrySetException(new InvalidOperationException("Failed to open MIDI device. Check Bluetooth pairing and permissions."));
            return;
        }

        try
        {
            if ((device.Info?.OutputPortCount ?? 0) < 1)
            {
                device.Close();
                throw new InvalidOperationException("MIDI device has no output ports.");
            }

            var port = device.OpenOutputPort(0)!;
            port.Connect(_portReceiver);
            _device = device;
            _port = port;
            _logger.LogInformation("Connected to MIDI device '{Name}'", GetDeviceName(device.Info!));
            completion?.TrySetResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open MIDI output port");
            ErrorOccurred?.Invoke(this, ex.Message);
            completion?.TrySetException(ex);
        }
    }

    private void OnPortData(byte[] data, int offset, int count)
    {
        for (var i = offset; i < offset + count; i++)
        {
            var b = data[i];
            if ((b & 0x80) != 0)
            {
                if (b >= 0xF0)
                {
                    _runningStatus = 0;
                    continue;
                }

                _runningStatus = b;
                _dataIndex = 0;
                _expectedDataBytes = ((b >> 4) & 0x0F) is 0xC or 0xD ? 1 : 2;
                continue;
            }

            if (_runningStatus == 0)
                continue;

            _dataBuffer[_dataIndex++] = b;
            if (_dataIndex >= _expectedDataBytes)
            {
                EmitMessage(_runningStatus, _dataBuffer[0], _expectedDataBytes > 1 ? _dataBuffer[1] : (byte)0);
                _dataIndex = 0;
            }
        }
    }

    private void EmitMessage(byte status, byte data1, byte data2)
    {
        var channel = status & 0x0F;
        MidiMessage? message = (status >> 4) switch
        {
            0x8 => new MidiMessage(MidiMessageKind.NoteOff, channel, data1, data2),
            0x9 => new MidiMessage(MidiMessageKind.NoteOn, channel, data1, data2),
            0xB => new MidiMessage(MidiMessageKind.ControlChange, channel, data1, data2),
            0xC => new MidiMessage(MidiMessageKind.ProgramChange, channel, data1, 0),
            0xE => new MidiMessage(MidiMessageKind.PitchBend, channel, (data2 << 7) | data1, 0),
            _ => null,
        };

        if (message is not null)
            MessageReceived?.Invoke(this, message);
    }

    private void OnDeviceAdded(MidiDeviceInfo info) =>
        DeviceListChanged?.Invoke(this, EventArgs.Empty);

    private void OnDeviceRemoved(MidiDeviceInfo info)
    {
        if (_pendingDevice?.Id == info.Id)
            _pendingDevice = null;
        if (_device?.Info?.Id == info.Id)
            Disconnect();
        DeviceListChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string GetDeviceName(MidiDeviceInfo info)
    {
        var properties = info.Properties;
        var name = properties?.GetString(MidiDeviceInfo.PropertyName) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
            name = $"{properties?.GetString(MidiDeviceInfo.PropertyManufacturer)} {properties?.GetString(MidiDeviceInfo.PropertyProduct)}".Trim();
        return string.IsNullOrWhiteSpace(name) ? $"MIDI device {info.Id}" : name;
    }

    private sealed class OpenListener : Java.Lang.Object, MidiManager.IOnDeviceOpenedListener
    {
        private readonly AndroidMidiInputProvider _owner;

        public OpenListener(AndroidMidiInputProvider owner) => _owner = owner;

        public TaskCompletionSource? Completion { get; set; }

        public void OnDeviceOpened(MidiDevice? device) => _owner.OnDeviceOpened(device);
    }

    private sealed class PortReceiver : MidiReceiver
    {
        private readonly AndroidMidiInputProvider _owner;

        public PortReceiver(AndroidMidiInputProvider owner) => _owner = owner;

        public override void OnSend(byte[]? data, int offset, int count, long timestamp)
        {
            if (data is not null)
                _owner.OnPortData(data, offset, count);
        }
    }

    private sealed class DeviceCallback : MidiManager.DeviceCallback
    {
        private readonly AndroidMidiInputProvider _owner;

        public DeviceCallback(AndroidMidiInputProvider owner) => _owner = owner;

        public override void OnDeviceAdded(MidiDeviceInfo? info)
        {
            if (info is not null)
                _owner.OnDeviceAdded(info);
        }

        public override void OnDeviceRemoved(MidiDeviceInfo? info)
        {
            if (info is not null)
                _owner.OnDeviceRemoved(info);
        }
    }

    private sealed class BleGattCallback : BluetoothGattCallback
    {
        private readonly AndroidMidiInputProvider _owner;

        public BleGattCallback(AndroidMidiInputProvider owner) => _owner = owner;

        public override void OnConnectionStateChange(BluetoothGatt? gatt, GattStatus status, ProfileState newState)
        {
            if (gatt is null)
                return;

            if (newState == ProfileState.Connected)
            {
                gatt.DiscoverServices();
            }
            else if (newState == ProfileState.Disconnected)
            {
                if (status == GattStatus.Success)
                    _owner.OnBleDisconnected();
                else
                    _owner.OnBleFailed(new InvalidOperationException(
                        $"BLE connection failed with status {status} (0x{(int)status:X2})."));
            }
        }

        public override void OnServicesDiscovered(BluetoothGatt? gatt, GattStatus status)
        {
            if (gatt is null)
                return;

            if (status != GattStatus.Success)
            {
                _owner.OnBleFailed(new InvalidOperationException($"GATT service discovery failed: {status}"));
                return;
            }

            var midiService = gatt.GetService(BleMidiServiceUuid);
            var characteristic = midiService?.GetCharacteristic(BleMidiCharacteristicUuid);
            if (midiService is null || characteristic is null)
            {
                _owner.OnBleFailed(new InvalidOperationException("BLE MIDI service not found on the device. Check that the device is in DAW or User mode (Shift + Left/Right)."));
                return;
            }

            gatt.SetCharacteristicNotification(characteristic, true);
            var cccd = characteristic.GetDescriptor(ClientCharacteristicConfigUuid);
            if (cccd is not null)
            {
                cccd.SetValue(BluetoothGattDescriptor.EnableNotificationValue?.ToArray() ?? []);
                gatt.WriteDescriptor(cccd);
            }
            else
            {
                _owner.OnBleReady();
            }
        }

        public override void OnDescriptorWrite(BluetoothGatt? gatt, BluetoothGattDescriptor? descriptor, GattStatus status)
        {
            if (status == GattStatus.Success)
                _owner.OnBleReady();
            else
                _owner.OnBleFailed(new InvalidOperationException($"Failed to subscribe to BLE MIDI notifications: {status}"));
        }

#pragma warning disable CS0672
        public override void OnCharacteristicChanged(BluetoothGatt? gatt, BluetoothGattCharacteristic? characteristic)
        {
            var value = characteristic?.GetValue();
            if (value is not null)
                _owner.OnBleMidiData(value, 0, value.Length);
        }
#pragma warning restore CS0672
    }

    private sealed class UsbPermissionReceiver : BroadcastReceiver
    {
        private readonly AndroidMidiInputProvider _owner;

        public UsbPermissionReceiver(AndroidMidiInputProvider owner) => _owner = owner;

        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent?.Action != ActionUsbPermission)
                return;

            var granted = intent.GetBooleanExtra(UsbManager.ExtraPermissionGranted, false);
            _owner.OnUsbPermissionResult(granted);
        }
    }
}