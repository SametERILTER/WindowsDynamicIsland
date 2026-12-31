using System;
using System.Diagnostics;
using System.Windows.Threading;
using Microsoft.Win32;

namespace WindowsDynamicIsland
{
    public class PrivacyChangedEventArgs : EventArgs
    {
        public bool IsMicrophoneActive { get; }
        public bool IsCameraActive { get; }

        public PrivacyChangedEventArgs(bool isMicActive, bool isCamActive)
        {
            IsMicrophoneActive = isMicActive;
            IsCameraActive = isCamActive;
        }
    }

    public class PrivacyMonitor
    {
        private DispatcherTimer? _timer;
        private bool _lastMicActive = false;
        private bool _lastCamActive = false;

        public bool IsMicrophoneActive => _lastMicActive;
        public bool IsCameraActive => _lastCamActive;

        public event EventHandler<PrivacyChangedEventArgs>? PrivacyStatusChanged;

        public void Start()
        {
            if (_timer != null) return;

            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1.5)
            };
            _timer.Tick += (s, e) => CheckPrivacyStatus();
            _timer.Start();

            // Run initial check
            CheckPrivacyStatus();
        }

        public void Stop()
        {
            _timer?.Stop();
            _timer = null;
        }

        public void CheckPrivacyStatus()
        {
            try
            {
                bool micActive = IsCapabilityInUse("microphone");
                bool camActive = IsCapabilityInUse("webcam");

                if (micActive != _lastMicActive || camActive != _lastCamActive)
                {
                    _lastMicActive = micActive;
                    _lastCamActive = camActive;
                    PrivacyStatusChanged?.Invoke(this, new PrivacyChangedEventArgs(micActive, camActive));
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Privacy check error: {ex.Message}");
            }
        }

        private static bool IsCapabilityInUse(string capabilityName)
        {
            // Check CurrentUser and LocalMachine
            if (CheckRegistryRoot(Registry.CurrentUser, $@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\{capabilityName}"))
                return true;

            if (CheckRegistryRoot(Registry.LocalMachine, $@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\{capabilityName}"))
                return true;

            return false;
        }

        private static bool CheckRegistryRoot(RegistryKey rootKey, string subPath)
        {
            try
            {
                using var capKey = rootKey.OpenSubKey(subPath);
                if (capKey == null) return false;

                // Check packaged apps under this key
                if (CheckSubKeys(capKey)) return true;

                // Check desktop (NonPackaged) apps
                using var nonPackagedKey = capKey.OpenSubKey("NonPackaged");
                if (nonPackagedKey != null && CheckSubKeys(nonPackagedKey)) return true;
            }
            catch
            {
                // Registry read access restriction or missing key
            }

            return false;
        }

        private static bool CheckSubKeys(RegistryKey parentKey)
        {
            foreach (var subName in parentKey.GetSubKeyNames())
            {
                if (subName.Equals("NonPackaged", StringComparison.OrdinalIgnoreCase)) continue;

                try
                {
                    using var subKey = parentKey.OpenSubKey(subName);
                    if (subKey == null) continue;

                    var startObj = subKey.GetValue("LastUsedTimeStart");
                    var stopObj = subKey.GetValue("LastUsedTimeStop");

                    if (startObj != null)
                    {
                        long start = Convert.ToInt64(startObj);
                        long stop = stopObj != null ? Convert.ToInt64(stopObj) : 0;

                        // When in active use, stop is 0 or start is strictly greater than stop
                        if (start > 0 && (stop == 0 || start > stop))
                        {
                            return true;
                        }
                    }
                }
                catch
                {
                    // Ignore single key error
                }
            }

            return false;
        }
    }
}

