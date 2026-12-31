using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace WindowsDynamicIsland
{
    public class SystemMetrics
    {
        public int CpuPercent { get; set; }
        public int RamPercent { get; set; }
        public double RamUsedGb { get; set; }
        public double RamTotalGb { get; set; }
        public int DiskPercent { get; set; }
        public double DiskFreeGb { get; set; }
        public double DiskTotalGb { get; set; }
    }

    public static class SystemInfoManager
    {
        private static ulong _prevIdleTime;
        private static ulong _prevKernelTime;
        private static ulong _prevUserTime;
        private static bool _firstSample = true;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        private static ulong ToUlong(FILETIME ft)
        {
            return ((ulong)(uint)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;
        }

        public static SystemMetrics GetMetrics()
        {
            var m = new SystemMetrics();

            // 1. CPU Usage via GetSystemTimes (Zero overhead, instant)
            if (GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
            {
                ulong idle = ToUlong(idleFt);
                ulong kernel = ToUlong(kernelFt);
                ulong user = ToUlong(userFt);

                if (_firstSample)
                {
                    _prevIdleTime = idle;
                    _prevKernelTime = kernel;
                    _prevUserTime = user;
                    _firstSample = false;
                    m.CpuPercent = 8;
                }
                else
                {
                    ulong usrDelta = user - _prevUserTime;
                    ulong kerDelta = kernel - _prevKernelTime;
                    ulong idleDelta = idle - _prevIdleTime;
                    ulong totalSys = usrDelta + kerDelta;

                    if (totalSys > 0)
                    {
                        double cpu = (1.0 - (double)idleDelta / totalSys) * 100.0;
                        m.CpuPercent = Math.Clamp((int)Math.Round(cpu), 0, 100);
                    }

                    _prevIdleTime = idle;
                    _prevKernelTime = kernel;
                    _prevUserTime = user;
                }
            }

            // 2. RAM Usage via GlobalMemoryStatusEx (Instant)
            var mem = new MEMORYSTATUSEX();
            if (GlobalMemoryStatusEx(mem))
            {
                m.RamPercent = (int)mem.dwMemoryLoad;
                double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                double availGb = mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
                m.RamTotalGb = Math.Round(totalGb, 1);
                m.RamUsedGb = Math.Round(totalGb - availGb, 1);
            }

            // 3. Disk Usage (C: Drive)
            try
            {
                var drive = new DriveInfo("C");
                if (drive.IsReady)
                {
                    double totalGb = drive.TotalSize / (1024.0 * 1024.0 * 1024.0);
                    double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    double usedGb = totalGb - freeGb;
                    m.DiskTotalGb = Math.Round(totalGb, 0);
                    m.DiskFreeGb = Math.Round(freeGb, 0);
                    m.DiskPercent = (int)Math.Round((usedGb / totalGb) * 100.0);
                }
            }
            catch { }

            return m;
        }
    }
}

