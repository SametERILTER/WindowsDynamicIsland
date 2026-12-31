using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;

namespace WindowsDynamicIsland
{
    public class VolumeChangedEventArgs : EventArgs
    {
        public float Volume { get; }
        public bool IsMuted { get; }
        public int VolumePercent => (int)Math.Round(Volume * 100);

        public VolumeChangedEventArgs(float volume, bool isMuted)
        {
            Volume = Math.Clamp(volume, 0f, 1f);
            IsMuted = isMuted;
        }
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumerator { }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr ppDevices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient pClient);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient pClient);
    }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        [PreserveSig] int OpenPropertyStore(int stgmAccess, out IntPtr ppProperties);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        [PreserveSig] int GetState(out int pdwState);
    }

    [Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, int dwNewState);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string pwstrDefaultDeviceId);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, IntPtr key);
    }

    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
        [PreserveSig] int GetChannelCount(out int pnChannelCount);
        [PreserveSig] int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig] int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        [PreserveSig] int GetMasterVolumeLevel(out float pfLevelDB);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float pfLevel);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    [Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(IntPtr pNotify);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AUDIO_VOLUME_NOTIFICATION_DATA
    {
        public Guid guidEventContext;
        [MarshalAs(UnmanagedType.Bool)]
        public bool bMuted;
        public float fMasterVolume;
        public uint nChannels;
    }

    public class VolumeManager : IAudioEndpointVolumeCallback, IMMNotificationClient, IDisposable
    {
        public event EventHandler<VolumeChangedEventArgs>? VolumeChanged;
        public event EventHandler<string>? AudioDeviceConnected;

        private IMMDeviceEnumerator? _enumerator;
        private IAudioEndpointVolume? _endpointVolume;
        private bool _isInitialized;
        private string? _lastDeviceId;

        public float CurrentVolume { get; private set; } = 0.5f;
        public bool IsMuted { get; private set; }
        public string CurrentDeviceName { get; private set; } = "Audio Device";

        public void Initialize()
        {
            if (_isInitialized) return;

            try
            {
                _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                _enumerator.RegisterEndpointNotificationCallback(this);

                BindDefaultEndpoint(false);
                _isInitialized = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"VolumeManager Init failed: {ex.Message}");
            }
        }

        private void BindDefaultEndpoint(bool notifyChange)
        {
            if (_enumerator == null) return;

            try
            {
                if (_endpointVolume != null)
                {
                    try { _endpointVolume.UnregisterControlChangeNotify(this); } catch { }
                    Marshal.ReleaseComObject(_endpointVolume);
                    _endpointVolume = null;
                }

                int hr = _enumerator.GetDefaultAudioEndpoint(0, 1, out IMMDevice dev); // eRender = 0, eMultimedia = 1
                if (hr == 0 && dev != null)
                {
                    dev.GetId(out string newDevId);
                    bool isNewDevice = notifyChange && !string.IsNullOrEmpty(newDevId) && newDevId != _lastDeviceId;
                    _lastDeviceId = newDevId;

                    Guid iid = typeof(IAudioEndpointVolume).GUID;
                    hr = dev.Activate(ref iid, 1, IntPtr.Zero, out object epvObj); // CLSCTX_INPROC_SERVER = 1

                    if (hr == 0 && epvObj is IAudioEndpointVolume epv)
                    {
                        _endpointVolume = epv;
                        _endpointVolume.RegisterControlChangeNotify(this);

                        _endpointVolume.GetMasterVolumeLevelScalar(out float vol);
                        _endpointVolume.GetMute(out bool mute);

                        CurrentVolume = Math.Clamp(vol, 0f, 1f);
                        IsMuted = mute;
                    }

                    _ = ResolveDeviceNameAsync(newDevId, isNewDevice);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"BindDefaultEndpoint error: {ex.Message}");
            }
        }

        private async Task ResolveDeviceNameAsync(string deviceId, bool notify)
        {
            try
            {
                var devInfo = await DeviceInformation.CreateFromIdAsync(deviceId);
                string name = devInfo?.Name ?? "Audio Device";
                CurrentDeviceName = name;

                if (notify && !string.IsNullOrWhiteSpace(name))
                {
                    AudioDeviceConnected?.Invoke(this, name);
                }
            }
            catch
            {
                CurrentDeviceName = "Audio Device";
            }
        }

        public void SetMasterVolume(float level)
        {
            try
            {
                level = Math.Clamp(level, 0f, 1f);
                Guid empty = Guid.Empty;
                _endpointVolume?.SetMasterVolumeLevelScalar(level, ref empty);
                CurrentVolume = level;
            }
            catch { }
        }

        public void ToggleMute()
        {
            try
            {
                Guid empty = Guid.Empty;
                bool newMute = !IsMuted;
                _endpointVolume?.SetMute(newMute, ref empty);
                IsMuted = newMute;
            }
            catch { }
        }

        public int OnNotify(IntPtr pNotify)
        {
            try
            {
                var data = Marshal.PtrToStructure<AUDIO_VOLUME_NOTIFICATION_DATA>(pNotify);
                CurrentVolume = Math.Clamp(data.fMasterVolume, 0f, 1f);
                IsMuted = data.bMuted;

                VolumeChanged?.Invoke(this, new VolumeChangedEventArgs(CurrentVolume, IsMuted));
            }
            catch { }

            return 0;
        }

        public int OnDefaultDeviceChanged(int flow, int role, string pwstrDefaultDeviceId)
        {
            // flow 0 = eRender, role 1 = eMultimedia
            if (flow == 0 && (role == 1 || role == 0))
            {
                BindDefaultEndpoint(true);
            }
            return 0;
        }

        public int OnDeviceStateChanged(string pwstrDeviceId, int dwNewState) => 0;
        public int OnDeviceAdded(string pwstrDeviceId) => 0;
        public int OnDeviceRemoved(string pwstrDeviceId) => 0;
        public int OnPropertyValueChanged(string pwstrDeviceId, IntPtr key) => 0;

        public void Dispose()
        {
            try
            {
                if (_endpointVolume != null)
                {
                    _endpointVolume.UnregisterControlChangeNotify(this);
                    Marshal.ReleaseComObject(_endpointVolume);
                    _endpointVolume = null;
                }

                if (_enumerator != null)
                {
                    _enumerator.UnregisterEndpointNotificationCallback(this);
                    Marshal.ReleaseComObject(_enumerator);
                    _enumerator = null;
                }
            }
            catch { }
        }
    }
}
