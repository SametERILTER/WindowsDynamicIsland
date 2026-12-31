using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Gaming.Input;

namespace WindowsDynamicIsland
{
    public enum DeviceCategory
    {
        General,
        Headphones,
        GameController,
        Bluetooth
    }

    public class BluetoothDeviceConnectedEventArgs : EventArgs
    {
        public string DeviceName { get; set; } = "";
        public DeviceCategory Category { get; set; } = DeviceCategory.Bluetooth;
    }

    /// <summary>
    /// Monitors Bluetooth Classic, Bluetooth Low Energy (BLE), and Game Controller
    /// connections (Xbox, PlayStation DualSense/DualShock, Nintendo Pro, etc.) in real time.
    /// Operates completely event-driven with 0% CPU idle footprint.
    /// </summary>
    public class BluetoothMonitor
    {
        public event EventHandler<BluetoothDeviceConnectedEventArgs>? DeviceConnected;
        public event EventHandler<string>? DeviceDisconnected;

        private DeviceWatcher? _classicWatcher;
        private DeviceWatcher? _leWatcher;
        private bool _isClassicEnumDone = false;
        private bool _isLeEnumDone = false;

        private readonly ConcurrentDictionary<string, DateTime> _lastNotifiedTimes = new();
        private readonly HashSet<string> _knownConnectedDevices = new();
        private readonly HashSet<string> _knownControllers = new();
        private bool _isGamepadsInitialized = false;

        public void Start()
        {
            Task.Run(InitializeAsync);
        }

        private async Task InitializeAsync()
        {
            try
            {
                // 1. Hook up Windows Gaming Input for Game Controllers
                InitializeGameControllers();

                // 2. Hook up all currently paired Classic Bluetooth devices
                await WatchPairedClassicDevicesAsync();

                // 3. Hook up all currently paired BLE devices
                await WatchPairedLeDevicesAsync();

                // 4. Start DeviceWatcher for real-time connection state transitions
                StartWatchers();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[BluetoothMonitor] Init error: {ex.Message}");
            }
        }

        private void InitializeGameControllers()
        {
            try
            {
                // Cache currently connected controllers at startup
                foreach (var c in RawGameController.RawGameControllers)
                {
                    _knownControllers.Add(c.NonRoamableId);
                }

                RawGameController.RawGameControllerAdded += (sender, controller) =>
                {
                    if (!_isGamepadsInitialized)
                    {
                        _knownControllers.Add(controller.NonRoamableId);
                        return;
                    }

                    string name = controller.DisplayName;
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        name = "Oyun Kolu";
                    }

                    OnDeviceConnectedDetected(name, controller.NonRoamableId, DeviceCategory.GameController);
                };

                RawGameController.RawGameControllerRemoved += (sender, controller) =>
                {
                    _knownControllers.Remove(controller.NonRoamableId);
                    DeviceDisconnected?.Invoke(this, controller.DisplayName);
                };

                Gamepad.GamepadAdded += (sender, gamepad) =>
                {
                    if (!_isGamepadsInitialized) return;
                    OnDeviceConnectedDetected("Xbox Controller", "gamepad_" + gamepad.GetHashCode(), DeviceCategory.GameController);
                };

                _isGamepadsInitialized = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[BluetoothMonitor] Gamepad init error: {ex.Message}");
            }
        }

