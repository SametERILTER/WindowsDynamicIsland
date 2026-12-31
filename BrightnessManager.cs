using System;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace WindowsDynamicIsland
{
    public class BrightnessManager
    {
        public event EventHandler<int>? BrightnessChanged;

        public int CurrentBrightness { get; private set; } = 80;

        private bool _isSetting;
        private int _pendingBrightness = -1;

        public void Initialize()
        {
            Task.Run(() =>
            {
                try
                {
                    int b = QueryBrightnessWmi();
                    if (b >= 0)
                    {
                        CurrentBrightness = b;
                    }
                    else
                    {
                        int dx = QueryBrightnessDxva();
                        if (dx >= 0) CurrentBrightness = dx;
                    }
                }
                catch { }

                BrightnessChanged?.Invoke(this, CurrentBrightness);
            });
        }

        public void SetBrightness(float normalized)
        {
            int percent = (int)Math.Round(Math.Clamp(normalized, 0f, 1f) * 100);
            CurrentBrightness = percent;
            BrightnessChanged?.Invoke(this, percent);

            _pendingBrightness = percent;
            if (_isSetting) return;

            _isSetting = true;
            Task.Run(() =>
            {
                while (_pendingBrightness >= 0)
                {
                    int target = _pendingBrightness;
                    _pendingBrightness = -1;
                    ApplyBrightness(target);
                }
                _isSetting = false;
            });
        }

        private void ApplyBrightness(int percent)
        {
            try
            {
                // Try WMI first (standard on laptops/built-in)
                bool ok = SetBrightnessWmi(percent);
                if (!ok)
                {
                    // Try DXVA2 (external desktop monitors via DDC/CI)
                    SetBrightnessDxva(percent);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ApplyBrightness error: {ex.Message}");
            }
        }

        private static int QueryBrightnessWmi()
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
                foreach (ManagementObject obj in searcher.Get())
                {
                    return Convert.ToInt32(obj["CurrentBrightness"]);
                }
            }
            catch { }
            return -1;
        }

        private static bool SetBrightnessWmi(int percent)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods");
                bool applied = false;
                foreach (ManagementObject obj in searcher.Get())
                {
                    obj.InvokeMethod("WmiSetBrightness", new object[] { 1, (byte)percent });
                    applied = true;
                }
                return applied;
            }
            catch { return false; }
        }

        #region DXVA2 Win32 Fallback
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, [In] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

        private static int QueryBrightnessDxva()
        {
            try
            {
                IntPtr hMon = MonitorFromWindow(IntPtr.Zero, 1); // MONITOR_DEFAULTTOPRIMARY = 1
                if (hMon == IntPtr.Zero) return -1;

                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out uint count) || count == 0) return -1;
                var monitors = new PHYSICAL_MONITOR[count];
                if (!GetPhysicalMonitorsFromHMONITOR(hMon, count, monitors)) return -1;

                try
                {
                    if (GetMonitorBrightness(monitors[0].hPhysicalMonitor, out uint min, out uint cur, out uint max) && max > min)
                    {
                        return (int)Math.Round(((double)(cur - min) / (max - min)) * 100);
                    }
                }
                finally
                {
                    DestroyPhysicalMonitors(count, monitors);
                }
            }
            catch { }
            return -1;
        }

        private static bool SetBrightnessDxva(int percent)
        {
            try
            {
                IntPtr hMon = MonitorFromWindow(IntPtr.Zero, 1);
                if (hMon == IntPtr.Zero) return false;

                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out uint count) || count == 0) return false;
                var monitors = new PHYSICAL_MONITOR[count];
                if (!GetPhysicalMonitorsFromHMONITOR(hMon, count, monitors)) return false;

                bool success = false;
                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (GetMonitorBrightness(monitors[i].hPhysicalMonitor, out uint min, out uint cur, out uint max))
                        {
                            uint val = min + (uint)Math.Round((max - min) * (percent / 100.0));
                            if (SetMonitorBrightness(monitors[i].hPhysicalMonitor, val))
                            {
                                success = true;
                            }
                        }
                    }
                }
                finally
                {
                    DestroyPhysicalMonitors(count, monitors);
                }
                return success;
            }
            catch { return false; }
        }
        #endregion
    }
}
