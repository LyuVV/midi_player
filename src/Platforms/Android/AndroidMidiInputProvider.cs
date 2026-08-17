using System.Runtime.Versioning;
using Android.App;
using Android.Content;
using Android.Hardware.Usb;
using Android.Media.Midi;
using Microsoft.Extensions.Logging;
using MidiPlayer.Services;

namespace MidiPlayer.Platforms.Android;

[SupportedOSPlatform("android23.0")]
public sealed class AndroidMidiInputProvider : IMidiInputProvider
{
    private const string ActionUsbPermission = "com.companyname.midiplayer.USB_PERMISSION";
    private readonly ILogger<AndroidMidiInputProvider> _logger;
    private readonly MidiManager? _manager;
    private readonly OpenListener _openListener;
    private readonly PortReceiver _portReceiver;
    private readonly DeviceCallback _deviceCallback;
    private UsbPermissionReceiver? _usbReceiver;
    private TaskCompletionSource? _usbPermissionCompletion;
    private MidiDeviceInfo? _pendingDevice;
    private MidiDevice? _device;
    private MidiOutputPort? _port;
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
        _manager?.RegisterDeviceCallback(_deviceCallback, null);
    }

    public event EventHandler<MidiMessage>? MessageReceived;

    public event EventHandler? DeviceListChanged;

    public event EventHandler<string>? ErrorOccurred;

    public bool IsConnected => _device is not null && _port is not null;

    public IReadOnlyList<string> GetDeviceNames()
    {
        try
        {
            var names = _manager?.GetDevices()?.Select(GetDeviceName).ToList() ?? [];
            return names;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enumerate MIDI devices");
            return [];
        }
    }

    public async Task ConnectAsync(string deviceName)
    {
        Disconnect();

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

    private Task WaitForUsbPermissionAsync(MidiDeviceInfo info)
    {
        if (info.Type != MidiDeviceType.Usb)
            return Task.CompletedTask;

        var context = global::Android.App.Application.Context;
        var usbManager = (UsbManager?)context.GetSystemService(Context.UsbService);
        var usbDevice = info.Properties.GetParcelable(MidiDeviceInfo.PropertyUsbDevice) as UsbDevice;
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
            completion?.TrySetResult();
        else
            completion?.TrySetException(new UnauthorizedAccessException("USB permission was denied."));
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
            completion?.TrySetException(new InvalidOperationException("Failed to open MIDI device. Check Bluetooth pairing and permissions."));
            return;
        }

        try
        {
            if (device.Info.OutputPortCount < 1)
            {
                device.Close();
                throw new InvalidOperationException("MIDI device has no output ports.");
            }

            var port = device.OpenOutputPort(0);
            port.Connect(_portReceiver);
            _device = device;
            _port = port;
            _logger.LogInformation("Connected to MIDI device '{Name}'", GetDeviceName(device.Info));
            completion?.TrySetResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open MIDI output port");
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
        if (_device?.Info.Id == info.Id)
            Disconnect();
        DeviceListChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string GetDeviceName(MidiDeviceInfo info)
    {
        var properties = info.Properties;
        var name = properties.GetString(MidiDeviceInfo.PropertyName);
        if (string.IsNullOrWhiteSpace(name))
            name = $"{properties.GetString(MidiDeviceInfo.PropertyManufacturer)} {properties.GetString(MidiDeviceInfo.PropertyProduct)}".Trim();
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

        public override void OnDeviceAdded(MidiDeviceInfo info) => _owner.OnDeviceAdded(info);

        public override void OnDeviceRemoved(MidiDeviceInfo info) => _owner.OnDeviceRemoved(info);

        public override void OnDeviceStatusChanged(MidiDeviceStatus status)
        {
        }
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