        private async Task WatchPairedClassicDevicesAsync()
        {
            try
            {
                string selector = BluetoothDevice.GetDeviceSelectorFromPairingState(true);
                var pairedDevices = await DeviceInformation.FindAllAsync(selector);
                foreach (var info in pairedDevices)
                {
                    try
                    {
                        var bt = await BluetoothDevice.FromIdAsync(info.Id);
                        if (bt != null)
                        {
                            if (bt.ConnectionStatus == BluetoothConnectionStatus.Connected)
                            {
                                lock (_knownConnectedDevices)
                                {
                                    _knownConnectedDevices.Add(bt.DeviceId);
                                }
                            }

                            bt.ConnectionStatusChanged += (sender, _) =>
                            {
                                bool isConnected = sender.ConnectionStatus == BluetoothConnectionStatus.Connected;
                                if (isConnected)
                                {
                                    OnDeviceConnectedDetected(sender.Name, sender.DeviceId);
                                }
                                else
                                {
                                    DeviceDisconnected?.Invoke(this, sender.Name);
                                }
                            };
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[BluetoothMonitor] Paired classic watch error: {ex.Message}");
            }
        }

        private async Task WatchPairedLeDevicesAsync()
        {
            try
            {
                string leSelector = BluetoothLEDevice.GetDeviceSelectorFromPairingState(true);
                var pairedLe = await DeviceInformation.FindAllAsync(leSelector);
                foreach (var info in pairedLe)
                {
                    try
                    {
                        var le = await BluetoothLEDevice.FromIdAsync(info.Id);
                        if (le != null)
                        {
                            if (le.ConnectionStatus == BluetoothConnectionStatus.Connected)
                            {
                                lock (_knownConnectedDevices)
                                {
                                    _knownConnectedDevices.Add(le.DeviceId);
                                }
                            }

                            le.ConnectionStatusChanged += (sender, _) =>
                            {
                                bool isConnected = sender.ConnectionStatus == BluetoothConnectionStatus.Connected;
                                if (isConnected)
                                {
                                    OnDeviceConnectedDetected(sender.Name, sender.DeviceId);
                                }
                                else
                                {
                                    DeviceDisconnected?.Invoke(this, sender.Name);
                                }
                            };
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[BluetoothMonitor] Paired LE watch error: {ex.Message}");
            }
        }

        private void StartWatchers()
        {
            try
            {
                // Classic Connected Watcher
                string classicConnSelector = BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
                _classicWatcher = DeviceInformation.CreateWatcher(classicConnSelector);
                _classicWatcher.Added += async (_, info) =>
                {
                    if (!_isClassicEnumDone)
                    {
                        lock (_knownConnectedDevices)
                        {
                            _knownConnectedDevices.Add(info.Id);
                        }
                        return;
                    }

                    string name = info.Name;
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        try
                        {
                            var bt = await BluetoothDevice.FromIdAsync(info.Id);
                            name = bt?.Name ?? "";
                        }
                        catch { }
                    }

                    OnDeviceConnectedDetected(name, info.Id);
                };

                _classicWatcher.EnumerationCompleted += (_, _) => { _isClassicEnumDone = true; };
                _classicWatcher.Start();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[BluetoothMonitor] Classic watcher start error: {ex.Message}");
            }

            try
            {
                // BLE Connected Watcher
                string leConnSelector = BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
                _leWatcher = DeviceInformation.CreateWatcher(leConnSelector);
                _leWatcher.Added += async (_, info) =>
                {
                    if (!_isLeEnumDone)
                    {
                        lock (_knownConnectedDevices)
                        {
                            _knownConnectedDevices.Add(info.Id);
                        }
                        return;
                    }

                    string name = info.Name;
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        try
                        {
                            var le = await BluetoothLEDevice.FromIdAsync(info.Id);
                            name = le?.Name ?? "";
                        }
                        catch { }
                    }

                    OnDeviceConnectedDetected(name, info.Id);
                };

                _leWatcher.EnumerationCompleted += (_, _) => { _isLeEnumDone = true; };
                _leWatcher.Start();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[BluetoothMonitor] LE watcher start error: {ex.Message}");
            }
        }

        private void OnDeviceConnectedDetected(string? rawName, string deviceId, DeviceCategory? explicitCategory = null)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return;

            string name = rawName.Trim();
            if (name.StartsWith("{") && name.EndsWith("}")) return;
            if (name.Length < 2) return;

            // Debounce: prevent duplicate notification if both watcher and ConnectionStatusChanged fire
            DateTime now = DateTime.UtcNow;
            if (_lastNotifiedTimes.TryGetValue(deviceId, out var lastTime))
            {
                if ((now - lastTime).TotalSeconds < 3.5) return;
            }
            _lastNotifiedTimes[deviceId] = now;

            DeviceCategory cat = explicitCategory ?? ResolveCategory(name);
            DeviceConnected?.Invoke(this, new BluetoothDeviceConnectedEventArgs
            {
                DeviceName = name,
                Category = cat
            });
        }

        public static DeviceCategory ResolveCategory(string name)
        {
            if (IsGameController(name)) return DeviceCategory.GameController;
            if (IsAudioDevice(name)) return DeviceCategory.Headphones;
            return DeviceCategory.Bluetooth;
        }

        public static bool IsGameController(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("controller") || n.Contains("gamepad") || n.Contains("oyun kolu") ||
                   n.Contains("dualsense") || n.Contains("dualshock") || n.Contains("xbox") ||
                   n.Contains("pro controller") || n.Contains("joy-con") || n.Contains("8bitdo") ||
                   n.Contains("wireless controller") || n.Contains("joystick") || n.Contains("kolu");
        }

        public static bool IsAudioDevice(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("airpod") || n.Contains("headphone") || n.Contains("headset") ||
                   n.Contains("kulaklık") || n.Contains("buds") || n.Contains("earbuds") ||
                   n.Contains("wh-") || n.Contains("wf-") || n.Contains("bose") ||
                   n.Contains("jbl") || n.Contains("sennheiser") || n.Contains("beats") ||
                   n.Contains("speaker") || n.Contains("hoparlör") || n.Contains("soundcore") ||
                   n.Contains("freebuds") || n.Contains("soundlink") || n.Contains("earphones");
        }
    }
}
