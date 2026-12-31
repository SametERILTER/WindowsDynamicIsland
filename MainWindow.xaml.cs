using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WindowsDynamicIsland
{
    public partial class MainWindow : Window
    {
        private readonly MediaManager _mediaManager = new();
        private readonly VolumeManager _volumeManager = new();
        private readonly DispatcherTimer _waveTimer = new();
        private readonly DispatcherTimer _clockTimer = new();
        private readonly DispatcherTimer _collapseTimer = new();
        private readonly DispatcherTimer _notificationTimer = new();
        private readonly DispatcherTimer _progressTimer = new();
        private readonly DispatcherTimer _batteryTimer = new();
        private readonly DispatcherTimer _autoHideTimer = new();
        private readonly DispatcherTimer _volumeHudTimer = new();
        private readonly DispatcherTimer _systemMonitorTimer = new();
        private readonly Random _rand = new();

        private enum IslandState { Compact, Expanded, Notification }
        private IslandState _state = IslandState.Compact;

        public enum NotificationType { General, Charging, Battery, Headphones, Bluetooth, GameController }

        private enum ActiveTab { Media, F1, Weather, System, Antigravity, Timer, Calendar, Clipboard }
        private ActiveTab _currentTab = ActiveTab.Media;

        private readonly F1Manager _f1Manager = new();
        private readonly AntigravityManager _agyManager = new();
        private readonly TimerManager _timerManager = new();
        private readonly BrightnessManager _brightnessManager = new();
        private readonly ClipboardManager _clipboardManager = new();
        private readonly NotificationListenerManager _notificationManager = new();
        private readonly PrivacyMonitor _privacyMonitor = new();
        private readonly BluetoothMonitor _bluetoothMonitor = new();
        private readonly DispatcherTimer _dragWatchdogTimer = new();
        private bool _isDropTargetActive = false;
        private byte _lastACLineStatus = 255;
        private bool _isDraggingProgress = false;
        private readonly List<ShelfItem> _shelfItems = new();
        private Point _shelfDragStartPoint;
        private bool _isDraggingShelfItemOut = false;

        private bool _isPlaying;
        private bool _hasMedia;
        private bool _isPinned;
        private bool _isTucked;
        private bool _lastMaximizedState;
        private bool _wasMaximized;
        private bool _isVolumeHudActive;
        private DateTime _lastVolumeChangeTime = DateTime.MinValue;
        private DateTime _maximizedAppStartTime = DateTime.MinValue;
        private DateTime _lastTopHoverTime = DateTime.MinValue;
        private DateTime _lastMouseOverIslandTime = DateTime.MinValue;
        private BitmapSource? _currentThumb;

        // Continuous Progress Tracking
        private DateTime _lastPositionTime = DateTime.UtcNow;
        private TimeSpan _currentPosition = TimeSpan.Zero;
        private TimeSpan _totalDuration = TimeSpan.Zero;

        private const double WindowW = 500;

        // Current and target morph parameters
        private double _curW = 200, _curH = 34, _curR = 16, _curF = 22;
        private double _targetW = 200, _targetH = 34, _targetR = 16, _targetF = 22;
        private double _startW = 200, _startH = 34, _startR = 16, _startF = 22;

        public static readonly DependencyProperty MorphProgressProperty =
            DependencyProperty.Register(nameof(MorphProgress), typeof(double), typeof(MainWindow),
                new PropertyMetadata(0.0, OnMorphProgressChanged));

        public double MorphProgress
        {
            get => (double)GetValue(MorphProgressProperty);
            set => SetValue(MorphProgressProperty, value);
        }

        private static void OnMorphProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var wnd = (MainWindow)d;
            double p = (double)e.NewValue;
            wnd.UpdateNotch(p);
        }

        // Rounded SF-Symbols / Apple style icons
        private static readonly Geometry PlayGeometry = Freeze(Geometry.Parse("M8.5 5.5c-1.1-.7-2.5.1-2.5 1.5v10c0 1.4 1.4 2.2 2.5 1.5l8.5-5c1.1-.7 1.1-2.3 0-3l-8.5-5z"));
        private static readonly Geometry PauseGeometry = Freeze(Geometry.Parse("M7 5c-1.1 0-2 .9-2 2v10c0 1.1.9 2 2 2s2-.9 2-2V7c0-1.1-.9-2-2-2zm8 0c-1.1 0-2 .9-2 2v10c0 1.1.9 2 2 2s2-.9 2-2V7c0-1.1-.9-2-2-2z"));
        private static readonly Geometry HighSpeakerGeometry = Freeze(Geometry.Parse("M3 9v6h4l5 5V4L7 9H3zm13.5 3c0-1.77-1.02-3.29-2.5-4.03v8.05c1.48-.73 2.5-2.25 2.5-4.02zM14 3.23v2.06c2.89.86 5 3.54 5 6.71s-2.11 5.85-5 6.71v2.06c4.01-.91 7-4.49 7-8.77s-2.99-7.86-7-8.77z"));
        private static readonly Geometry LowSpeakerGeometry = Freeze(Geometry.Parse("M3 9v6h4l5 5V4L7 9H3zm13.5 3c0-1.77-1.02-3.29-2.5-4.03v8.05c1.48-.73 2.5-2.25 2.5-4.02z"));
        private static readonly Geometry MuteSpeakerGeometry = Freeze(Geometry.Parse("M16.5 12c0-1.77-1.02-3.29-2.5-4.03v2.21l2.45 2.45c.03-.2.05-.41.05-.63zm2.5 0c0 .94-.2 1.82-.54 2.64l1.51 1.51C20.63 14.91 21 13.5 21 12c0-4.28-2.99-7.86-7-8.77v2.06c2.89.86 5 3.54 5 6.71zM4.27 3L3 4.27 7.73 9H3v6h4l5 5v-6.73l4.25 4.25c-.67.52-1.42.93-2.25 1.18v2.06c1.38-.31 2.63-.95 3.69-1.81L19.73 21 21 19.73l-9-9L4.27 3zM12 4L9.91 6.09 12 8.18V4z"));

        // Authentic Apple CASpringAnimation physical harmonic oscillator curves (soft organic spring)
        private static readonly IEasingFunction ExpandEase = Freeze(new AppleSpringEase(0.74, 3.1) { EasingMode = EasingMode.EaseOut });
        private static readonly IEasingFunction CollapseEase = Freeze(new AppleSpringEase(0.77, 3.3) { EasingMode = EasingMode.EaseOut });
        private static readonly IEasingFunction FadeEase = Freeze(new CubicEase { EasingMode = EasingMode.EaseOut });

        private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

        #region Win32 & Battery
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT_API
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT_API
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT_API ptMinPosition;
            public POINT_API ptMaxPosition;
            public RECT_API rcNormalPosition;
        }

        private const int SW_SHOWMAXIMIZED = 3;

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT_API lpRect);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)] private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT_API lpPoint);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll")]
        public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        [DllImport("user32.dll", SetLastError = true)] private static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        private const int WM_CLIPBOARDUPDATE = 0x031D;

        #region DWM Hardware Blur & Frosted Glass Acrylic
        // Real blur: snapshot of the desktop behind the island (GDI, once per expand),
        // blurred on the GPU by a WPF BlurEffect and clipped to the notch shape.
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int w, int h);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
        [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr hdcDest, int x, int y, int w, int h, IntPtr hdcSrc, int xs, int ys, uint rop);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
        private const uint SRCCOPY = 0x00CC0020;

        // Capture area is larger than the island so blur edges never show transparency
        private const double BlurPad = 40;
        private const double BlurCapW = 500 + BlurPad * 2;
        private const double BlurCapH = 650 + BlurPad;

        private BitmapSource? CaptureBehindIsland()
        {
            IntPtr screenDc = IntPtr.Zero, memDc = IntPtr.Zero, bmp = IntPtr.Zero;
            try
            {
                double s = VisualTreeHelper.GetDpi(this).DpiScaleX;
                var origin = Island.PointToScreen(new Point(0, 0));
                int x = (int)Math.Max(0, origin.X - BlurPad * s);
                int y = (int)Math.Max(0, origin.Y);
                int w = (int)(BlurCapW * s);
                int h = (int)(BlurCapH * s);

                screenDc = GetDC(IntPtr.Zero);
                memDc = CreateCompatibleDC(screenDc);
                bmp = CreateCompatibleBitmap(screenDc, w, h);
                IntPtr old = SelectObject(memDc, bmp);
                // SRCCOPY without CAPTUREBLT skips layered windows, so the island itself is not captured
                BitBlt(memDc, 0, 0, w, h, screenDc, x, y, SRCCOPY);
                SelectObject(memDc, old);

                var src = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            catch { return null; }
            finally
            {
                if (bmp != IntPtr.Zero) DeleteObject(bmp);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private void ApplyBlurEffect(bool enabled, double level)
        {
            if (BlurBackdropEffect != null)
            {
                // Level 15..95 -> Blur Radius 8..75 (noticeable spread change)
                BlurBackdropEffect.Radius = Math.Clamp(level * 0.75, 8, 75);
            }

            if (BlurTintBorder != null)
            {
                // Level 15..95 -> Tint Opacity 0.35..0.85 (noticeable glass depth change)
                BlurTintBorder.Opacity = Math.Clamp(0.35 + (level / 100.0) * 0.50, 0.35, 0.85);
            }

            if (!enabled)
            {
                UpdateBlurLayer(false);
            }
            else if (_state == IslandState.Expanded && BlurBackdropImage.Source == null)
            {
                UpdateBlurLayer(true);
            }
        }

        private void UpdateBlurLayer(bool show)
        {
            if (show && SettingsManager.Current.EnableBlur)
            {
                // Single snapshot taken once, at the moment the island starts growing
                var shot = CaptureBehindIsland();
                if (shot == null) return;
                BlurBackdropImage.Source = shot;
                BlurLayer.BeginAnimation(OpacityProperty,
                    new DoubleAnimation(1, TimeSpan.FromMilliseconds(320)) { EasingFunction = FadeEase });
            }
            else
            {
                var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)) { EasingFunction = FadeEase };
                BlurLayer.BeginAnimation(OpacityProperty, fade);
            }
        }
        #endregion
        #endregion

        public MainWindow()
        {
            InitializeComponent();

            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
            Top = 0;

            _waveTimer.Interval = TimeSpan.FromMilliseconds(140);
            _waveTimer.Tick += WaveTimer_Tick;

            _clockTimer.Interval = TimeSpan.FromSeconds(1);
            _clockTimer.Tick += (_, _) => UpdateClock();
            UpdateClock();
            _clockTimer.Start();

            // Continuous Real-Time Progress Bar (ticks every 250ms when playing, 0% CPU)
            _progressTimer.Interval = TimeSpan.FromMilliseconds(250);
            _progressTimer.Tick += ProgressTimer_Tick;

            // Battery status update timer (every 4 seconds)
            _batteryTimer.Interval = TimeSpan.FromSeconds(4);
            _batteryTimer.Tick += (_, _) => UpdateBattery();
            UpdateBattery();
            _batteryTimer.Start();

            _collapseTimer.Interval = TimeSpan.FromMilliseconds(250);
            _collapseTimer.Tick += (_, _) =>
            {
                _collapseTimer.Stop();
                if (!_isPinned && !Island.IsMouseOver && _state == IslandState.Expanded)
                {
                    GoCompact();
                }
            };

            _notificationTimer.Interval = TimeSpan.FromSeconds(3.5);
            _notificationTimer.Tick += (_, _) =>
            {
                _notificationTimer.Stop();
                if (Island.IsMouseOver || _isPinned) GoExpanded();
                else GoCompact();
            };

            // Fullscreen / Maximized app auto-hide & top-bezel hover monitor (every 75ms, 0% CPU)
            _autoHideTimer.Interval = TimeSpan.FromMilliseconds(75);
            _autoHideTimer.Tick += AutoHideTimer_Tick;
            _autoHideTimer.Start();

            // Volume HUD auto-dismiss timer (2.4s)
            _volumeHudTimer.Interval = TimeSpan.FromSeconds(2.4);
            _volumeHudTimer.Tick += (_, _) => HideVolumeHud();

            // Real-time lightweight system hardware metrics (every 1.5s)
            _systemMonitorTimer.Interval = TimeSpan.FromSeconds(1.5);
            _systemMonitorTimer.Tick += (_, _) => UpdateSystemMetrics();
            _systemMonitorTimer.Start();

            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);

            // Load and apply persistent settings from %LocalAppData%\WindowsDynamicIsland\settings.json
            SettingsManager.Load();
            _isPinned = SettingsManager.Current.IsPinned;
            StartupToggle.IsChecked = SettingsManager.Current.LaunchOnStartup;
            PinToggle.IsChecked = SettingsManager.Current.IsPinned;
            CompactClockToggle.IsChecked = SettingsManager.Current.CompactShowClock;
            CompactDateToggle.IsChecked = SettingsManager.Current.CompactShowDate;
            CompactBatteryToggle.IsChecked = SettingsManager.Current.CompactShowBattery;
            CompactWeatherToggle.IsChecked = SettingsManager.Current.CompactShowWeather;
            CompactShelfToggle.IsChecked = SettingsManager.Current.CompactShowShelfPill;
            AutoShelfScreenshotsToggle.IsChecked = SettingsManager.Current.AutoShelfScreenshots;
            BlurToggle.IsChecked = SettingsManager.Current.EnableBlur;
            BlurSlider.Value = SettingsManager.Current.BlurLevel;
            BlurPercentText.Text = $"%{(int)Math.Round(SettingsManager.Current.BlurLevel)}";
            
            ApplyBlurEffect(SettingsManager.Current.EnableBlur, SettingsManager.Current.BlurLevel);
            ApplyCurrentStateTheme(_state == IslandState.Expanded);
            ApplyFontFamily(SettingsManager.Current.FontFamilyId);
            ApplyCompactElementsVisibility();
            ApplyIslandStyle(animated: false);

            CheckInstalledMusicApps();
            SetMediaViewMode(active: _hasMedia, animated: false);

            UpdateNotch(1.0);
            UpdateBattery();
            UpdateSystemMetrics();

            WeatherManager.WeatherUpdated += (_, data) => Dispatcher.InvokeAsync(() => UpdateWeatherUI(data));
            _ = LoadWeatherAsync();

            _volumeManager.VolumeChanged += VolumeManager_VolumeChanged;
            _volumeManager.Initialize();
            UpdateVolumeUI(_volumeManager.CurrentVolume, _volumeManager.IsMuted);

            _brightnessManager.BrightnessChanged += BrightnessManager_BrightnessChanged;
            _brightnessManager.Initialize();
            UpdateBrightnessUI(_brightnessManager.CurrentBrightness);

            _f1Manager.F1DataUpdated += F1Manager_F1DataUpdated;
            _f1Manager.Initialize();

            _agyManager.DataUpdated += AgyManager_DataUpdated;
            _agyManager.Initialize();

            _timerManager.StateChanged += TimerManager_StateChanged;
            _timerManager.TimerFinished += TimerManager_TimerFinished;
            GenerateMonthlyCalendar();

            // Real Windows Notification Interceptor
            _ = _notificationManager.InitializeAsync();
            _notificationManager.NotificationReceived += (s, args) =>
            {
                Dispatcher.InvokeAsync(() => ShowNotification(args.AppName, args.Message, NotificationType.General));
            };

            // Audio / Bluetooth Device Connection Observer
            _volumeManager.AudioDeviceConnected += (s, devName) =>
            {
                Dispatcher.InvokeAsync(() => ShowNotification("Connected", devName, NotificationType.Headphones));
            };

            // Universal Bluetooth & Controller Connection Monitor (AirPods, Headphones, Game Controllers, Mice, Keyboards, etc.)
            _bluetoothMonitor.DeviceConnected += (s, args) =>
            {
                Dispatcher.InvokeAsync(() =>
                {
                    NotificationType notifType = args.Category switch
                    {
                        DeviceCategory.GameController => NotificationType.GameController,
                        DeviceCategory.Headphones => NotificationType.Headphones,
                        _ => NotificationType.Bluetooth
                    };
                    ShowNotification("Connected", args.DeviceName, notifType);
                });
            };
            _bluetoothMonitor.Start();

            // Apple Privacy Dots (Microphone 🟠 & Camera 🟢)
            _privacyMonitor.PrivacyStatusChanged += PrivacyMonitor_PrivacyStatusChanged;
            _privacyMonitor.Start();

            // Drag & Drop Watchdog for Ada Rafı (Closes target if drag leaves or cancels)
            _dragWatchdogTimer.Interval = TimeSpan.FromMilliseconds(120);
            _dragWatchdogTimer.Tick += DragWatchdogTimer_Tick;

            // Apple Clipboard Format Listener
            var hwndSource = HwndSource.FromHwnd(hwnd);
            hwndSource?.AddHook(WndProc);
            AddClipboardFormatListener(hwnd);
            _clipboardManager.ClipboardUpdated += (_, _) => Dispatcher.InvokeAsync(UpdateClipboardUI);
            UpdateClipboardUI();

            Closed += (_, _) =>
            {
                try { RemoveClipboardFormatListener(hwnd); } catch { }
            };

            _mediaManager.MediaStateChanged += MediaManager_MediaStateChanged;
            await _mediaManager.InitializeAsync();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_CLIPBOARDUPDATE)
            {
                _clipboardManager.OnClipboardChanged();
                CheckForScreenshotOnClipboard();
            }
            return IntPtr.Zero;
        }

        #region Battery Status Management
        private void UpdateBattery()
        {
            try
            {
                if (GetSystemPowerStatus(out SYSTEM_POWER_STATUS status))
                {
                    bool hasBattery = status.BatteryLifePercent != 255;
                    BatteryPill.Visibility = (hasBattery && SettingsManager.Current.ShowBattery) ? Visibility.Visible : Visibility.Collapsed;
                    CompactBatteryPill.Visibility = (hasBattery && SettingsManager.Current.CompactShowBattery) ? Visibility.Visible : Visibility.Collapsed;

                    if (!hasBattery)
                    {
                        return;
                    }
                    else
                    {
                        BatteryPill.Visibility = Visibility.Visible;
                        CompactBatteryPill.Visibility = Visibility.Visible;

                        int pct = Math.Clamp((int)status.BatteryLifePercent, 0, 100);
                        string pctStr = $"{pct}%";
                        BatteryPercentText.Text = pctStr;
                        CompactBatteryPercentText.Text = pctStr;

                        // Animate fill bar width (max 13px)
                        double barW = Math.Max(2, (pct / 100.0) * 13.0);
                        BatteryFillBar.Width = barW;
                        CompactBatteryFillBar.Width = barW;

                        // Charging status & Connect/Disconnect notifications
                        bool isCharging = status.ACLineStatus == 1;
                        BatteryChargeIcon.Visibility = isCharging ? Visibility.Visible : Visibility.Collapsed;
                        CompactBatteryChargeIcon.Visibility = isCharging ? Visibility.Visible : Visibility.Collapsed;

                        if (_lastACLineStatus != 255 && _lastACLineStatus != status.ACLineStatus)
                        {
                            if (isCharging)
                            {
                                ShowNotification("Charging", $"{pct}% • Power Connected", NotificationType.Charging);
                            }
                            else if (status.ACLineStatus == 0)
                            {
                                ShowNotification("On Battery", $"{pct}% • Power Disconnected", NotificationType.Battery);
                            }
                        }
                        _lastACLineStatus = status.ACLineStatus;

                        // Color-code: Green if > 20%, Orange/Red if low
                        var fillBrush = pct <= 20 && !isCharging
                            ? new SolidColorBrush(Color.FromRgb(255, 69, 58))
                            : new SolidColorBrush(Color.FromRgb(48, 209, 88));
                        BatteryFillBar.Background = fillBrush;
                        CompactBatteryFillBar.Background = fillBrush;
                    }
                }
            }
            catch { }
        }
        #endregion

        #region Organic G2 Continuous Notch Geometry
        private static Geometry CreateNotchGeometry(double width, double height, double cornerRadius, double filletRadius)
        {
            double left = (WindowW - width) / 2;
            double right = left + width;
            double h = height;
            double f = filletRadius;
            double r = cornerRadius;

            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(new Point(left - f, 0), isFilled: true, isClosed: true);

                ctx.BezierTo(
                    new Point(left - f * 0.45, 0),
                    new Point(left, f * 0.45),
                    new Point(left, f),
                    isStroked: false, isSmoothJoin: true);

                ctx.LineTo(new Point(left, h - r), isStroked: false, isSmoothJoin: true);

                ctx.BezierTo(
                    new Point(left, h - r * 0.45),
                    new Point(left + r * 0.45, h),
                    new Point(left + r, h),
                    isStroked: false, isSmoothJoin: true);

                ctx.LineTo(new Point(right - r, h), isStroked: false, isSmoothJoin: true);

                ctx.BezierTo(
                    new Point(right - r * 0.45, h),
                    new Point(right, h - r * 0.45),
                    new Point(right, h - r),
                    isStroked: false, isSmoothJoin: true);

                ctx.LineTo(new Point(right, f), isStroked: false, isSmoothJoin: true);

                ctx.BezierTo(
                    new Point(right, f * 0.45),
                    new Point(right + f * 0.45, 0),
                    new Point(right + f, 0),
                    isStroked: false, isSmoothJoin: true);

                ctx.LineTo(new Point(left - f, 0), isStroked: false, isSmoothJoin: true);
            }
            geom.Freeze();
            return geom;
        }

        private static Geometry CreatePillGeometry(double width, double height, double cornerRadius, double topMargin = 10.0)
        {
            double left = (WindowW - width) / 2;
            double right = left + width;
            double top = topMargin;
            double bottom = top + height;
            // Compact pill (height <= 36) has fully circular round caps (r = height / 2)
            double r = height <= 36.0 ? (height / 2.0) : Math.Min(cornerRadius, height / 2.0);

            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(new Point(left + r, top), isFilled: true, isClosed: true);

                // Top edge
                ctx.LineTo(new Point(right - r, top), isStroked: false, isSmoothJoin: true);

                // Top-right corner
                ctx.BezierTo(
                    new Point(right - r * 0.45, top),
                    new Point(right, top + r * 0.45),
                    new Point(right, top + r),
                    isStroked: false, isSmoothJoin: true);

                // Right edge
                ctx.LineTo(new Point(right, bottom - r), isStroked: false, isSmoothJoin: true);

                // Bottom-right corner
                ctx.BezierTo(
                    new Point(right, bottom - r * 0.45),
                    new Point(right - r * 0.45, bottom),
                    new Point(right - r, bottom),
                    isStroked: false, isSmoothJoin: true);

                // Bottom edge
                ctx.LineTo(new Point(left + r, bottom), isStroked: false, isSmoothJoin: true);

                // Bottom-left corner
                ctx.BezierTo(
                    new Point(left + r * 0.45, bottom),
                    new Point(left, bottom - r * 0.45),
                    new Point(left, bottom - r),
                    isStroked: false, isSmoothJoin: true);

                // Left edge
                ctx.LineTo(new Point(left, top + r), isStroked: false, isSmoothJoin: true);

                // Top-left corner
                ctx.BezierTo(
                    new Point(left, top + r * 0.45),
                    new Point(left + r * 0.45, top),
                    new Point(left + r, top),
                    isStroked: false, isSmoothJoin: true);
            }
            geom.Freeze();
            return geom;
        }

        private void UpdateNotch(double progress)
        {
            _curW = _startW + (_targetW - _startW) * progress;
            _curH = _startH + (_targetH - _startH) * progress;
            _curR = _startR + (_targetR - _startR) * progress;
            _curF = _startF + (_targetF - _startF) * progress;

            bool isPill = string.Equals(SettingsManager.Current?.IslandStyle, "pill", StringComparison.OrdinalIgnoreCase);
            var geom = isPill
                ? CreatePillGeometry(_curW, _curH, _curR, 10.0)
                : CreateNotchGeometry(_curW, _curH, _curR, _curF);
            Island.Clip = geom;
        }

        private void MorphNotch(double w, double h, double r, double f, TimeSpan duration, IEasingFunction ease)
        {
            _startW = _curW;
            _startH = _curH;
            _startR = _curR;
            _startF = _curF;

            _targetW = w;
            _targetH = h;
            _targetR = r;
            _targetF = f;

            var anim = new DoubleAnimation(0.0, 1.0, duration) { EasingFunction = ease };
            BeginAnimation(MorphProgressProperty, anim, HandoffBehavior.SnapshotAndReplace);
        }
        #endregion

        #region Animations & States
        private static void Fade(UIElement el, double to, int ms, int delayMs = 0)
        {
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms))
            {
                EasingFunction = FadeEase,
                BeginTime = TimeSpan.FromMilliseconds(delayMs)
            };
            el.BeginAnimation(OpacityProperty, a, HandoffBehavior.SnapshotAndReplace);
            el.IsHitTestVisible = to > 0.5;
        }

        private static void Scale(ScaleTransform st, double to, int ms, IEasingFunction ease)
        {
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, a, HandoffBehavior.SnapshotAndReplace);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, a, HandoffBehavior.SnapshotAndReplace);
        }

        private double GetTabExpandedHeight(ActiveTab tab)
        {
            bool isPill = string.Equals(SettingsManager.Current?.IslandStyle, "pill", StringComparison.OrdinalIgnoreCase);
            double pillOffset = isPill ? 10.0 : 0.0;

            double baseH = tab switch
            {
                ActiveTab.Calendar => 256,
                ActiveTab.Clipboard => 260,
                ActiveTab.Timer => 210,
                ActiveTab.F1 => (_isF1FullStandingsOpen || _isF1FullPracticeOpen) ? 350 : 204,
                _ => 180
            };

            if (_shelfItems.Count > 0)
            {
                baseH += 116; // Generous space so IslandShelfTray is completely visible and well-padded inside organic notch
            }

            return baseH + pillOffset;
        }

        private void GoExpanded()
        {
            if (_state == IslandState.Expanded) return;
            _state = IslandState.Expanded;
            _collapseTimer.Stop();

            ApplyCurrentStateTheme(isExpanded: true);
            UpdateBlurLayer(true);

            // Cleanly reset any lingering settings view state so MainContentPage is always clean and properly sized
            if (!_isSettingsOpen)
            {
                MainPageTransform.BeginAnimation(TranslateTransform.XProperty, null);
                MainPageTransform.X = 0;
                MainContentPage.BeginAnimation(OpacityProperty, null);
                MainContentPage.Opacity = 1;
                MainContentPage.IsHitTestVisible = true;
                MainContentPage.Visibility = Visibility.Visible;

                SettingsPageTransform.BeginAnimation(TranslateTransform.XProperty, null);
                SettingsPageTransform.X = 40;
                SettingsPageView.BeginAnimation(OpacityProperty, null);
                SettingsPageView.Opacity = 0;
                SettingsPageView.IsHitTestVisible = false;
                SettingsPageView.Visibility = Visibility.Collapsed;
                SettingsPageView.Effect = null;
            }

            double targetH = GetTabExpandedHeight(_currentTab);
            MorphNotch(440, targetH, 28, 26, TimeSpan.FromMilliseconds(450), ExpandEase);

            Fade(CompactView, 0, 110);
            Scale(CompactScale, 1.10, 200, FadeEase);
            Fade(NotificationView, 0, 100);

            var blur = new BlurEffect { Radius = 14, RenderingBias = RenderingBias.Performance };
            ExpandedView.Effect = blur;
            var blurAnim = new DoubleAnimation(0, TimeSpan.FromMilliseconds(380)) { EasingFunction = FadeEase };
            blurAnim.Completed += (_, _) =>
            {
                if (_state == IslandState.Expanded)
                {
                    ExpandedView.Effect = null;
                }
            };
            blur.BeginAnimation(BlurEffect.RadiusProperty, blurAnim, HandoffBehavior.SnapshotAndReplace);

            Fade(ExpandedView, 1, 160, 40);
            Scale(ExpandedScale, 1.0, 450, ExpandEase);
            UpdateBattery();
            AnimateArtworkPlaybackState(_isPlaying);
            UpdateCompactTimerBubble();
        }

        private void GoCompact()
        {
            if (_state == IslandState.Compact) return;
            _state = IslandState.Compact;

            ApplyCurrentStateTheme(isExpanded: false);

            // Reset settings view to main content view if closed while in settings
            if (_isSettingsOpen)
            {
                _isSettingsOpen = false;
                MainPageTransform.BeginAnimation(TranslateTransform.XProperty, null);
                MainPageTransform.X = 0;
                MainContentPage.BeginAnimation(OpacityProperty, null);
                MainContentPage.Opacity = 1;
                MainContentPage.IsHitTestVisible = true;
                MainContentPage.Visibility = Visibility.Visible;

                SettingsPageTransform.BeginAnimation(TranslateTransform.XProperty, null);
                SettingsPageTransform.X = 40;
                SettingsPageView.BeginAnimation(OpacityProperty, null);
                SettingsPageView.Opacity = 0;
                SettingsPageView.IsHitTestVisible = false;
                SettingsPageView.Visibility = Visibility.Collapsed;
                SettingsPageView.Effect = null;
            }

            // Reset F1 sub-view to weekend program
            if (_isF1StandingsVisible)
            {
                _isF1StandingsVisible = false;
                F1ProgramTransform.BeginAnimation(TranslateTransform.XProperty, null);
                F1ProgramTransform.X = 0;
                F1ProgramView.BeginAnimation(OpacityProperty, null);
                F1ProgramView.Opacity = 1;
                F1ProgramView.IsHitTestVisible = true;
                F1ProgramView.Visibility = Visibility.Visible;

                F1StandingsTransform.BeginAnimation(TranslateTransform.XProperty, null);
                F1StandingsTransform.X = 25;
                F1StandingsView.BeginAnimation(OpacityProperty, null);
                F1StandingsView.Opacity = 0;
                F1StandingsView.IsHitTestVisible = false;
                F1StandingsView.Visibility = Visibility.Collapsed;
            }

            if (_isF1FullStandingsOpen)
            {
                _isF1FullStandingsOpen = false;
                F1StandingsFullView.Visibility = Visibility.Collapsed;
                F1StandingsTop3View.Visibility = Visibility.Visible;
                F1ToggleAllStandingsText.Text = "View All";
                F1ToggleAllStandingsIcon.Text = "📑";
                F1StandingsSubtitleText.Text = " • Season Leaders";
            }

            if (_isF1FullPracticeOpen)
            {
                _isF1FullPracticeOpen = false;
                F1PracticeFullView.Visibility = Visibility.Collapsed;
                F1PracticeTop3View.Visibility = Visibility.Visible;
                F1ToggleAllPracticeText.Text = "View All";
                F1ToggleAllPracticeIcon.Text = "📑";
            }

            var blur = new BlurEffect { Radius = 0, RenderingBias = RenderingBias.Performance };
            ExpandedView.Effect = blur;
            var blurAnim = new DoubleAnimation(16, TimeSpan.FromMilliseconds(200)) { EasingFunction = FadeEase };
            blur.BeginAnimation(BlurEffect.RadiusProperty, blurAnim, HandoffBehavior.SnapshotAndReplace);

            UpdateBlurLayer(false);
            double compactW = GetCompactWidth();
            CompactView.Width = compactW;
            MorphNotch(compactW, 34, 16, 22, TimeSpan.FromMilliseconds(360), CollapseEase);

            Fade(ExpandedView, 0, 180);
            Scale(ExpandedScale, 0.92, 260, FadeEase);
            Fade(NotificationView, 0, 100);

            if (_hasMedia)
            {
                CompactIdleGrid.Visibility = Visibility.Collapsed;
                CompactIdleGrid.Opacity = 0;
                CompactMediaGrid.Visibility = Visibility.Visible;
                CompactMediaGrid.Opacity = 1;
                CompactMediaScale.ScaleX = 1;
                CompactMediaScale.ScaleY = 1;
                CompactMediaGrid.Effect = null;
            }
            else
            {
                CompactMediaGrid.Visibility = Visibility.Collapsed;
                CompactMediaGrid.Opacity = 0;
                CompactIdleGrid.Visibility = Visibility.Visible;
                CompactIdleGrid.Opacity = 1;
                CompactIdleScale.ScaleX = 1;
                CompactIdleScale.ScaleY = 1;
                CompactIdleGrid.Effect = null;
            }

            Fade(CompactView, 1, 200, 80);
            Scale(CompactScale, 1.0, 360, CollapseEase);
            UpdateCompactTimerBubble();
            UpdateCompactShelfPills();
        }

        public void ShowNotification(string appName, string message, NotificationType type = NotificationType.General)
        {
            if (_isTucked) Untuck();

            NotificationAppText.Text = appName;
            NotificationMsgText.Text = message;

            // Apply Apple-style notification icon and accents based on NotificationType
            switch (type)
            {
                case NotificationType.Charging:
                    NotificationIconBorder.Background = new SolidColorBrush(Color.FromRgb(0x13, 0x38, 0x1B));
                    NotificationIconPath.Data = Geometry.Parse("M7 2v8h3v12l7-13h-5l5-7z");
                    NotificationIconPath.Fill = new SolidColorBrush(Color.FromRgb(0x30, 0xD1, 0x58));
                    break;
                case NotificationType.Battery:
                    NotificationIconBorder.Background = new SolidColorBrush(Color.FromRgb(0x18, 0x28, 0x1B));
                    NotificationIconPath.Data = Geometry.Parse("M17 6H3c-1.1 0-2 .9-2 2v8c0 1.1.9 2 2 2h14c1.1 0 2-.9 2-2v-1h1c.55 0 1-.45 1-1v-4c0-.55-.45-1-1-1h-1V8c0-1.1-.9-2-2-2z");
                    NotificationIconPath.Fill = new SolidColorBrush(Color.FromRgb(0x30, 0xD1, 0x58));
                    break;
                case NotificationType.Headphones:
                    NotificationIconBorder.Background = new SolidColorBrush(Color.FromRgb(0x15, 0x2A, 0x3D));
                    NotificationIconPath.Data = Geometry.Parse("M12 2C6.48 2 2 6.48 2 12v7c0 1.66 1.34 3 3 3h3v-8H5v-2c0-3.87 3.13-7 7-7s7 3.13 7 7v2h-3v8h3c1.66 0 3-1.34 3-3v-7c0-5.52-4.48-10-10-10z");
                    NotificationIconPath.Fill = new SolidColorBrush(Color.FromRgb(0x0A, 0x84, 0xFF));
                    break;
                case NotificationType.Bluetooth:
                    NotificationIconBorder.Background = new SolidColorBrush(Color.FromRgb(0x0C, 0x2A, 0x48));
                    NotificationIconPath.Data = Geometry.Parse("M14.5 12l4-4-5-5v7.5L9.5 7 8 8.5 13 13.5 8 18.5 9.5 20l4-3.5V24l5-5-4-4zm-1-8.5l2.5 2.5-2.5 2.5V3.5zm0 17v-5l2.5 2.5-2.5 2.5z");
                    NotificationIconPath.Fill = new SolidColorBrush(Color.FromRgb(0x0A, 0x84, 0xFF));
                    break;
                case NotificationType.GameController:
                    NotificationIconBorder.Background = new SolidColorBrush(Color.FromRgb(0x28, 0x16, 0x3A));
                    NotificationIconPath.Data = Geometry.Parse("M4 6C2.9 6 2 6.9 2 8v8c0 2.2 1.8 4 4 4 1.5 0 2.8-.8 3.5-2h5c.7 1.2 2 2 3.5 2 2.2 0 4-1.8 4-4V8c0-1.1-.9-2-2-2H4zm3 4h1v1h1v1H8v1H7v-1H6v-1h1v-1zm10 2.5a1 1 0 1 1-2 0 1 1 0 0 1 2 0zm-1.5-1.5a1 1 0 1 1 0-2 1 1 0 0 1 0 2zm3 0a1 1 0 1 1 0-2 1 1 0 0 1 0 2zm-1.5 3a1 1 0 1 1 0-2 1 1 0 0 1 0 2z");
                    NotificationIconPath.Fill = new SolidColorBrush(Color.FromRgb(0xBF, 0x5A, 0xF2));
                    break;
                case NotificationType.General:
                default:
                    NotificationIconBorder.Background = new SolidColorBrush(Color.FromRgb(0x28, 0x28, 0x32));
                    NotificationIconPath.Data = Geometry.Parse("M12 22c1.1 0 2-.9 2-2h-4c0 1.1.9 2 2 2zm6-6v-5c0-3.07-1.63-5.64-4.5-6.32V4c0-.83-.67-1.5-1.5-1.5s-1.5.67-1.5 1.5v.68C7.64 5.36 6 7.92 6 11v5l-2 2v1h16v-1l-2-2zm-2 1H8v-6c0-2.48 1.51-4.5 4-4.5s4 2.02 4 4.5v6z");
                    NotificationIconPath.Fill = new SolidColorBrush(Color.FromRgb(0xF4, 0xA2, 0x61));
                    break;
            }

            _state = IslandState.Notification;
            _collapseTimer.Stop();

            MorphNotch(340, 52, 22, 24, TimeSpan.FromMilliseconds(480), ExpandEase);
            Fade(CompactView, 0, 100);
            Fade(ExpandedView, 0, 100);
            Scale(ExpandedScale, 0.92, 200, CollapseEase);
            Fade(NotificationView, 1, 200, 90);

            _notificationTimer.Stop();
            _notificationTimer.Start();
        }
        #endregion

        #region Auto-Hide on Maximized Apps (Tuck into Bezel)
        private void AutoHideTimer_Tick(object? sender, EventArgs e)
        {
            try
            {
                if (!GetCursorPos(out POINT_API pt)) return;

                var dpi = VisualTreeHelper.GetDpi(this);
                double mouseX = pt.x / dpi.DpiScaleX;
                double mouseY = pt.y / dpi.DpiScaleY;

                double screenW = SystemParameters.PrimaryScreenWidth;
                double centerX = screenW / 2.0;

                // Mouse is at the very top edge of the screen directly at the island zone (Y <= 4px and within center 230px)
                bool isAtTopEdge = mouseY <= 4 && mouseX >= (centerX - 115) && mouseX <= (centerX + 115);
                bool isOverIsland = Island.IsMouseOver;

                DateTime now = DateTime.UtcNow;
                if (isOverIsland) _lastMouseOverIslandTime = now;
                if (isAtTopEdge) _lastTopHoverTime = now;

                IntPtr fg = GetForegroundWindow();
                IntPtr myHwnd = new WindowInteropHelper(this).Handle;
                bool isMaximized = IsWindowMaximizedApp(fg, myHwnd);

                if (isMaximized)
                {
                    if (!_wasMaximized)
                    {
                        _wasMaximized = true;
                        _maximizedAppStartTime = now;
                    }

                    if (_isTucked)
                    {
                        // Mouse touched top edge at the notch position -> Untuck into compact state
                        if (isAtTopEdge)
                        {
                            Untuck();
                        }
                    }
                    else
                    {
                        // Island is currently down. Wait after maximizing or volume adjustment before tucking into bezel
                        if (!isOverIsland && !isAtTopEdge)
                        {
                            if (!_isVolumeHudActive &&
                                (now - _lastVolumeChangeTime).TotalMilliseconds > 4000 &&
                                (now - _maximizedAppStartTime).TotalMilliseconds > 2800 &&
                                (now - _lastMouseOverIslandTime).TotalMilliseconds > 2200 &&
                                (now - _lastTopHoverTime).TotalMilliseconds > 2200)
                            {
                                TuckAway();
                            }
                        }
                    }
                }
                else
                {
                    _wasMaximized = false;

                    // No maximized window blocking tabs (Desktop, normal size window, etc.)
                    if (_isTucked)
                    {
                        Untuck();
                    }
                }
            }
            catch { }
        }

        private bool IsWindowMaximizedApp(IntPtr fg, IntPtr myHwnd)
        {
            if (fg == IntPtr.Zero || fg == myHwnd)
            {
                return _lastMaximizedState;
            }

            var sb = new System.Text.StringBuilder(64);
            GetClassName(fg, sb, 64);
            string cls = sb.ToString();

            // Shell & Desktop are never treated as maximized apps
            if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd")
            {
                _lastMaximizedState = false;
                return false;
            }

            var wp = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
            if (GetWindowPlacement(fg, ref wp))
            {
                if (wp.showCmd == SW_SHOWMAXIMIZED)
                {
                    _lastMaximizedState = true;
                    return true;
                }
            }

            // Also check for borderless fullscreen apps
            if (GetWindowRect(fg, out RECT_API r))
            {
                int w = r.right - r.left;
                int h = r.bottom - r.top;
                if (r.left <= 0 && r.top <= 0 && w >= (int)SystemParameters.PrimaryScreenWidth && h >= (int)SystemParameters.PrimaryScreenHeight - 40)
                {
                    _lastMaximizedState = true;
                    return true;
                }
            }

            _lastMaximizedState = false;
            return false;
        }

        private void TuckAway()
        {
            if (_isTucked) return;

            if (_state == IslandState.Expanded)
            {
                GoCompact();
            }

            _isTucked = true;
            UpdateCompactTimerBubble();

            // Tavana tam kaynaklı (Y = 0): Üst çerçeveden asla ayrılmaz, sıfır boşluk!
            IslandTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            IslandTranslate.Y = 0;

            var duration = TimeSpan.FromMilliseconds(260);
            var shrinkEase = new CubicEase { EasingMode = EasingMode.EaseIn };

            // 1. Dikey Yükseklik Azalması (ScaleY: 1.0 -> 0.0 doğrudan tavana çekilir)
            var scaleYAnim = new DoubleAnimation(1.0, 0.0, duration)
            {
                EasingFunction = shrinkEase
            };

            // 2. Yatay Büzülme (ScaleX: 1.0 -> 0.15 damla gibi merkeze büzülür)
            var scaleXAnim = new DoubleAnimation(1.0, 0.15, duration)
            {
                EasingFunction = shrinkEase
            };

            // 3. Opacity (tavana çekilirken sonlara doğru tamamen kaybolur)
            var fadeAnim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = shrinkEase
            };

            fadeAnim.Completed += (_, _) =>
            {
                if (_isTucked)
                {
                    Island.IsHitTestVisible = false;
                }
            };

            IslandScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim, HandoffBehavior.SnapshotAndReplace);
            IslandScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim, HandoffBehavior.SnapshotAndReplace);
            Island.BeginAnimation(OpacityProperty, fadeAnim, HandoffBehavior.SnapshotAndReplace);
        }

        private void Untuck()
        {
            if (!_isTucked) return;
            _isTucked = false;
            UpdateCompactTimerBubble();

            Island.IsHitTestVisible = true;

            // Tavana tam kaynaklı (Y = 0): Boşluksuz tavandan aşağı damlar
            IslandTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            IslandTranslate.Y = 0;

            var duration = TimeSpan.FromMilliseconds(340);
            var dropEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.20 };

            // 1. Dikey Yükseklik Açılması (Tavandan aşağı 0.0 -> 1.0 dökülür, tatlı yaylanmayla oturur)
            var scaleYAnim = new DoubleAnimation(0.0, 1.0, duration)
            {
                EasingFunction = dropEase
            };

            // 2. Yatay Genişleme (0.20 damladan 1.0'a açılır)
            var scaleXAnim = new DoubleAnimation(0.20, 1.0, duration)
            {
                EasingFunction = dropEase
            };

            // 3. Opacity (hızla belirir)
            var fadeAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(160))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            IslandScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim, HandoffBehavior.SnapshotAndReplace);
            IslandScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim, HandoffBehavior.SnapshotAndReplace);
            Island.BeginAnimation(OpacityProperty, fadeAnim, HandoffBehavior.SnapshotAndReplace);
        }
        #endregion

        #region Mouse
        private void Island_MouseEnter(object sender, MouseEventArgs e)
        {
            if (_isTucked) Untuck();
            if (Island.Opacity < 1.0)
            {
                Island.Opacity = 1.0;
                Island.IsHitTestVisible = true;
            }
            _lastMouseOverIslandTime = DateTime.UtcNow;
            _collapseTimer.Stop();
            if (_state == IslandState.Compact) GoExpanded();
        }

        private void Island_MouseLeave(object sender, MouseEventArgs e)
        {
            _lastMouseOverIslandTime = DateTime.UtcNow;
            if (!_isPinned && _state == IslandState.Expanded)
            {
                _collapseTimer.Stop();
                _collapseTimer.Start();
            }
        }

        private void Island_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_state != IslandState.Expanded) GoExpanded();
        }
        #endregion

        #region Media & Real-Time Continuous Progress
        #region Dynamic Compact Size & Element Visibility
        private double CalculateCompactWidth()
        {
            var s = SettingsManager.Current;
            double leftWidth = 0;
            bool hasLeft = false;

            if (s.CompactShowClock)
            {
                leftWidth += 38;
                hasLeft = true;
            }
            if (s.CompactShowDate)
            {
                leftWidth += (hasLeft ? 8 : 0) + 44;
                hasLeft = true;
            }
            if (s.CompactShowWeather)
            {
                leftWidth += (hasLeft ? 8 : 0) + 40;
                hasLeft = true;
            }
            if (s.CompactShowShelfPill && _shelfItems.Count > 0)
            {
                leftWidth += (hasLeft ? 8 : 0) + 36;
                hasLeft = true;
            }

            double rightWidth = 0;
            bool hasRight = false;

            if (_privacyMonitor != null && (_privacyMonitor.IsCameraActive || _privacyMonitor.IsMicrophoneActive))
            {
                rightWidth += 18;
                hasRight = true;
            }

            if (s.CompactShowBattery)
            {
                rightWidth += (hasRight ? 6 : 0) + 62;
                hasRight = true;
            }

            double spacing = (hasLeft && hasRight) ? 32 : 18;
            double total = 28 + leftWidth + spacing + rightWidth; // 28 is left 14 + right 14 padding

            return Math.Clamp(Math.Max(160, total), 150, 320);
        }

        private double GetCompactWidth()
        {
            if (_hasMedia)
            {
                double baseMediaW = 204;
                if (SettingsManager.Current.CompactShowShelfPill && _shelfItems.Count > 0)
                    baseMediaW += 36;
                return baseMediaW;
            }
            return CalculateCompactWidth();
        }

        private void ApplyCompactElementsVisibility()
        {
            var s = SettingsManager.Current;
            CompactClockText.Visibility = s.CompactShowClock ? Visibility.Visible : Visibility.Collapsed;
            CompactDateText.Visibility = s.CompactShowDate ? Visibility.Visible : Visibility.Collapsed;
            CompactWeatherPill.Visibility = s.CompactShowWeather ? Visibility.Visible : Visibility.Collapsed;

            bool showShelf = s.CompactShowShelfPill && _shelfItems.Count > 0;
            CompactShelfIdlePill.Visibility = showShelf ? Visibility.Visible : Visibility.Collapsed;
            CompactShelfMediaPill.Visibility = showShelf ? Visibility.Visible : Visibility.Collapsed;

            UpdateClock();
            UpdateBattery();

            double compactW = GetCompactWidth();
            CompactView.Width = compactW;

            if (_state == IslandState.Compact)
            {
                MorphNotch(compactW, 34, 16, 22, TimeSpan.FromMilliseconds(280), ExpandEase);
            }
        }
        #endregion

        private void UpdateClock()
        {
            var now = DateTime.Now;
            string t = now.ToString("HH:mm");
            if (CompactClockText.Text != t)
            {
                CompactClockText.Text = t;
            }

            string d = now.ToString("MMM d", new CultureInfo("en-US"));
            if (CompactDateText.Text != d)
            {
                CompactDateText.Text = d;
            }
        }

        #region Compact Fluid Transitions (Idle Clock <-> Media)
        private void PulseNotchBounce(double targetW)
        {
            if (_state != IslandState.Compact) return;

            // Phase 1: Quick organic stretch
            _startW = _curW; _startH = _curH; _startR = _curR; _startF = _curF;
            _targetW = targetW; _targetH = 34.5; _targetR = 16; _targetF = 23;

            var stretchAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(160))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            stretchAnim.Completed += (_, _) =>
            {
                if (_state != IslandState.Compact) return;
                // Phase 2: Settle back to computed compact size with Apple back bounce
                _startW = _curW; _startH = _curH; _startR = _curR; _startF = _curF;
                _targetW = GetCompactWidth(); _targetH = 34; _targetR = 16; _targetF = 22;

                var settleAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(320))
                {
                    EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 }
                };
                BeginAnimation(MorphProgressProperty, settleAnim, HandoffBehavior.SnapshotAndReplace);
            };

            BeginAnimation(MorphProgressProperty, stretchAnim, HandoffBehavior.SnapshotAndReplace);
        }

        private void PlayAppleMusicGrabAnimation()
        {
            if (_state != IslandState.Compact)
            {
                CompactIdleGrid.Visibility = Visibility.Collapsed;
                CompactIdleGrid.Opacity = 0;
                CompactMediaGrid.Visibility = Visibility.Visible;
                CompactMediaGrid.Opacity = 1;
                CompactMediaScale.ScaleX = 1;
                CompactMediaScale.ScaleY = 1;
                CompactMediaGrid.Effect = null;
                return;
            }

            // Phase 1: Apple Dynamic Island Plump Grab (Notch swells to 252x42 to "engulf" the music)
            _startW = _curW; _startH = _curH; _startR = _curR; _startF = _curF;
            _targetW = 252; _targetH = 42; _targetR = 18; _targetF = 24;

            var grabStretchAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(190))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            grabStretchAnim.Completed += (_, _) =>
            {
                if (_state != IslandState.Compact) return;

                // Phase 2: Elastic Apple Spring Snap-Back (settles back to compact media size)
                _startW = _curW; _startH = _curH; _startR = _curR; _startF = _curF;
                _targetW = GetCompactWidth(); _targetH = 34; _targetR = 16; _targetF = 22;

                var settleAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(380))
                {
                    EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.38 }
                };
                BeginAnimation(MorphProgressProperty, settleAnim, HandoffBehavior.SnapshotAndReplace);
            };

            BeginAnimation(MorphProgressProperty, grabStretchAnim, HandoffBehavior.SnapshotAndReplace);

            // Animate Idle Out (Clock + Battery with smooth blur)
            var idleBlur = new BlurEffect { Radius = 0, RenderingBias = RenderingBias.Performance };
            CompactIdleGrid.Effect = idleBlur;
            var blurOut = new DoubleAnimation(14, TimeSpan.FromMilliseconds(130)) { EasingFunction = FadeEase };
            idleBlur.BeginAnimation(BlurEffect.RadiusProperty, blurOut, HandoffBehavior.SnapshotAndReplace);

            var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(130)) { EasingFunction = FadeEase };
            fadeOut.Completed += (_, _) =>
            {
                CompactIdleGrid.Visibility = Visibility.Collapsed;
                CompactIdleGrid.Effect = null;
            };
            CompactIdleGrid.BeginAnimation(OpacityProperty, fadeOut, HandoffBehavior.SnapshotAndReplace);

            var scaleOut = new DoubleAnimation(0.82, TimeSpan.FromMilliseconds(130)) { EasingFunction = FadeEase };
            CompactIdleScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleOut, HandoffBehavior.SnapshotAndReplace);
            CompactIdleScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleOut, HandoffBehavior.SnapshotAndReplace);

            // Animate Media In (Album Art + Marquee Title + Equalizer Waveform)
            CompactMediaGrid.Visibility = Visibility.Visible;
            CompactMediaGrid.Opacity = 0;
            CompactMediaScale.ScaleX = 0.78;
            CompactMediaScale.ScaleY = 0.78;

            var mediaBlur = new BlurEffect { Radius = 14, RenderingBias = RenderingBias.Performance };
            CompactMediaGrid.Effect = mediaBlur;
            var blurIn = new DoubleAnimation(0, TimeSpan.FromMilliseconds(280)) { EasingFunction = FadeEase };
            blurIn.Completed += (_, _) =>
            {
                CompactMediaGrid.Effect = null;
            };
            mediaBlur.BeginAnimation(BlurEffect.RadiusProperty, blurIn, HandoffBehavior.SnapshotAndReplace);

            var fadeIn = new DoubleAnimation(1, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = FadeEase,
                BeginTime = TimeSpan.FromMilliseconds(40)
            };
            CompactMediaGrid.BeginAnimation(OpacityProperty, fadeIn, HandoffBehavior.SnapshotAndReplace);

            // Spring Pop in Media Scale
            var popEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.36 };
            var scaleIn = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(380))
            {
                EasingFunction = popEase,
                BeginTime = TimeSpan.FromMilliseconds(30)
            };
            CompactMediaScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleIn, HandoffBehavior.SnapshotAndReplace);
            CompactMediaScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleIn, HandoffBehavior.SnapshotAndReplace);

            // Album Art spring pop
            if (CompactThumbScale != null)
            {
                var thumbPop = new DoubleAnimation(0.60, 1.0, TimeSpan.FromMilliseconds(380))
                {
                    EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.44 },
                    BeginTime = TimeSpan.FromMilliseconds(50)
                };
                CompactThumbScale.BeginAnimation(ScaleTransform.ScaleXProperty, thumbPop, HandoffBehavior.SnapshotAndReplace);
                CompactThumbScale.BeginAnimation(ScaleTransform.ScaleYProperty, thumbPop, HandoffBehavior.SnapshotAndReplace);
            }
        }

        private void SwitchToCompactMedia(bool animated)
        {
            if (!animated || _state != IslandState.Compact)
            {
                CompactIdleGrid.Visibility = Visibility.Collapsed;
                CompactIdleGrid.Opacity = 0;
                CompactMediaGrid.Visibility = Visibility.Visible;
                CompactMediaGrid.Opacity = 1;
                CompactMediaScale.ScaleX = 1;
                CompactMediaScale.ScaleY = 1;
                CompactMediaGrid.Effect = null;
                return;
            }

            PlayAppleMusicGrabAnimation();
        }

        private void SwitchToCompactIdle(bool animated)
        {
            UpdateClock();
            UpdateBattery();

            if (!animated || _state != IslandState.Compact)
            {
                CompactMediaGrid.Visibility = Visibility.Collapsed;
                CompactMediaGrid.Opacity = 0;
                CompactIdleGrid.Visibility = Visibility.Visible;
                CompactIdleGrid.Opacity = 1;
                CompactIdleScale.ScaleX = 1;
                CompactIdleScale.ScaleY = 1;
                CompactIdleGrid.Effect = null;
                return;
            }

            PulseNotchBounce(192);

            // Animate Media Out
            var mediaBlur = new BlurEffect { Radius = 0, RenderingBias = RenderingBias.Performance };
            CompactMediaGrid.Effect = mediaBlur;
            var blurOut = new DoubleAnimation(12, TimeSpan.FromMilliseconds(150)) { EasingFunction = FadeEase };
            mediaBlur.BeginAnimation(BlurEffect.RadiusProperty, blurOut, HandoffBehavior.SnapshotAndReplace);

            var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150)) { EasingFunction = FadeEase };
            fadeOut.Completed += (_, _) =>
            {
                CompactMediaGrid.Visibility = Visibility.Collapsed;
                CompactMediaGrid.Effect = null;
            };
            CompactMediaGrid.BeginAnimation(OpacityProperty, fadeOut, HandoffBehavior.SnapshotAndReplace);

            var scaleOut = new DoubleAnimation(0.86, TimeSpan.FromMilliseconds(150)) { EasingFunction = FadeEase };
            CompactMediaScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleOut, HandoffBehavior.SnapshotAndReplace);
            CompactMediaScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleOut, HandoffBehavior.SnapshotAndReplace);

            // Animate Idle In (Clock + Battery)
            CompactIdleGrid.Visibility = Visibility.Visible;
            CompactIdleGrid.Opacity = 0;
            CompactIdleScale.ScaleX = 0.86;
            CompactIdleScale.ScaleY = 0.86;

            var idleBlur = new BlurEffect { Radius = 14, RenderingBias = RenderingBias.Performance };
            CompactIdleGrid.Effect = idleBlur;
            var blurIn = new DoubleAnimation(0, TimeSpan.FromMilliseconds(320)) { EasingFunction = FadeEase };
            blurIn.Completed += (_, _) =>
            {
                CompactIdleGrid.Effect = null;
            };
            idleBlur.BeginAnimation(BlurEffect.RadiusProperty, blurIn, HandoffBehavior.SnapshotAndReplace);

            var fadeIn = new DoubleAnimation(1, TimeSpan.FromMilliseconds(260))
            {
                EasingFunction = FadeEase,
                BeginTime = TimeSpan.FromMilliseconds(40)
            };
            CompactIdleGrid.BeginAnimation(OpacityProperty, fadeIn, HandoffBehavior.SnapshotAndReplace);

            var popEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.24 };
            var scaleIn = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(340))
            {
                EasingFunction = popEase,
                BeginTime = TimeSpan.FromMilliseconds(40)
            };
            CompactIdleScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleIn, HandoffBehavior.SnapshotAndReplace);
            CompactIdleScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleIn, HandoffBehavior.SnapshotAndReplace);
        }
        #endregion

        private void MediaManager_MediaStateChanged(object? sender, MediaStateChangedEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                bool prevHasMedia = _hasMedia;
                bool prevIsPlaying = _isPlaying;
                _isPlaying = e.IsPlaying;
                _hasMedia = e.HasMedia;

                // Sync timeline baseline
                _currentPosition = e.Position;
                _totalDuration = e.Duration;
                _lastPositionTime = DateTime.UtcNow;

                if (e.HasMedia)
                {
                    string compactStr = $"{e.Title} • {e.Artist}";
                    SetText(CompactTitleText, compactStr);
                    SetText(ExpandedTitleText, e.Title);
                    SetText(ExpandedArtistText, e.Artist);

                    ApplyCompactMarquee(CompactTitleText, CompactTitleTransform, CompactTitleContainer, 115);
                    ApplyMarquee(ExpandedTitleText, ExpandedTitleTransform, 216);

                    // Müzik daha önce yokken yeni mi yüklendi/başlatıldı?
                    bool mediaJustLoaded = !prevHasMedia && e.HasMedia;

                    SetMediaViewMode(active: true, animated: mediaJustLoaded);

                    if (mediaJustLoaded)
                    {
                        // Ada gizliyse (tuck / tam ekran vb.) derhal görünür yap ve müziği yakala
                        if (_isTucked)
                        {
                            Untuck();
                        }

                        // Apple Dynamic Island: Hafif büyüyüp müziği içine çeken organik kapma efekti
                        PlayAppleMusicGrabAnimation();
                    }
                    else if (CompactMediaGrid.Visibility != Visibility.Visible && _state == IslandState.Compact)
                    {
                        SwitchToCompactMedia(animated: false);
                    }
                }
                else
                {
                    UpdateClock();
                    ExpandedTitleContainer.OpacityMask = null;

                    bool mediaJustClosed = prevHasMedia && !e.HasMedia;
                    SetMediaViewMode(active: false, animated: mediaJustClosed);

                    if (mediaJustClosed)
                    {
                        SwitchToCompactIdle(animated: true);
                    }
                    else if (CompactIdleGrid.Visibility != Visibility.Visible)
                    {
                        SwitchToCompactIdle(animated: false);
                    }
                }

                var playIcon = _isPlaying ? PauseGeometry : PlayGeometry;
                if (!ReferenceEquals(PlayPauseIcon.Data, playIcon)) PlayPauseIcon.Data = playIcon;

                // Album Art via ImageBrush (Guarantees true anti-aliased rounded corners)
                if (!ReferenceEquals(_currentThumb, e.Thumbnail))
                {
                    _currentThumb = e.Thumbnail;
                    CompactThumbBrush.ImageSource = e.Thumbnail;
                    ExpandedThumbBrush.ImageSource = e.Thumbnail;
                }

                bool hasThumb = e.Thumbnail != null;
                CompactDefaultIcon.Visibility = e.HasMedia && !hasThumb ? Visibility.Visible : Visibility.Collapsed;
                ExpandedDefaultIcon.Visibility = hasThumb ? Visibility.Collapsed : Visibility.Visible;
                ExpandedIdleThumbBadge.Visibility = e.HasMedia && hasThumb ? Visibility.Collapsed : Visibility.Visible;

                UpdateProgressDisplay();
                AnimateArtworkPlaybackState(_isPlaying);

                if (_isPlaying)
                {
                    if (!_waveTimer.IsEnabled) _waveTimer.Start();
                    if (!_progressTimer.IsEnabled) _progressTimer.Start();
                }
                else
                {
                    _waveTimer.Stop();
                    _progressTimer.Stop();
                    AnimateWave(Wave1, 0.3); AnimateWave(Wave2, 0.3);
                    AnimateWave(Wave3, 0.3); AnimateWave(Wave4, 0.3);
                }
            });
        }

        private void ProgressTimer_Tick(object? sender, EventArgs e)
        {
            if (_isPlaying && _totalDuration.TotalSeconds > 0)
            {
                UpdateProgressDisplay();
            }
        }

        private void UpdateProgressDisplay()
        {
            if (_isDraggingProgress) return;

            if (_totalDuration.TotalSeconds > 0)
            {
                double elapsed = _isPlaying ? (DateTime.UtcNow - _lastPositionTime).TotalSeconds : 0;
                double curSec = Math.Clamp(_currentPosition.TotalSeconds + elapsed, 0, _totalDuration.TotalSeconds);

                TrackProgressScale.ScaleX = curSec / _totalDuration.TotalSeconds;
                SetText(TrackTimeCurrent, Fmt(TimeSpan.FromSeconds(curSec)));
                SetText(TrackTimeTotal, Fmt(_totalDuration));
            }
            else
            {
                TrackProgressScale.ScaleX = 0;
                SetText(TrackTimeCurrent, "0:00");
                SetText(TrackTimeTotal, "0:00");
            }
        }

        #region Interactive Seek Bar
        private void TrackProgress_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_totalDuration.TotalSeconds <= 0) return;
            _isDraggingProgress = true;
            TrackProgressContainer.CaptureMouse();
            UpdateProgressFromMouse(e.GetPosition(TrackProgressContainer).X);
        }

        private void TrackProgress_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDraggingProgress || _totalDuration.TotalSeconds <= 0) return;
            UpdateProgressFromMouse(e.GetPosition(TrackProgressContainer).X);
        }

        private void TrackProgress_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDraggingProgress) return;
            _isDraggingProgress = false;
            TrackProgressContainer.ReleaseMouseCapture();

            if (_totalDuration.TotalSeconds <= 0) return;
            double width = TrackProgressContainer.ActualWidth > 0 ? TrackProgressContainer.ActualWidth : 204.0;
            double ratio = Math.Clamp(e.GetPosition(TrackProgressContainer).X / width, 0.0, 1.0);
            var targetTime = TimeSpan.FromSeconds(ratio * _totalDuration.TotalSeconds);
            _currentPosition = targetTime;
            _lastPositionTime = DateTime.UtcNow;
            _ = _mediaManager.SeekAsync(targetTime);
        }

        private void UpdateProgressFromMouse(double mouseX)
        {
            double width = TrackProgressContainer.ActualWidth > 0 ? TrackProgressContainer.ActualWidth : 204.0;
            double ratio = Math.Clamp(mouseX / width, 0.0, 1.0);
            TrackProgressScale.ScaleX = ratio;
            var cur = TimeSpan.FromSeconds(ratio * _totalDuration.TotalSeconds);
            SetText(TrackTimeCurrent, Fmt(cur));
        }
        #endregion

        #region Privacy Indicators (Apple Camera & Microphone Dots 🟢🟠)
        private void PrivacyMonitor_PrivacyStatusChanged(object? sender, PrivacyChangedEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                UpdatePrivacyDots(e.IsMicrophoneActive, e.IsCameraActive);
            });
        }

        private void UpdatePrivacyDots(bool micActive, bool camActive)
        {
            var micVis = micActive ? Visibility.Visible : Visibility.Collapsed;
            var camVis = camActive ? Visibility.Visible : Visibility.Collapsed;
            var panelVis = (micActive || camActive) ? Visibility.Visible : Visibility.Collapsed;

            PrivacyMicIdleDot.Visibility = micVis;
            PrivacyCamIdleDot.Visibility = camVis;
            PrivacyIdlePanel.Visibility = panelVis;

            PrivacyMicMediaDot.Visibility = micVis;
            PrivacyCamMediaDot.Visibility = camVis;
            PrivacyMediaPanel.Visibility = panelVis;
        }
        #endregion

        private static void SetText(System.Windows.Controls.TextBlock tb, string text)
        {
            if (tb.Text != text) tb.Text = text;
        }

        private static string Fmt(TimeSpan t) => $"{(int)t.TotalMinutes}:{t.Seconds:D2}";

        private void WaveTimer_Tick(object? sender, EventArgs e)
        {
            if (!_isPlaying || _state != IslandState.Compact) return;
            AnimateWave(Wave1, 0.3 + _rand.NextDouble() * 0.6);
            AnimateWave(Wave2, 0.4 + _rand.NextDouble() * 0.6);
            AnimateWave(Wave3, 0.3 + _rand.NextDouble() * 0.6);
            AnimateWave(Wave4, 0.35 + _rand.NextDouble() * 0.65);
        }

        private static void AnimateWave(ScaleTransform st, double to)
        {
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(130)) { EasingFunction = FadeEase };
            st.BeginAnimation(ScaleTransform.ScaleYProperty, a, HandoffBehavior.SnapshotAndReplace);
        }
        #endregion

        #region Hardware-Accelerated Marquee with Soft Right-Side Dissolve
        private void ApplyCompactMarquee(System.Windows.Controls.TextBlock tb, TranslateTransform tt, System.Windows.Controls.Grid container, double containerWidth)
        {
            tt.BeginAnimation(TranslateTransform.XProperty, null);
            tt.X = 0;

            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double textWidth = tb.DesiredSize.Width;

            if (textWidth > containerWidth + 6)
            {
                // Only apply the dissolve mask when text actually overflows!
                var mask = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Colors.White, 0.0),
                        new GradientStop(Colors.White, 0.82),
                        new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
                    },
                    new Point(0, 0),
                    new Point(1, 0)
                );
                container.OpacityMask = mask;

                double overflow = textWidth - containerWidth + 14;
                double scrollSpeed = 22.0;
                double scrollDuration = overflow / scrollSpeed;

                var anim = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.0))));
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(-overflow, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.0 + scrollDuration))));
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(-overflow, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.8 + scrollDuration))));
                anim.KeyFrames.Add(new SplineDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.8 + scrollDuration)), new KeySpline(0.2, 0.0, 0.2, 1.0)));
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(5.6 + scrollDuration))));

                tt.BeginAnimation(TranslateTransform.XProperty, anim);
            }
            else
            {
                container.OpacityMask = null;
            }
        }

        private void ApplyMarquee(System.Windows.Controls.TextBlock tb, TranslateTransform tt, double containerWidth)
        {
            tt.BeginAnimation(TranslateTransform.XProperty, null);
            tt.X = 0;

            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double textWidth = tb.DesiredSize.Width;

            if (textWidth > containerWidth + 6)
            {
                // Soft right-side dissolve ONLY when text actually overflows!
                var mask = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Colors.White, 0.0),
                        new GradientStop(Colors.White, 0.88),
                        new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
                    },
                    new Point(0, 0),
                    new Point(1, 0)
                );
                ExpandedTitleContainer.OpacityMask = mask;

                double overflow = textWidth - containerWidth + 18;
                double scrollSpeed = 24.0; // Steady Apple reading pace
                double scrollDuration = overflow / scrollSpeed;

                var anim = new DoubleAnimationUsingKeyFrames
                {
                    RepeatBehavior = RepeatBehavior.Forever
                };

                // 1. Initial 2.2s pause at start (first words are 100% readable)
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.2))));

                // 2. Smooth linear scroll to end
                TimeSpan scrollEnd = TimeSpan.FromSeconds(2.2 + scrollDuration);
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(-overflow, KeyTime.FromTimeSpan(scrollEnd)));

                // 3. 2.0s pause at the end (final words are 100% readable)
                TimeSpan pauseEnd = scrollEnd + TimeSpan.FromSeconds(2.0);
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(-overflow, KeyTime.FromTimeSpan(pauseEnd)));

                // 4. Smooth cubic return back to start (1.2s)
                TimeSpan returnEnd = pauseEnd + TimeSpan.FromMilliseconds(1200);
                anim.KeyFrames.Add(new SplineDoubleKeyFrame(0, KeyTime.FromTimeSpan(returnEnd),
                    new KeySpline(0.2, 0.0, 0.2, 1.0)));

                // 5. Short pause before restart (0.8s)
                TimeSpan loopEnd = returnEnd + TimeSpan.FromMilliseconds(800);
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(loopEnd)));

                // Direct hardware animation (100% reliable)
                tt.BeginAnimation(TranslateTransform.XProperty, anim);
            }
            else
            {
                // Short text: NO mask! 100% crisp and readable to the very last character!
                ExpandedTitleContainer.OpacityMask = null;
            }
        }

        private void AnimateArtworkPlaybackState(bool isPlaying)
        {
            double targetScale = isPlaying ? 1.0 : 0.84;
            double targetOpacity = isPlaying ? 1.0 : 0.88;
            int durationMs = isPlaying ? 450 : 380;

            // Apple iOS physics spring when playing, smooth settle when paused
            var ease = isPlaying
                ? (IEasingFunction)new BackEase { Amplitude = 0.28, EasingMode = EasingMode.EaseOut }
                : new CubicEase { EasingMode = EasingMode.EaseOut };

            var animX = new DoubleAnimation(targetScale, TimeSpan.FromMilliseconds(durationMs)) { EasingFunction = ease };
            var animY = new DoubleAnimation(targetScale, TimeSpan.FromMilliseconds(durationMs)) { EasingFunction = ease };
            var animOp = new DoubleAnimation(targetOpacity, TimeSpan.FromMilliseconds(durationMs)) { EasingFunction = ease };

            ExpandedThumbScale.BeginAnimation(ScaleTransform.ScaleXProperty, animX);
            ExpandedThumbScale.BeginAnimation(ScaleTransform.ScaleYProperty, animY);
            ExpandedThumbBorder.BeginAnimation(OpacityProperty, animOp);
        }
        #endregion

        #region Actions, Tabs & In-Notch Settings Navigation
        private async void PlayPauseButton_Click(object sender, RoutedEventArgs e) => await _mediaManager.TogglePlayPauseAsync();
        private async void PrevButton_Click(object sender, RoutedEventArgs e) => await _mediaManager.PreviousAsync();
        private async void NextButton_Click(object sender, RoutedEventArgs e) => await _mediaManager.NextAsync();

        #region Idle Music Apps Launcher & Dynamic Apple Blur Transition
        private bool? _isMediaViewActiveMode = null;

        private void CheckInstalledMusicApps()
        {
            try
            {
                bool hasSpotify = false;
                try
                {
                    hasSpotify = (Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("spotify") != null) ||
                                 File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Spotify", "Spotify.exe")) ||
                                 File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "Spotify.exe"));
                }
                catch { }

                LaunchSpotifyBtn.Visibility = hasSpotify ? Visibility.Visible : Visibility.Collapsed;

                bool hasAppleMusic = false;
                try
                {
                    hasAppleMusic = (Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("applemusic") != null);
                }
                catch { }

                LaunchAppleMusicBtn.Visibility = hasAppleMusic ? Visibility.Visible : Visibility.Collapsed;

                if (hasAppleMusic && hasSpotify)
                {
                    LaunchSpotifyBtn.Width = 64;
                    LaunchYouTubeBtn.Width = 64;
                    LaunchAppleMusicBtn.Width = 64;
                }
                else
                {
                    LaunchSpotifyBtn.Width = 98;
                    LaunchYouTubeBtn.Width = 98;
                }
            }
            catch { }
        }

        private void LauncherBtn_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is Border border && border.RenderTransform is ScaleTransform st)
            {
                var anim = new DoubleAnimation(1.04, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
            }
        }

        private void LauncherBtn_MouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is Border border && border.RenderTransform is ScaleTransform st)
            {
                var anim = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220))
                {
                    EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
            }
        }

        private void LaunchSpotify_Click(object sender, MouseButtonEventArgs e)
        {
            AnimateButtonPress(sender as Border, () => LaunchMusicAppOrUrl("spotify:"));
        }

        private void LaunchYouTube_Click(object sender, MouseButtonEventArgs e)
        {
            AnimateButtonPress(sender as Border, () => LaunchMusicAppOrUrl("https://www.youtube.com"));
        }

        private void LaunchAppleMusic_Click(object sender, MouseButtonEventArgs e)
        {
            AnimateButtonPress(sender as Border, () => LaunchMusicAppOrUrl("applemusic:"));
        }

        private static void AnimateButtonPress(Border? border, Action afterPress)
        {
            if (border != null && border.RenderTransform is ScaleTransform st)
            {
                var pressAnim = new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(100))
                {
                    EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                };
                pressAnim.Completed += (_, _) =>
                {
                    var releaseAnim = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220))
                    {
                        EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 }
                    };
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, releaseAnim);
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, releaseAnim);
                    afterPress();
                };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, pressAnim);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, pressAnim);
            }
            else
            {
                afterPress();
            }
        }

        private static void LaunchMusicAppOrUrl(string target)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = target,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void SetMediaViewMode(bool active, bool animated)
        {
            if (_isMediaViewActiveMode == active) return;
            _isMediaViewActiveMode = active;

            if (active)
            {
                // Transition TO Active Player Controls
                if (animated && _state == IslandState.Expanded)
                {
                    // 1. Blur out Idle Launcher
                    var blurOut = new BlurEffect { Radius = 0.0 };
                    IdleMusicLauncher.Effect = blurOut;
                    var blurOutAnim = new DoubleAnimation(0.0, 16.0, TimeSpan.FromMilliseconds(280))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                    };
                    var fadeOutAnim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(240))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                    };
                    var slideOutAnim = new DoubleAnimation(0.0, -8.0, TimeSpan.FromMilliseconds(280))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                    };

                    fadeOutAnim.Completed += (_, _) =>
                    {
                        IdleMusicLauncher.Visibility = Visibility.Collapsed;
                        IdleMusicLauncher.Effect = null;
                        IdleLauncherTransform.Y = 0;
                    };

                    blurOut.BeginAnimation(BlurEffect.RadiusProperty, blurOutAnim);
                    IdleMusicLauncher.BeginAnimation(UIElement.OpacityProperty, fadeOutAnim);
                    IdleLauncherTransform.BeginAnimation(TranslateTransform.YProperty, slideOutAnim);

                    // 2. Blur in Active Player Controls
                    ActivePlayerControlsView.Visibility = Visibility.Visible;
                    var blurIn = new BlurEffect { Radius = 16.0 };
                    ActivePlayerControlsView.Effect = blurIn;
                    var blurInAnim = new DoubleAnimation(16.0, 0.0, TimeSpan.FromMilliseconds(420))
                    {
                        EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                    };
                    var fadeInAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(380))
                    {
                        EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                    };
                    var slideInAnim = new DoubleAnimation(8.0, 0.0, TimeSpan.FromMilliseconds(420))
                    {
                        EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.2 }
                    };

                    fadeInAnim.Completed += (_, _) =>
                    {
                        ActivePlayerControlsView.Effect = null;
                    };

                    blurIn.BeginAnimation(BlurEffect.RadiusProperty, blurInAnim);
                    ActivePlayerControlsView.BeginAnimation(UIElement.OpacityProperty, fadeInAnim);
                    ActiveControlsTransform.BeginAnimation(TranslateTransform.YProperty, slideInAnim);

                    // 3. Thumb spring scale pop
                    var thumbAnim = new DoubleAnimation(0.9, 1.0, TimeSpan.FromMilliseconds(450))
                    {
                        EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 }
                    };
                    ExpandedThumbScale.BeginAnimation(ScaleTransform.ScaleXProperty, thumbAnim);
                    ExpandedThumbScale.BeginAnimation(ScaleTransform.ScaleYProperty, thumbAnim);
                }
                else
                {
                    IdleMusicLauncher.Visibility = Visibility.Collapsed;
                    IdleMusicLauncher.Opacity = 0;
                    IdleMusicLauncher.Effect = null;

                    ActivePlayerControlsView.Visibility = Visibility.Visible;
                    ActivePlayerControlsView.Opacity = 1;
                    ActivePlayerControlsView.Effect = null;
                }

                ExpandedIdleThumbBadge.Visibility = Visibility.Collapsed;
            }
            else
            {
                // Transition TO Idle Music Apps Launcher
                SetText(ExpandedTitleText, "Play Music");
                SetText(ExpandedArtistText, "Choose an app to start listening");
                ExpandedTitleContainer.OpacityMask = null;

                if (animated && _state == IslandState.Expanded)
                {
                    // 1. Blur out Active Controls
                    var blurOut = new BlurEffect { Radius = 0.0 };
                    ActivePlayerControlsView.Effect = blurOut;
                    var blurOutAnim = new DoubleAnimation(0.0, 14.0, TimeSpan.FromMilliseconds(240))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                    };
                    var fadeOutAnim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(200))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                    };
                    var slideOutAnim = new DoubleAnimation(0.0, 8.0, TimeSpan.FromMilliseconds(240))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                    };

                    fadeOutAnim.Completed += (_, _) =>
                    {
                        ActivePlayerControlsView.Visibility = Visibility.Collapsed;
                        ActivePlayerControlsView.Effect = null;
                        ActiveControlsTransform.Y = 0;
                    };

                    blurOut.BeginAnimation(BlurEffect.RadiusProperty, blurOutAnim);
                    ActivePlayerControlsView.BeginAnimation(UIElement.OpacityProperty, fadeOutAnim);
                    ActiveControlsTransform.BeginAnimation(TranslateTransform.YProperty, slideOutAnim);

                    // 2. Blur in Idle Launcher
                    IdleMusicLauncher.Visibility = Visibility.Visible;
                    var blurIn = new BlurEffect { Radius = 14.0 };
                    IdleMusicLauncher.Effect = blurIn;
                    var blurInAnim = new DoubleAnimation(14.0, 0.0, TimeSpan.FromMilliseconds(400))
                    {
                        EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                    };
                    var fadeInAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(350))
                    {
                        EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                    };
                    var slideInAnim = new DoubleAnimation(-8.0, 0.0, TimeSpan.FromMilliseconds(400))
                    {
                        EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                    };

                    fadeInAnim.Completed += (_, _) =>
                    {
                        IdleMusicLauncher.Effect = null;
                    };

                    blurIn.BeginAnimation(BlurEffect.RadiusProperty, blurInAnim);
                    IdleMusicLauncher.BeginAnimation(UIElement.OpacityProperty, fadeInAnim);
                    IdleLauncherTransform.BeginAnimation(TranslateTransform.YProperty, slideInAnim);
                }
                else
                {
                    ActivePlayerControlsView.Visibility = Visibility.Collapsed;
                    ActivePlayerControlsView.Opacity = 0;
                    ActivePlayerControlsView.Effect = null;

                    IdleMusicLauncher.Visibility = Visibility.Visible;
                    IdleMusicLauncher.Opacity = 1;
                    IdleMusicLauncher.Effect = null;
                }

                ExpandedIdleThumbBadge.Visibility = Visibility.Visible;
            }
        }
        #endregion

        #region Segmented Tab Switching (Media vs Weather vs System vs Timer vs Calendar)
        private static readonly Brush InactiveTabText = Freeze(new SolidColorBrush(Color.FromRgb(126, 126, 134)));
        private static readonly Brush ActiveTabBg = Freeze(new SolidColorBrush(Color.FromArgb(36, 255, 255, 255)));

        private static void UpdateTabPill(Button btn, TextBlock tb, System.Windows.Shapes.Path icon, bool isActive)
        {
            btn.Background = isActive ? ActiveTabBg : Brushes.Transparent;
            tb.Visibility = isActive ? Visibility.Visible : Visibility.Collapsed;
            tb.Foreground = isActive ? Brushes.White : InactiveTabText;
            tb.FontWeight = isActive ? FontWeights.Bold : FontWeights.SemiBold;
            icon.Stroke = isActive ? Brushes.White : InactiveTabText;
        }

        private void SwitchToTab(ActiveTab newTab)
        {
            if (_currentTab == newTab) return;
            var oldTab = _currentTab;
            _currentTab = newTab;

            // Update Tab Button Styles & Adaptive Icons/Texts (Only Active Tab Shows Text + Pill)
            UpdateTabPill(TabMediaBtn, TabMediaText, TabMediaIcon, newTab == ActiveTab.Media);
            UpdateTabPill(TabF1Btn, TabF1Text, TabF1Icon, newTab == ActiveTab.F1);
            UpdateTabPill(TabWeatherBtn, TabWeatherText, TabWeatherIcon, newTab == ActiveTab.Weather);
            UpdateTabPill(TabSystemBtn, TabSystemText, TabSystemIcon, newTab == ActiveTab.System);
            UpdateTabPill(TabAgyBtn, TabAgyText, TabAgyIcon, newTab == ActiveTab.Antigravity);
            UpdateTabPill(TabTimerBtn, TabTimerText, TabTimerIcon, newTab == ActiveTab.Timer);
            UpdateTabPill(TabCalendarBtn, TabCalendarText, TabCalendarIcon, newTab == ActiveTab.Calendar);
            UpdateTabPill(TabClipboardBtn, TabClipboardText, TabClipboardIcon, newTab == ActiveTab.Clipboard);

            // Reset F1 sub-view and full lists if switching away
            if (newTab != ActiveTab.F1)
            {
                if (_isF1StandingsVisible)
                {
                    _isF1StandingsVisible = false;
                    F1ProgramView.Opacity = 1;
                    F1ProgramView.IsHitTestVisible = true;
                    F1ProgramTransform.X = 0;
                    F1StandingsView.Opacity = 0;
                    F1StandingsView.IsHitTestVisible = false;
                    F1StandingsTransform.X = 25;
                }

                if (_isF1FullStandingsOpen)
                {
                    _isF1FullStandingsOpen = false;
                    F1StandingsFullView.Visibility = Visibility.Collapsed;
                    F1StandingsTop3View.Visibility = Visibility.Visible;
                    F1ToggleAllStandingsText.Text = "View All";
                    F1ToggleAllStandingsIcon.Text = "📑";
                    F1StandingsSubtitleText.Text = " • Season Leaders";
                }

                if (_isF1FullPracticeOpen)
                {
                    _isF1FullPracticeOpen = false;
                    F1PracticeFullView.Visibility = Visibility.Collapsed;
                    F1PracticeTop3View.Visibility = Visibility.Visible;
                    F1ToggleAllPracticeText.Text = "View All";
                    F1ToggleAllPracticeIcon.Text = "📑";
                }
            }

            // Directional slide
            bool movingRight = newTab > oldTab;
            double outX = movingRight ? -45 : 45;
            double inX = movingRight ? 45 : -45;

            // Animate old tab out
            var (oldView, oldTransform) = GetTabView(oldTab);
            var slideOut = new DoubleAnimation(outX, TimeSpan.FromMilliseconds(220)) { EasingFunction = FadeEase };
            var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)) { EasingFunction = FadeEase };
            fadeOut.Completed += (_, _) =>
            {
                if (_currentTab != oldTab)
                {
                    oldView.Visibility = Visibility.Collapsed;
                }
            };
            oldTransform.BeginAnimation(TranslateTransform.XProperty, slideOut);
            oldView.BeginAnimation(OpacityProperty, fadeOut);
            oldView.IsHitTestVisible = false;

            // Animate new tab in
            var (newView, newTransform) = GetTabView(newTab);
            newView.Visibility = Visibility.Visible;
            newTransform.X = inX;
            var slideIn = new DoubleAnimation(0, TimeSpan.FromMilliseconds(240)) { EasingFunction = FadeEase };
            var fadeIn = new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)) { EasingFunction = FadeEase };
            newTransform.BeginAnimation(TranslateTransform.XProperty, slideIn);
            newView.BeginAnimation(OpacityProperty, fadeIn);
            newView.IsHitTestVisible = true;

            // Smoothly morph notch height for F1 / Calendar / Timer vs other tabs
            if (_state == IslandState.Expanded && !_isSettingsOpen)
            {
                double targetH = GetTabExpandedHeight(newTab);
                MorphNotch(440, targetH, 28, 26, TimeSpan.FromMilliseconds(380), ExpandEase);
            }

            if (newTab == ActiveTab.F1) _ = _f1Manager.RefreshDataAsync();
            else if (newTab == ActiveTab.Weather) _ = LoadWeatherAsync();
            else if (newTab == ActiveTab.System) UpdateSystemMetrics();
            else if (newTab == ActiveTab.Antigravity) _ = _agyManager.RefreshDataAsync();
            else if (newTab == ActiveTab.Calendar) GenerateMonthlyCalendar();
            else if (newTab == ActiveTab.Clipboard) UpdateClipboardUI();
        }

        private (UIElement View, TranslateTransform Transform) GetTabView(ActiveTab tab) => tab switch
        {
            ActiveTab.Media => (MediaTabView, MediaTabTransform),
            ActiveTab.F1 => (F1TabView, F1TabTransform),
            ActiveTab.Weather => (WeatherTabView, WeatherTabTransform),
            ActiveTab.System => (SystemTabView, SystemTabTransform),
            ActiveTab.Antigravity => (AgyTabView, AgyTabTransform),
            ActiveTab.Timer => (TimerTabView, TimerTabTransform),
            ActiveTab.Calendar => (CalendarTabView, CalendarTabTransform),
            ActiveTab.Clipboard => (ClipboardTabView, ClipboardTabTransform),
            _ => (MediaTabView, MediaTabTransform)
        };

        private void TabMedia_Click(object sender, RoutedEventArgs e) => SwitchToTab(ActiveTab.Media);
        private void TabF1_Click(object sender, RoutedEventArgs e) => SwitchToTab(ActiveTab.F1);
        private void TabWeather_Click(object sender, RoutedEventArgs e) => SwitchToTab(ActiveTab.Weather);
        private void TabSystem_Click(object sender, RoutedEventArgs e) => SwitchToTab(ActiveTab.System);
        private void TabAgy_Click(object sender, RoutedEventArgs e) => SwitchToTab(ActiveTab.Antigravity);
        private void TabTimer_Click(object sender, RoutedEventArgs e) => SwitchToTab(ActiveTab.Timer);
        private void TabCalendar_Click(object sender, RoutedEventArgs e) => SwitchToTab(ActiveTab.Calendar);
        private void TabClipboard_Click(object sender, RoutedEventArgs e) => SwitchToTab(ActiveTab.Clipboard);

        private void AgyManager_DataUpdated(object? sender, AntigravityDataEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    if (e.IsAgentActive)
                    {
                        string modelName = string.IsNullOrWhiteSpace(e.ActiveModel) ? "Gemini 4 Argon" : e.ActiveModel;
                        string newText = $"{modelName} • Agent Working...";
                        if (AgyAgentWorkingText.Text != newText)
                        {
                            AgyAgentWorkingText.Text = newText;
                            AgyAgentWorkingText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(191, 90, 242))); // Apple Purple

                            // Apple style smooth blur-in and fade-in animation
                            AgyAgentBlur.Radius = 7;
                            var blurAnim = new DoubleAnimation(0, TimeSpan.FromMilliseconds(380))
                            {
                                EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut }
                            };
                            AgyAgentBlur.BeginAnimation(BlurEffect.RadiusProperty, blurAnim);

                            var fadeAnim = new DoubleAnimation(0.3, 1.0, TimeSpan.FromMilliseconds(300));
                            AgyAgentWorkingText.BeginAnimation(OpacityProperty, fadeAnim);
                        }
                    }
                    else
                    {
                        if (AgyAgentWorkingText.Text != "Ready")
                        {
                            AgyAgentWorkingText.Text = "Ready";
                            AgyAgentWorkingText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(110, 110, 120)));
                            AgyAgentBlur.Radius = 0;
                        }
                    }

                    if (e.ModelQuotas.Count >= 3)
                    {
                        var q1 = e.ModelQuotas[0];
                        AgyQuota1PercentText.Text = $"%{q1.RemainingPercent:F0}";
                        AgyModel1Scale.ScaleX = Math.Clamp(q1.RemainingPercent / 100.0, 0.05, 1.0);

                        var q2 = e.ModelQuotas[1];
                        AgyQuota2PercentText.Text = $"%{q2.RemainingPercent:F0}";
                        AgyModel2Scale.ScaleX = Math.Clamp(q2.RemainingPercent / 100.0, 0.05, 1.0);

                        var q3 = e.ModelQuotas[2];
                        AgyQuota3PercentText.Text = $"%{q3.RemainingPercent:F0}";
                        AgyModel3Scale.ScaleX = Math.Clamp(q3.RemainingPercent / 100.0, 0.05, 1.0);
                    }
                }
                catch { }
            });
        }

        private F1DataEventArgs? _lastF1Data;

        private void F1Manager_F1DataUpdated(object? sender, F1DataEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    _lastF1Data = e;
                    F1RaceNameText.Text = e.NextRaceName;
                    F1CircuitText.Text = string.IsNullOrEmpty(e.CircuitName) ? e.Country : e.CircuitName;
                    F1LiveBadge.Visibility = e.IsLive ? Visibility.Visible : Visibility.Collapsed;

                    UpdateF1CardContent();

                    if (e.TopDrivers.Count >= 1)
                    {
                        var d1 = e.TopDrivers[0];
                        F1Driver1Code.Text = d1.DriverCode;
                        F1Driver1Name.Text = string.IsNullOrEmpty(d1.DriverFullName) ? d1.DriverCode : d1.DriverFullName;
                        F1Driver1Team.Text = d1.TeamName;
                        F1Driver1Pts.Text = $"{d1.Points} P";
                        if (ColorConverter.ConvertFromString(d1.TeamColorHex) is Color c1)
                            F1Driver1TeamBar.Background = Freeze(new SolidColorBrush(c1));
                    }

                    if (e.TopDrivers.Count >= 2)
                    {
                        var d2 = e.TopDrivers[1];
                        F1Driver2Code.Text = d2.DriverCode;
                        F1Driver2Name.Text = string.IsNullOrEmpty(d2.DriverFullName) ? d2.DriverCode : d2.DriverFullName;
                        F1Driver2Team.Text = d2.TeamName;
                        F1Driver2Pts.Text = $"{d2.Points} P";
                        if (ColorConverter.ConvertFromString(d2.TeamColorHex) is Color c2)
                            F1Driver2TeamBar.Background = Freeze(new SolidColorBrush(c2));
                    }

                    if (e.TopDrivers.Count >= 3)
                    {
                        var d3 = e.TopDrivers[2];
                        F1Driver3Code.Text = d3.DriverCode;
                        F1Driver3Name.Text = string.IsNullOrEmpty(d3.DriverFullName) ? d3.DriverCode : d3.DriverFullName;
                        F1Driver3Team.Text = d3.TeamName;
                        F1Driver3Pts.Text = $"{d3.Points} P";
                        if (ColorConverter.ConvertFromString(d3.TeamColorHex) is Color c3)
                            F1Driver3TeamBar.Background = Freeze(new SolidColorBrush(c3));
                    }

                    if (_isF1FullStandingsOpen && e.AllDrivers.Count > 0)
                    {
                        PopulateFullStandings(e.AllDrivers);
                    }

                    if (_isF1FullPracticeOpen && e.LatestFinishedSessionResult?.AllDrivers.Count > 0)
                    {
                        PopulateFullPractice(e.LatestFinishedSessionResult.AllDrivers);
                    }
                }
                catch { }
            });
        }

        #region F1 Day Tabs & Animated Card Transition (Apple Style)
        private enum F1DayView { Yesterday, Today, Race }
        private F1DayView _currentF1Day = F1DayView.Today;
        private bool _preferTodayResults = true;

        private void F1DayYest_Click(object sender, RoutedEventArgs e) => SwitchF1Day(F1DayView.Yesterday);
        private void F1DayToday_Click(object sender, RoutedEventArgs e) => SwitchF1Day(F1DayView.Today);
        private void F1DayRace_Click(object sender, RoutedEventArgs e) => SwitchF1Day(F1DayView.Race);

        private void F1SwitchToCountdown_Click(object sender, RoutedEventArgs e)
        {
            _preferTodayResults = false;
            UpdateF1CardContent();
        }

        private void F1SwitchToResults_Click(object sender, RoutedEventArgs e)
        {
            _preferTodayResults = true;
            UpdateF1CardContent();
        }

        private void SwitchF1Day(F1DayView newDay)
        {
            if (_currentF1Day == newDay) return;
            bool fromTop = newDay < _currentF1Day;
            _currentF1Day = newDay;
            if (newDay == F1DayView.Today) _preferTodayResults = true;

            if (_isF1FullPracticeOpen)
            {
                _isF1FullPracticeOpen = false;
                F1PracticeFullView.Visibility = Visibility.Collapsed;
                F1PracticeTop3View.Visibility = Visibility.Visible;
                F1ToggleAllPracticeText.Text = "View All";
                F1ToggleAllPracticeIcon.Text = "📑";
                MorphNotch(440, GetTabExpandedHeight(ActiveTab.F1), 28, 26, TimeSpan.FromMilliseconds(380), CollapseEase);
            }

            var activeBg = Freeze(new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)));

            F1DayYestBtn.Background = newDay == F1DayView.Yesterday ? activeBg : Brushes.Transparent;
            F1DayYestText.Foreground = newDay == F1DayView.Yesterday ? Brushes.White : InactiveTabText;
            F1DayYestText.FontWeight = newDay == F1DayView.Yesterday ? FontWeights.Bold : FontWeights.SemiBold;

            F1DayTodayBtn.Background = newDay == F1DayView.Today ? activeBg : Brushes.Transparent;
            F1DayTodayText.Foreground = newDay == F1DayView.Today ? Brushes.White : InactiveTabText;
            F1DayTodayText.FontWeight = newDay == F1DayView.Today ? FontWeights.Bold : FontWeights.SemiBold;

            F1DayRaceBtn.Background = newDay == F1DayView.Race ? activeBg : Brushes.Transparent;
            F1DayRaceText.Foreground = newDay == F1DayView.Race ? Brushes.White : InactiveTabText;
            F1DayRaceText.FontWeight = newDay == F1DayView.Race ? FontWeights.Bold : FontWeights.SemiBold;

            // Apple vertical slide animation: from top or bottom into place
            double startY = fromTop ? -15 : 15;
            F1SessionCardTransform.Y = startY;
            F1SessionCard.Opacity = 0.2;

            UpdateF1CardContent();

            var slideAnim = new DoubleAnimation(0, TimeSpan.FromMilliseconds(280))
            {
                EasingFunction = ExpandEase // Apple harmonic spring
            };
            var fadeAnim = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = FadeEase
            };

            F1SessionCardTransform.BeginAnimation(TranslateTransform.YProperty, slideAnim);
            F1SessionCard.BeginAnimation(OpacityProperty, fadeAnim);
        }

        private void UpdateF1CardContent()
        {
            if (_lastF1Data == null) return;
            var e = _lastF1Data;

            switch (_currentF1Day)
            {
                case F1DayView.Yesterday:
                    F1SwitchToCountdownBtn.Visibility = Visibility.Collapsed;
                    F1SwitchToResultsBtn.Visibility = Visibility.Collapsed;

                    if (e.LatestFinishedSessionResult != null && e.LatestFinishedSessionResult.TopDrivers.Count > 0)
                    {
                        F1UpcomingSessionView.Visibility = Visibility.Collapsed;
                        F1ResultsSessionView.Visibility = Visibility.Visible;

                        var res = e.LatestFinishedSessionResult;
                        F1ResultsTitleText.Text = $"{res.SessionName} Results";

                        F1ResultsBadgeBorder.Background = Freeze(new SolidColorBrush(Color.FromArgb(34, 48, 209, 88)));
                        F1ResultsBadgeText.Text = "✓ FINISHED";
                        F1ResultsBadgeText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(48, 209, 88)));

                        if (res.TopDrivers.Count >= 1)
                        {
                            var d1 = res.TopDrivers[0];
                            F1Res1Code.Text = d1.DriverCode;
                            F1Res1Name.Text = string.IsNullOrEmpty(d1.DriverFullName) ? d1.DriverCode : d1.DriverFullName;
                            F1Res1Team.Text = d1.TeamName;
                            if (ColorConverter.ConvertFromString(d1.TeamColorHex) is Color c1)
                                F1Res1Bar.Background = Freeze(new SolidColorBrush(c1));
                        }

                        if (res.TopDrivers.Count >= 2)
                        {
                            var d2 = res.TopDrivers[1];
                            F1Res2Code.Text = d2.DriverCode;
                            F1Res2Name.Text = string.IsNullOrEmpty(d2.DriverFullName) ? d2.DriverCode : d2.DriverFullName;
                            F1Res2Team.Text = d2.TeamName;
                            if (ColorConverter.ConvertFromString(d2.TeamColorHex) is Color c2)
                                F1Res2Bar.Background = Freeze(new SolidColorBrush(c2));
                        }

                        if (res.TopDrivers.Count >= 3)
                        {
                            var d3 = res.TopDrivers[2];
                            F1Res3Code.Text = d3.DriverCode;
                            F1Res3Name.Text = string.IsNullOrEmpty(d3.DriverFullName) ? d3.DriverCode : d3.DriverFullName;
                            F1Res3Team.Text = d3.TeamName;
                            if (ColorConverter.ConvertFromString(d3.TeamColorHex) is Color c3)
                                F1Res3Bar.Background = Freeze(new SolidColorBrush(c3));
                        }
                    }
                    else
                    {
                        F1ResultsSessionView.Visibility = Visibility.Collapsed;
                        F1UpcomingSessionView.Visibility = Visibility.Visible;

                        F1CardSessionTitle.Text = "Practice Sessions";
                        F1CardSessionSub.Text = string.IsNullOrEmpty(e.YesterdaySessionsSummary)
                            ? "Practice 1 & 2 (FP1 & FP2)"
                            : e.YesterdaySessionsSummary.Replace("🏁 ", "");
                        F1CardStatusText.Text = "✓ FINISHED";
                        F1CardStatusText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(48, 209, 88)));
                        F1CardBadgeBorder.Background = Freeze(new SolidColorBrush(Color.FromArgb(34, 48, 209, 88)));
                        F1CardBadgeBorder.Padding = new Thickness(8, 3, 8, 3);
                        F1CardBadgeBorder.CornerRadius = new CornerRadius(6);
                    }
                    break;

                case F1DayView.Today:
                    bool hasResults = e.IsLive || e.HasTodaySessionResult;
                    bool showResults = hasResults && _preferTodayResults;

                    if (showResults)
                    {
                        F1UpcomingSessionView.Visibility = Visibility.Collapsed;
                        F1ResultsSessionView.Visibility = Visibility.Visible;

                        var res = e.TodaySessionResult ?? e.LatestFinishedSessionResult;
                        string sessName = res?.SessionName ?? (string.IsNullOrEmpty(e.ActiveSessionName) ? "Qualifying" : e.ActiveSessionName);
                        F1ResultsTitleText.Text = e.IsLive ? sessName : $"{sessName} Results";

                        if (e.IsLive)
                        {
                            F1ResultsBadgeBorder.Background = Freeze(new SolidColorBrush(Color.FromArgb(42, 255, 69, 58)));
                            F1ResultsBadgeText.Text = "🔴 LIVE";
                            F1ResultsBadgeText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 69, 58)));
                        }
                        else
                        {
                            F1ResultsBadgeBorder.Background = Freeze(new SolidColorBrush(Color.FromArgb(34, 48, 209, 88)));
                            F1ResultsBadgeText.Text = "✓ FINISHED";
                            F1ResultsBadgeText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(48, 209, 88)));
                        }

                        // Switch to countdown button
                        F1SwitchToCountdownBtn.Visibility = !string.IsNullOrEmpty(e.TodayUpcomingSessionTitle)
                            ? Visibility.Visible
                            : Visibility.Collapsed;

                        var drivers = res?.TopDrivers;
                        if (drivers == null || drivers.Count == 0)
                        {
                            drivers = F1Manager.CreateDefaultPracticeDrivers().Take(3).ToList();
                        }

                        if (drivers.Count >= 1)
                        {
                            var d1 = drivers[0];
                            F1Res1Code.Text = d1.DriverCode;
                            F1Res1Name.Text = string.IsNullOrEmpty(d1.DriverFullName) ? d1.DriverCode : d1.DriverFullName;
                            F1Res1Team.Text = d1.TeamName;
                            if (ColorConverter.ConvertFromString(d1.TeamColorHex) is Color c1)
                                F1Res1Bar.Background = Freeze(new SolidColorBrush(c1));
                        }

                        if (drivers.Count >= 2)
                        {
                            var d2 = drivers[1];
                            F1Res2Code.Text = d2.DriverCode;
                            F1Res2Name.Text = string.IsNullOrEmpty(d2.DriverFullName) ? d2.DriverCode : d2.DriverFullName;
                            F1Res2Team.Text = d2.TeamName;
                            if (ColorConverter.ConvertFromString(d2.TeamColorHex) is Color c2)
                                F1Res2Bar.Background = Freeze(new SolidColorBrush(c2));
                        }

                        if (drivers.Count >= 3)
                        {
                            var d3 = drivers[2];
                            F1Res3Code.Text = d3.DriverCode;
                            F1Res3Name.Text = string.IsNullOrEmpty(d3.DriverFullName) ? d3.DriverCode : d3.DriverFullName;
                            F1Res3Team.Text = d3.TeamName;
                            if (ColorConverter.ConvertFromString(d3.TeamColorHex) is Color c3)
                                F1Res3Bar.Background = Freeze(new SolidColorBrush(c3));
                        }
                    }
                    else
                    {
                        F1ResultsSessionView.Visibility = Visibility.Collapsed;
                        F1UpcomingSessionView.Visibility = Visibility.Visible;

                        string todayTitle = !string.IsNullOrEmpty(e.TodayUpcomingSessionTitle)
                            ? e.TodayUpcomingSessionTitle
                            : e.NextSessionLabel.Replace(":", "").Trim();

                        if (string.IsNullOrEmpty(todayTitle) || todayTitle == "YARIŞA" || todayTitle == "RACE IN") todayTitle = "Qualifying";
                        F1CardSessionTitle.Text = todayTitle;

                        F1CardSessionSub.Text = !string.IsNullOrEmpty(e.TodayUpcomingSessionSub)
                            ? e.TodayUpcomingSessionSub
                            : (string.IsNullOrEmpty(e.TodaySessionsSummary) ? "Today's Schedule" : e.TodaySessionsSummary.Replace("⏱️ ", ""));

                        if (e.IsLive)
                        {
                            F1CardStatusText.Text = "🔴 LIVE";
                            F1CardStatusText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 69, 58)));
                            F1CardBadgeBorder.Background = Freeze(new SolidColorBrush(Color.FromArgb(38, 255, 69, 58)));
                            F1CardBadgeBorder.Padding = new Thickness(8, 3, 8, 3);
                            F1CardBadgeBorder.CornerRadius = new CornerRadius(6);
                        }
                        else
                        {
                            string cdText = !string.IsNullOrEmpty(e.TodayUpcomingCountdown)
                                ? e.TodayUpcomingCountdown
                                : (string.IsNullOrEmpty(e.CountdownFormatted) ? "READY" : $"{e.CountdownFormatted} LEFT");
                            F1CardStatusText.Text = cdText;
                            F1CardStatusText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 159, 10)));
                            F1CardBadgeBorder.Background = Brushes.Transparent;
                            F1CardBadgeBorder.Padding = new Thickness(0);
                        }

                        F1SwitchToResultsBtn.Visibility = hasResults
                            ? Visibility.Visible
                            : Visibility.Collapsed;
                    }
                    break;

                case F1DayView.Race:
                    F1SwitchToCountdownBtn.Visibility = Visibility.Collapsed;
                    F1SwitchToResultsBtn.Visibility = Visibility.Collapsed;
                    F1ResultsSessionView.Visibility = Visibility.Collapsed;
                    F1UpcomingSessionView.Visibility = Visibility.Visible;

                    F1CardSessionTitle.Text = e.NextRaceName;
                    var localTime = e.RaceDateTimeUtc.ToLocalTime();
                    F1CardSessionSub.Text = $"{localTime.ToString("dddd HH:mm", CultureInfo.InvariantCulture)} • {e.CircuitName}".Trim();
                    string raceCountdown = string.IsNullOrEmpty(e.RaceCountdownFormatted) ? e.CountdownFormatted : e.RaceCountdownFormatted;
                    F1CardStatusText.Text = $"{raceCountdown} LEFT";
                    F1CardStatusText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 159, 10)));
                    F1CardBadgeBorder.Background = Brushes.Transparent;
                    F1CardBadgeBorder.Padding = new Thickness(0);
                    break;
            }
        }
        #endregion

        #region F1 Sub-View Navigation (Weekend Program <-> Championship Standings)
        private bool _isF1StandingsVisible = false;
        private bool _isF1FullStandingsOpen = false;
        private bool _isF1FullPracticeOpen = false;

        private void F1ShowStandings_Click(object sender, RoutedEventArgs e)
        {
            if (_isF1StandingsVisible) return;
            _isF1StandingsVisible = true;
            SlideF1Views(showStandings: true);
        }

        private void F1ShowProgram_Click(object sender, RoutedEventArgs e)
        {
            if (!_isF1StandingsVisible) return;
            _isF1StandingsVisible = false;

            if (_isF1FullStandingsOpen)
            {
                _isF1FullStandingsOpen = false;
                F1StandingsFullView.Visibility = Visibility.Collapsed;
                F1StandingsTop3View.Visibility = Visibility.Visible;
                F1ToggleAllStandingsText.Text = "View All";
                F1ToggleAllStandingsIcon.Text = "📑";
                F1StandingsSubtitleText.Text = " • Season Leaders";
                MorphNotch(440, GetTabExpandedHeight(ActiveTab.F1), 28, 26, TimeSpan.FromMilliseconds(380), CollapseEase);
            }

            SlideF1Views(showStandings: false);
        }

        private void F1ToggleAllStandings_Click(object sender, RoutedEventArgs e)
        {
            _isF1FullStandingsOpen = !_isF1FullStandingsOpen;

            if (_isF1FullStandingsOpen)
            {
                var list = _lastF1Data?.AllDrivers;
                if (list == null || list.Count == 0)
                {
                    list = F1Manager.CreateDefaultStandingsDrivers();
                }
                PopulateFullStandings(list);

                F1StandingsTop3View.Visibility = Visibility.Collapsed;
                F1StandingsFullView.Visibility = Visibility.Visible;
                F1ToggleAllStandingsText.Text = "Collapse";
                F1ToggleAllStandingsIcon.Text = "✕";
                F1StandingsSubtitleText.Text = " • All Drivers";

                // Morph notch height significantly taller for full list
                MorphNotch(440, GetTabExpandedHeight(ActiveTab.F1), 28, 26, TimeSpan.FromMilliseconds(420), ExpandEase);
            }
            else
            {
                F1StandingsFullView.Visibility = Visibility.Collapsed;
                F1StandingsTop3View.Visibility = Visibility.Visible;
                F1ToggleAllStandingsText.Text = "View All";
                F1ToggleAllStandingsIcon.Text = "📑";
                F1StandingsSubtitleText.Text = " • Season Leaders";

                // Morph notch height back to standard F1 height
                MorphNotch(440, GetTabExpandedHeight(ActiveTab.F1), 28, 26, TimeSpan.FromMilliseconds(380), CollapseEase);
            }
        }

        private void F1ToggleAllPractice_Click(object sender, RoutedEventArgs e)
        {
            _isF1FullPracticeOpen = !_isF1FullPracticeOpen;

            if (_isF1FullPracticeOpen)
            {
                var list = (_currentF1Day == F1DayView.Today && _lastF1Data?.TodaySessionResult?.AllDrivers.Count > 0)
                    ? _lastF1Data.TodaySessionResult.AllDrivers
                    : _lastF1Data?.LatestFinishedSessionResult?.AllDrivers;

                if (list == null || list.Count == 0)
                {
                    list = F1Manager.CreateDefaultPracticeDrivers();
                }
                PopulateFullPractice(list);

                F1PracticeTop3View.Visibility = Visibility.Collapsed;
                F1PracticeFullView.Visibility = Visibility.Visible;
                F1ToggleAllPracticeText.Text = "Collapse";
                F1ToggleAllPracticeIcon.Text = "✕";

                // Morph notch height significantly taller for full session results
                MorphNotch(440, GetTabExpandedHeight(ActiveTab.F1), 28, 26, TimeSpan.FromMilliseconds(420), ExpandEase);
            }
            else
            {
                F1PracticeFullView.Visibility = Visibility.Collapsed;
                F1PracticeTop3View.Visibility = Visibility.Visible;
                F1ToggleAllPracticeText.Text = "View All";
                F1ToggleAllPracticeIcon.Text = "📑";

                // Morph notch height back to standard F1 height
                MorphNotch(440, GetTabExpandedHeight(ActiveTab.F1), 28, 26, TimeSpan.FromMilliseconds(380), CollapseEase);
            }
        }

        private void PopulateFullStandings(List<F1DriverStanding> drivers)
        {
            F1FullStandingsList.Children.Clear();
            for (int i = 0; i < drivers.Count; i++)
            {
                var d = drivers[i];
                var row = new DockPanel { Margin = new Thickness(0, 2.5, 0, 2.5) };

                // Position Badge
                var posBorder = new Border
                {
                    Width = 18,
                    Height = 16,
                    CornerRadius = new CornerRadius(4),
                    Margin = new Thickness(0, 0, 7, 0)
                };
                DockPanel.SetDock(posBorder, Dock.Left);

                var posText = new TextBlock
                {
                    Text = d.Position.ToString(),
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (d.Position == 1)
                {
                    posBorder.Background = Freeze(new SolidColorBrush(Color.FromRgb(56, 47, 0)));
                    posText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 214, 10)));
                }
                else if (d.Position == 2)
                {
                    posBorder.Background = Freeze(new SolidColorBrush(Color.FromRgb(38, 38, 44)));
                    posText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(229, 229, 234)));
                }
                else if (d.Position == 3)
                {
                    posBorder.Background = Freeze(new SolidColorBrush(Color.FromRgb(48, 32, 18)));
                    posText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 159, 10)));
                }
                else
                {
                    posBorder.Background = Freeze(new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)));
                    posText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(142, 142, 147)));
                }
                posBorder.Child = posText;
                row.Children.Add(posBorder);

                // Team Color Bar
                var teamBar = new Border
                {
                    Width = 3,
                    Height = 14,
                    CornerRadius = new CornerRadius(1.5),
                    Margin = new Thickness(0, 0, 7, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(teamBar, Dock.Left);
                if (ColorConverter.ConvertFromString(d.TeamColorHex) is Color tc)
                    teamBar.Background = Freeze(new SolidColorBrush(tc));
                row.Children.Add(teamBar);

                // Driver Code
                var codeText = new TextBlock
                {
                    Text = d.DriverCode,
                    Foreground = Brushes.White,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(codeText, Dock.Left);
                row.Children.Add(codeText);

                // Full Name
                var nameText = new TextBlock
                {
                    Text = string.IsNullOrEmpty(d.DriverFullName) ? d.DriverCode : d.DriverFullName,
                    Foreground = Freeze(new SolidColorBrush(Color.FromRgb(209, 209, 216))),
                    FontSize = 10.5,
                    FontWeight = FontWeights.Medium,
                    Margin = new Thickness(7, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 145
                };
                DockPanel.SetDock(nameText, Dock.Left);
                row.Children.Add(nameText);

                // Team Name
                var teamText = new TextBlock
                {
                    Text = d.TeamName,
                    Foreground = Freeze(new SolidColorBrush(Color.FromRgb(126, 126, 134))),
                    FontSize = 9.5,
                    Margin = new Thickness(7, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 105
                };
                DockPanel.SetDock(teamText, Dock.Left);
                row.Children.Add(teamText);

                // Points
                var ptsText = new TextBlock
                {
                    Text = $"{d.Points} P",
                    Foreground = Brushes.White,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };
                row.Children.Add(ptsText);

                F1FullStandingsList.Children.Add(row);
            }
        }

        private void PopulateFullPractice(List<F1SessionResultItem> drivers)
        {
            F1FullPracticeList.Children.Clear();
            for (int i = 0; i < drivers.Count; i++)
            {
                var d = drivers[i];
                var row = new DockPanel { Margin = new Thickness(0, 2.5, 0, 2.5) };

                // Position Badge
                var posBorder = new Border
                {
                    Width = 18,
                    Height = 16,
                    CornerRadius = new CornerRadius(4),
                    Margin = new Thickness(0, 0, 7, 0)
                };
                DockPanel.SetDock(posBorder, Dock.Left);

                var posText = new TextBlock
                {
                    Text = d.Position.ToString(),
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (d.Position == 1)
                {
                    posBorder.Background = Freeze(new SolidColorBrush(Color.FromRgb(56, 47, 0)));
                    posText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 214, 10)));
                }
                else if (d.Position == 2)
                {
                    posBorder.Background = Freeze(new SolidColorBrush(Color.FromRgb(38, 38, 44)));
                    posText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(229, 229, 234)));
                }
                else if (d.Position == 3)
                {
                    posBorder.Background = Freeze(new SolidColorBrush(Color.FromRgb(48, 32, 18)));
                    posText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 159, 10)));
                }
                else
                {
                    posBorder.Background = Freeze(new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)));
                    posText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(142, 142, 147)));
                }
                posBorder.Child = posText;
                row.Children.Add(posBorder);

                // Team Color Bar
                var teamBar = new Border
                {
                    Width = 3,
                    Height = 14,
                    CornerRadius = new CornerRadius(1.5),
                    Margin = new Thickness(0, 0, 7, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(teamBar, Dock.Left);
                if (ColorConverter.ConvertFromString(d.TeamColorHex) is Color tc)
                    teamBar.Background = Freeze(new SolidColorBrush(tc));
                row.Children.Add(teamBar);

                // Driver Code
                var codeText = new TextBlock
                {
                    Text = d.DriverCode,
                    Foreground = Brushes.White,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(codeText, Dock.Left);
                row.Children.Add(codeText);

                // Full Name
                var nameText = new TextBlock
                {
                    Text = string.IsNullOrEmpty(d.DriverFullName) ? d.DriverCode : d.DriverFullName,
                    Foreground = Freeze(new SolidColorBrush(Color.FromRgb(209, 209, 216))),
                    FontSize = 10.5,
                    FontWeight = FontWeights.Medium,
                    Margin = new Thickness(7, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 145
                };
                DockPanel.SetDock(nameText, Dock.Left);
                row.Children.Add(nameText);

                // Team Name
                var teamText = new TextBlock
                {
                    Text = d.TeamName,
                    Foreground = Freeze(new SolidColorBrush(Color.FromRgb(126, 126, 134))),
                    FontSize = 9.5,
                    Margin = new Thickness(7, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 105
                };
                DockPanel.SetDock(teamText, Dock.Left);
                row.Children.Add(teamText);

                // Position Tag
                var posTag = new TextBlock
                {
                    Text = $"P{d.Position}",
                    Foreground = d.Position switch
                    {
                        1 => Freeze(new SolidColorBrush(Color.FromRgb(255, 214, 10))),
                        2 => Freeze(new SolidColorBrush(Color.FromRgb(229, 229, 234))),
                        3 => Freeze(new SolidColorBrush(Color.FromRgb(255, 159, 10))),
                        _ => Freeze(new SolidColorBrush(Color.FromRgb(142, 142, 147)))
                    },
                    FontSize = 10.5,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };
                row.Children.Add(posTag);

                F1FullPracticeList.Children.Add(row);
            }
        }

        private void SlideF1Views(bool showStandings)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            TimeSpan dur = TimeSpan.FromMilliseconds(240);

            if (showStandings)
            {
                var progSlide = new DoubleAnimation(-25, dur) { EasingFunction = ease };
                var progFade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease };
                F1ProgramTransform.BeginAnimation(TranslateTransform.XProperty, progSlide);
                F1ProgramView.BeginAnimation(OpacityProperty, progFade);
                F1ProgramView.IsHitTestVisible = false;

                F1StandingsTransform.X = 25;
                var standSlide = new DoubleAnimation(0, dur) { EasingFunction = ease };
                var standFade = new DoubleAnimation(1, dur) { EasingFunction = ease };
                F1StandingsTransform.BeginAnimation(TranslateTransform.XProperty, standSlide);
                F1StandingsView.BeginAnimation(OpacityProperty, standFade);
                F1StandingsView.IsHitTestVisible = true;
            }
            else
            {
                var standSlide = new DoubleAnimation(25, dur) { EasingFunction = ease };
                var standFade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease };
                F1StandingsTransform.BeginAnimation(TranslateTransform.XProperty, standSlide);
                F1StandingsView.BeginAnimation(OpacityProperty, standFade);
                F1StandingsView.IsHitTestVisible = false;

                F1ProgramTransform.X = -25;
                var progSlide = new DoubleAnimation(0, dur) { EasingFunction = ease };
                var progFade = new DoubleAnimation(1, dur) { EasingFunction = ease };
                F1ProgramTransform.BeginAnimation(TranslateTransform.XProperty, progSlide);
                F1ProgramView.BeginAnimation(OpacityProperty, progFade);
                F1ProgramView.IsHitTestVisible = true;
            }
        }
        #endregion

        private async void RefreshWeather_Click(object sender, MouseButtonEventArgs e)
        {
            await LoadWeatherAsync();
        }

        private void UpdateWeatherUI(WeatherData data)
        {
            try
            {
                WeatherTempText.Text = $"{Math.Round(data.Temperature)}°";
                WeatherConditionText.Text = data.Condition;
                WeatherCityText.Text = data.City;
                WeatherFeelsText.Text = $"{Math.Round(data.FeelsLike)}°";
                WeatherHumidityText.Text = $"{data.Humidity}%";
                WeatherWindText.Text = $"{Math.Round(data.WindSpeed)} km/s";

                CompactWeatherTempText.Text = $"{Math.Round(data.Temperature)}°";

                try
                {
                    var (iconData, iconColorHex) = WeatherManager.GetWeatherVisuals(data.Condition, data.WeatherCode);
                    var geo = Geometry.Parse(iconData);
                    WeatherConditionIcon.Data = geo;
                    CompactWeatherIcon.Data = geo;
                    TabWeatherIcon.Data = geo;

                    if (ColorConverter.ConvertFromString(iconColorHex) is Color c)
                    {
                        var brush = Freeze(new SolidColorBrush(c));
                        WeatherConditionIcon.Stroke = brush;
                        CompactWeatherIcon.Stroke = brush;
                    }
                }
                catch { }
            }
            catch { }
        }

        private async System.Threading.Tasks.Task LoadWeatherAsync()
        {
            try
            {
                var data = await WeatherManager.FetchWeatherAsync();
                Dispatcher.Invoke(() => UpdateWeatherUI(data));
            }
            catch { }
        }

        private void UpdateSystemMetrics()
        {
            try
            {
                var m = SystemInfoManager.GetMetrics();
                Dispatcher.Invoke(() =>
                {
                    SystemCpuPercent.Text = $"{m.CpuPercent}%";
                    double cpuW = Math.Clamp((m.CpuPercent / 100.0) * 85.0, 3.0, 85.0);
                    SystemCpuBar.Width = cpuW;
                    SystemCpuBar.Background = m.CpuPercent >= 80 ? Freeze(new SolidColorBrush(Color.FromRgb(255, 69, 58))) :
                                              m.CpuPercent >= 50 ? Freeze(new SolidColorBrush(Color.FromRgb(255, 159, 10))) :
                                                                   Freeze(new SolidColorBrush(Color.FromRgb(48, 209, 88)));

                    SystemRamPercent.Text = $"{m.RamPercent}%";
                    double ramW = Math.Clamp((m.RamPercent / 100.0) * 85.0, 3.0, 85.0);
                    SystemRamBar.Width = ramW;
                    SystemRamUsageText.Text = $"{m.RamUsedGb:F1} / {m.RamTotalGb:F1} GB";

                    SystemDiskPercent.Text = $"{m.DiskPercent}%";
                    double diskW = Math.Clamp((m.DiskPercent / 100.0) * 85.0, 3.0, 85.0);
                    SystemDiskBar.Width = diskW;
                    SystemDiskFreeText.Text = $"{m.DiskFreeGb:F0} GB Free";
                });
            }
            catch { }
        }
        #endregion

        #region Volume Management & Apple Vertical Volume Capsule
        private void UpdateVolumeUI(float volume, bool isMuted)
        {
            int pct = (int)Math.Round(volume * 100);
            string volStr = isMuted ? "Muted" : $"{pct}%";

            // 1. In-Player Vertical Volume Capsule (Apple iOS Control Center Style)
            double maxH = PlayerVolumeCapsule.ActualHeight > 0 ? PlayerVolumeCapsule.ActualHeight : 90.0;
            double playerFillH = isMuted ? 0.0 : Math.Clamp(volume * maxH, 0.0, maxH);
            PlayerVolumeFill.Height = playerFillH;
            PlayerVolumePercentText.Text = volStr;

            // Intelligent contrast switching based on vertical fill height
            bool fillOverIcon = playerFillH >= 22.0;
            PlayerVolumeIcon.Fill = fillOverIcon ? Brushes.Black : Freeze(new SolidColorBrush(Color.FromRgb(165, 165, 175)));

            bool fillOverText = playerFillH >= 72.0;
            PlayerVolumePercentText.Foreground = fillOverText ? Brushes.Black : Freeze(new SolidColorBrush(Color.FromRgb(165, 165, 175)));

            PlayerVolumeIcon.Data = isMuted ? MuteSpeakerGeometry :
                                   pct < 33 ? LowSpeakerGeometry : HighSpeakerGeometry;

            // 2. Volume HUD Pill (Compact / Bezel Flyout)
            VolumeHudText.Text = volStr;
            double hudFillW = Math.Clamp(volume * 145.0, 3.0, 145.0);
            VolumeHudFill.Width = hudFillW;
            VolumeHudFill.Background = isMuted ? Freeze(new SolidColorBrush(Color.FromRgb(142, 142, 147))) : Brushes.White;
            VolumeHudIcon.Data = isMuted ? MuteSpeakerGeometry :
                                 pct < 33 ? LowSpeakerGeometry : HighSpeakerGeometry;
        }

        private void VolumeManager_VolumeChanged(object? sender, VolumeChangedEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                UpdateVolumeUI(e.Volume, e.IsMuted);

                // Show Apple Volume HUD flyout if in compact or tucked mode
                if (_state == IslandState.Compact || _isTucked)
                {
                    ShowVolumeHud();
                }
            });
        }

        private void SetVolumeFromMouse(Point pos)
        {
            double h = PlayerVolumeCapsule.ActualHeight;
            if (h <= 0) h = 90.0;
            // pos.Y = 0 is top (100%), pos.Y = h is bottom (0%)
            float vol = Math.Clamp((float)(1.0 - (pos.Y / h)), 0f, 1f);
            _volumeManager.SetMasterVolume(vol);
            UpdateVolumeUI(vol, false);
        }

        private void PlayerVolume_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            PlayerVolumeCapsule.CaptureMouse();
            SetVolumeFromMouse(e.GetPosition(PlayerVolumeCapsule));
        }

        private void PlayerVolume_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && PlayerVolumeCapsule.IsMouseCaptured)
            {
                SetVolumeFromMouse(e.GetPosition(PlayerVolumeCapsule));
            }
        }

        private void PlayerVolume_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (PlayerVolumeCapsule.IsMouseCaptured)
            {
                PlayerVolumeCapsule.ReleaseMouseCapture();
            }
        }

        private void PlayerVolume_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            float step = e.Delta > 0 ? 0.02f : -0.02f;
            float newVol = Math.Clamp(_volumeManager.CurrentVolume + step, 0f, 1f);
            _volumeManager.SetMasterVolume(newVol);
            UpdateVolumeUI(newVol, false);
        }

        #region Brightness Management & Apple Vertical Brightness Capsule
        private void UpdateBrightnessUI(int percent)
        {
            if (PlayerBrightnessCapsule == null || PlayerBrightnessFill == null || PlayerBrightnessPercentText == null || PlayerBrightnessIcon == null)
                return;

            percent = Math.Clamp(percent, 0, 100);
            double maxH = PlayerBrightnessCapsule.ActualHeight > 0 ? PlayerBrightnessCapsule.ActualHeight : 90.0;
            double fillH = Math.Clamp((percent / 100.0) * maxH, 0.0, maxH);
            PlayerBrightnessFill.Height = fillH;
            PlayerBrightnessPercentText.Text = $"{percent}%";

            // Intelligent contrast switching based on vertical fill height
            bool fillOverIcon = fillH >= 22.0;
            PlayerBrightnessIcon.Stroke = fillOverIcon ? Brushes.Black : Freeze(new SolidColorBrush(Color.FromRgb(165, 165, 175)));

            bool fillOverText = fillH >= 72.0;
            PlayerBrightnessPercentText.Foreground = fillOverText ? Brushes.Black : Freeze(new SolidColorBrush(Color.FromRgb(165, 165, 175)));
        }

        private void BrightnessManager_BrightnessChanged(object? sender, int percent)
        {
            Dispatcher.InvokeAsync(() => UpdateBrightnessUI(percent));
        }

        private void SetBrightnessFromMouse(Point pos)
        {
            double h = PlayerBrightnessCapsule.ActualHeight > 0 ? PlayerBrightnessCapsule.ActualHeight : 90.0;
            // pos.Y = 0 is top (100%), pos.Y = h is bottom (0%)
            float level = Math.Clamp((float)(1.0 - (pos.Y / h)), 0f, 1f);
            _brightnessManager.SetBrightness(level);
            UpdateBrightnessUI((int)Math.Round(level * 100));
        }

        private void PlayerBrightness_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            PlayerBrightnessCapsule.CaptureMouse();
            SetBrightnessFromMouse(e.GetPosition(PlayerBrightnessCapsule));
        }

        private void PlayerBrightness_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && PlayerBrightnessCapsule.IsMouseCaptured)
            {
                SetBrightnessFromMouse(e.GetPosition(PlayerBrightnessCapsule));
            }
        }

        private void PlayerBrightness_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (PlayerBrightnessCapsule.IsMouseCaptured)
            {
                PlayerBrightnessCapsule.ReleaseMouseCapture();
            }
        }

        private void PlayerBrightness_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            float step = e.Delta > 0 ? 0.04f : -0.04f;
            float newLevel = Math.Clamp((_brightnessManager.CurrentBrightness / 100f) + step, 0f, 1f);
            _brightnessManager.SetBrightness(newLevel);
            UpdateBrightnessUI((int)Math.Round(newLevel * 100));
        }
        #endregion

        private void ShowVolumeHud()
        {
            _lastVolumeChangeTime = DateTime.UtcNow;
            _volumeHudTimer.Stop();

            if (_isTucked)
            {
                Untuck();
            }

            if (!_isVolumeHudActive && _state == IslandState.Compact)
            {
                _isVolumeHudActive = true;
                // Grow notch noticeably into a plump Apple Volume Pill (from 200x34 to 256x44)
                MorphNotch(256, 44, 20, 24, TimeSpan.FromMilliseconds(380), ExpandEase);
                Fade(CompactView, 0, 120);
                Fade(VolumeHudView, 1, 200, 40);
                VolumeHudScale.ScaleX = 0.96;
                VolumeHudScale.ScaleY = 0.96;
                Scale(VolumeHudScale, 1.0, 380, ExpandEase);
            }
            else if (_isVolumeHudActive && _state == IslandState.Compact)
            {
                // Subtle tactile soft pulse on every volume adjustment step
                VolumeHudScale.ScaleX = 1.02;
                VolumeHudScale.ScaleY = 1.02;
                Scale(VolumeHudScale, 1.0, 240, FadeEase);
                Fade(VolumeHudView, 1, 80);
            }

            _volumeHudTimer.Start();
        }

        private void HideVolumeHud()
        {
            _volumeHudTimer.Stop();
            if (!_isVolumeHudActive) return;
            _isVolumeHudActive = false;

            if (_state == IslandState.Compact)
            {
                Fade(VolumeHudView, 0, 160);
                Scale(VolumeHudScale, 0.95, 240, FadeEase);
                Fade(CompactView, 1, 220, 60);
                // Return to compact size with velvety settle
                MorphNotch(GetCompactWidth(), 34, 16, 22, TimeSpan.FromMilliseconds(380), CollapseEase);
            }
            else
            {
                Fade(VolumeHudView, 0, 140);
            }
        }
        #endregion

        #region Stopwatch, Timer & Calendar Widget
        private void TimerManager_StateChanged(object? sender, EventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    // Stopwatch Update
                    var el = _timerManager.StopwatchElapsed;
                    StopwatchDisplayText.Text = $"{(int)el.TotalMinutes:D2}:{el.Seconds:D2}.{el.Milliseconds / 100}";

                    if (_timerManager.IsStopwatchRunning)
                    {
                        StopwatchStartBtn.Background = Freeze(new SolidColorBrush(Color.FromArgb(60, 255, 69, 58)));
                        StopwatchStartBtn.BorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(255, 69, 58)));
                        StopwatchStartBtnText.Text = "Stop";
                        StopwatchStartBtnText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 69, 58)));
                    }
                    else
                    {
                        StopwatchStartBtn.Background = Freeze(new SolidColorBrush(Color.FromArgb(40, 48, 209, 88)));
                        StopwatchStartBtn.BorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(48, 209, 88)));
                        StopwatchStartBtnText.Text = "Start";
                        StopwatchStartBtnText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(48, 209, 88)));
                    }

                    // Countdown Timer Update
                    var rem = _timerManager.TimerRemaining;
                    CountdownDisplayText.Text = $"{(int)rem.TotalMinutes:D2}:{rem.Seconds:D2}";

                    double totalSec = _timerManager.TimerDuration.TotalSeconds;
                    double remSec = rem.TotalSeconds;
                    double ratio = totalSec > 0 ? Math.Clamp(remSec / totalSec, 0.0, 1.0) : 0;
                    CountdownProgressBar.Width = Math.Max(2.0, ratio * 160.0);

                    if (_timerManager.IsTimerRunning)
                    {
                        CountdownStartBtn.Background = Freeze(new SolidColorBrush(Color.FromArgb(50, 255, 159, 10)));
                        CountdownStartBtn.BorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(255, 159, 10)));
                        CountdownStartBtnText.Text = "Pause";
                        CountdownStartBtnText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(255, 159, 10)));
                    }
                    else
                    {
                        CountdownStartBtn.Background = Freeze(new SolidColorBrush(Color.FromArgb(40, 48, 209, 88)));
                        CountdownStartBtn.BorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(48, 209, 88)));
                        CountdownStartBtnText.Text = "Start";
                        CountdownStartBtnText.Foreground = Freeze(new SolidColorBrush(Color.FromRgb(48, 209, 88)));
                    }

                    UpdateCompactTimerBubble();
                }
                catch { }
            });
        }

        private void TimerManager_TimerFinished(object? sender, EventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                ShowNotification("Timer", "Time's up! ⏱️");
                UpdateCompactTimerBubble();
            });
        }

        private void TimerSubStopwatch_Click(object sender, RoutedEventArgs e)
        {
            _timerManager.SubMode = TimerSubMode.Stopwatch;
            TimerSubStopwatchBtn.Background = Freeze(new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)));
            TimerSubStopwatchText.Foreground = Brushes.White;
            TimerSubStopwatchText.FontWeight = FontWeights.Bold;

            TimerSubCountdownBtn.Background = Brushes.Transparent;
            TimerSubCountdownText.Foreground = InactiveTabText;
            TimerSubCountdownText.FontWeight = FontWeights.SemiBold;

            CountdownView.Visibility = Visibility.Collapsed;
            StopwatchView.Visibility = Visibility.Visible;
            UpdateCompactTimerBubble();
        }

        private void TimerSubCountdown_Click(object sender, RoutedEventArgs e)
        {
            _timerManager.SubMode = TimerSubMode.Countdown;
            TimerSubCountdownBtn.Background = Freeze(new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)));
            TimerSubCountdownText.Foreground = Brushes.White;
            TimerSubCountdownText.FontWeight = FontWeights.Bold;

            TimerSubStopwatchBtn.Background = Brushes.Transparent;
            TimerSubStopwatchText.Foreground = InactiveTabText;
            TimerSubStopwatchText.FontWeight = FontWeights.SemiBold;

            StopwatchView.Visibility = Visibility.Collapsed;
            CountdownView.Visibility = Visibility.Visible;
            UpdateCompactTimerBubble();
        }

        private void StopwatchStart_Click(object sender, RoutedEventArgs e)
        {
            if (_timerManager.IsStopwatchRunning) _timerManager.StopStopwatch();
            else
            {
                _timerManager.SubMode = TimerSubMode.Stopwatch;
                _timerManager.StartStopwatch();
            }
            UpdateCompactTimerBubble();
        }

        private void StopwatchReset_Click(object sender, RoutedEventArgs e)
        {
            _timerManager.ResetStopwatch();
            StopwatchDisplayText.Text = "00:00.0";
            UpdateCompactTimerBubble();
        }

        private void CountdownStart_Click(object sender, RoutedEventArgs e)
        {
            if (_timerManager.IsTimerRunning) _timerManager.PauseTimer();
            else
            {
                _timerManager.SubMode = TimerSubMode.Countdown;
                _timerManager.StartTimer();
            }
            UpdateCompactTimerBubble();
        }

        private void CountdownReset_Click(object sender, RoutedEventArgs e)
        {
            _timerManager.ResetTimer();
            var rem = _timerManager.TimerRemaining;
            CountdownDisplayText.Text = $"{(int)rem.TotalMinutes:D2}:{rem.Seconds:D2}";
            CountdownProgressBar.Width = 160;
            UpdateCompactTimerBubble();
        }

        private void TimerPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && int.TryParse(b.Tag?.ToString(), out int mins))
            {
                _timerManager.SetTimerDuration(TimeSpan.FromMinutes(mins));
                CountdownDisplayText.Text = $"{mins:D2}:00";
                CountdownProgressBar.Width = 160;
                UpdateCompactTimerBubble();
            }
        }

        private void UpdateCompactTimerBubble()
        {
            bool shouldShow = _timerManager.IsAnyActive && _state == IslandState.Compact && !_isTucked;
            if (shouldShow)
            {
                // Dynamic Color: Green (#30D158) if Stopwatch is running, Orange (#FF9F0A) if Countdown is running
                if (CompactTimerBubbleIcon != null)
                {
                    bool isStopwatch = _timerManager.IsStopwatchRunning && (!_timerManager.IsTimerRunning || _timerManager.SubMode == TimerSubMode.Stopwatch);
                    CompactTimerBubbleIcon.Stroke = isStopwatch
                        ? Freeze(new SolidColorBrush(Color.FromRgb(48, 209, 88)))   // Apple Green (Stopwatch)
                        : Freeze(new SolidColorBrush(Color.FromRgb(255, 159, 10))); // Apple Orange (Timer)
                }

                Fade(CompactTimerBubble, 1, 200);
                Scale(CompactTimerBubbleScale, 1.0, 320, ExpandEase);
            }
            else
            {
                Fade(CompactTimerBubble, 0, 160);
                Scale(CompactTimerBubbleScale, 0.0, 240, FadeEase);
            }
        }

        private void CompactTimerBubble_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            GoExpanded();
            SwitchToTab(ActiveTab.Timer);
            if (_timerManager.IsStopwatchRunning && (!_timerManager.IsTimerRunning || _timerManager.SubMode == TimerSubMode.Stopwatch))
            {
                TimerSubStopwatch_Click(this, new RoutedEventArgs());
            }
            else
            {
                TimerSubCountdown_Click(this, new RoutedEventArgs());
            }
        }

        private void GenerateMonthlyCalendar()
        {
            try
            {
                var en = new System.Globalization.CultureInfo("en-US");
                DateTime now = DateTime.Now;

                CalWeekdayText.Text = now.ToString("dddd", en).ToUpperInvariant();
                CalDayNumberText.Text = now.Day.ToString();
                CalMonthYearText.Text = now.ToString("MMMM yyyy", en);
                CalMonthTitleText.Text = now.ToString("MMMM yyyy", en).ToUpperInvariant();

                CalDaysGrid.Children.Clear();

                DateTime firstDay = new DateTime(now.Year, now.Month, 1);
                int daysInMonth = DateTime.DaysInMonth(now.Year, now.Month);
                // Monday = 0, ..., Sunday = 6
                int startOffset = ((int)firstDay.DayOfWeek + 6) % 7;

                DateTime prevMonth = firstDay.AddMonths(-1);
                int daysInPrevMonth = DateTime.DaysInMonth(prevMonth.Year, prevMonth.Month);

                var dimBrush = Freeze(new SolidColorBrush(Color.FromRgb(70, 70, 78)));
                var normalBrush = Freeze(new SolidColorBrush(Color.FromRgb(229, 229, 234)));
                var todayBrush = Freeze(new SolidColorBrush(Color.FromRgb(255, 69, 58))); // Apple Red

                // 1. Previous month trailing days
                for (int i = startOffset - 1; i >= 0; i--)
                {
                    int dayNum = daysInPrevMonth - i;
                    var tb = new TextBlock
                    {
                        Text = dayNum.ToString(),
                        Foreground = dimBrush,
                        FontSize = 11.0,
                        FontWeight = FontWeights.Normal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 1.8, 0, 1.8)
                    };
                    CalDaysGrid.Children.Add(tb);
                }

                // 2. Current month days
                for (int day = 1; day <= daysInMonth; day++)
                {
                    if (day == now.Day)
                    {
                        var border = new Border
                        {
                            Width = 24,
                            Height = 24,
                            CornerRadius = new CornerRadius(12),
                            Background = todayBrush,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(0, 1, 0, 1)
                        };
                        var tb = new TextBlock
                        {
                            Text = day.ToString(),
                            Foreground = Brushes.White,
                            FontSize = 12.0,
                            FontWeight = FontWeights.Bold,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        border.Child = tb;
                        CalDaysGrid.Children.Add(border);
                    }
                    else
                    {
                        var tb = new TextBlock
                        {
                            Text = day.ToString(),
                            Foreground = normalBrush,
                            FontSize = 12.0,
                            FontWeight = FontWeights.SemiBold,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(0, 1.8, 0, 1.8)
                        };
                        CalDaysGrid.Children.Add(tb);
                    }
                }

                // 3. Next month leading days (fill up to 35 or 42 cells)
                int totalCells = CalDaysGrid.Children.Count;
                int targetCells = totalCells > 35 ? 42 : 35;
                int nextDay = 1;
                while (CalDaysGrid.Children.Count < targetCells)
                {
                    var tb = new TextBlock
                    {
                        Text = (nextDay++).ToString(),
                        Foreground = dimBrush,
                        FontSize = 11.0,
                        FontWeight = FontWeights.Normal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 1.8, 0, 1.8)
                    };
                    CalDaysGrid.Children.Add(tb);
                }
            }
            catch { }
        }

        #region Apple Clipboard Manager Tab
        private void UpdateClipboardUI()
        {
            try
            {
                var items = _clipboardManager.Items;
                ClipboardCountText.Text = items.Count.ToString();

                if (items.Count == 0)
                {
                    ClipboardEmptyState.Visibility = Visibility.Visible;
                    ClipboardScrollViewer.Visibility = Visibility.Collapsed;
                    ClipboardItemsPanel.Children.Clear();
                    return;
                }

                ClipboardEmptyState.Visibility = Visibility.Collapsed;
                ClipboardScrollViewer.Visibility = Visibility.Visible;
                ClipboardItemsPanel.Children.Clear();

                var itemBg = Freeze(new SolidColorBrush(Color.FromArgb(16, 255, 255, 255)));
                var itemHoverBg = Freeze(new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)));
                var itemBorder = Freeze(new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)));

                foreach (var item in items)
                {
                    var card = new Border
                    {
                        Background = itemBg,
                        BorderBrush = itemBorder,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(8),
                        Margin = new Thickness(0, 0, 0, 5),
                        Padding = new Thickness(9, 7, 8, 7),
                        Cursor = Cursors.Hand,
                        Tag = item.Id
                    };

                    card.MouseEnter += (s, e) => { if (card.Background == itemBg) card.Background = itemHoverBg; };
                    card.MouseLeave += (s, e) => { if (card.Background == itemHoverBg) card.Background = itemBg; };

                    var dock = new DockPanel();

                    // Left Column: Type indicator badge
                    UIElement typeBadge;
                    if (item.ItemType == ClipboardItemType.ColorHex && !string.IsNullOrEmpty(item.ColorHex))
                    {
                        try
                        {
                            var color = (Color)ColorConverter.ConvertFromString(item.ColorHex);
                            typeBadge = new Border
                            {
                                Width = 20,
                                Height = 20,
                                CornerRadius = new CornerRadius(10),
                                Background = new SolidColorBrush(color),
                                BorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255))),
                                BorderThickness = new Thickness(1.2),
                                Margin = new Thickness(0, 0, 8, 0),
                                VerticalAlignment = VerticalAlignment.Center,
                                ToolTip = item.ColorHex
                            };
                        }
                        catch
                        {
                            typeBadge = CreateTypePill("🎨", "#FF9F0A");
                        }
                    }
                    else if (item.ItemType == ClipboardItemType.Url)
                    {
                        typeBadge = CreateTypePill("🔗", "#0A84FF");
                    }
                    else if (item.ItemType == ClipboardItemType.Code)
                    {
                        typeBadge = CreateTypePill("💻", "#BF5AF2");
                    }
                    else
                    {
                        typeBadge = CreateTypePill("📝", "#8E8E93");
                    }

                    DockPanel.SetDock(typeBadge, Dock.Left);
                    dock.Children.Add(typeBadge);

                    // Right Column: Delete Button
                    var delBtn = new Button
                    {
                        Style = (Style)FindResource("MiniGearButtonStyle"),
                        Width = 22,
                        Height = 22,
                        Margin = new Thickness(6, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        ToolTip = "Delete from Clipboard",
                        Tag = item.Id
                    };
                    var delPath = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M18 6L6 18M6 6l12 12"),
                        Stroke = Freeze(new SolidColorBrush(Color.FromRgb(142, 142, 147))),
                        StrokeThickness = 1.6,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        Width = 9,
                        Height = 9,
                        Stretch = Stretch.Uniform
                    };
                    delBtn.Content = delPath;
                    delBtn.Click += (s, e) =>
                    {
                        e.Handled = true;
                        _clipboardManager.RemoveItem(item.Id);
                    };

                    DockPanel.SetDock(delBtn, Dock.Right);
                    dock.Children.Add(delBtn);

                    // Center: Snippet + Relative Time / Stats
                    var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

                    string cleanText = item.Content.Replace("\r", "").Replace("\n", " ⏎ ");
                    var previewTb = new TextBlock
                    {
                        Text = cleanText,
                        Foreground = Brushes.White,
                        FontSize = 11.5,
                        FontWeight = FontWeights.Medium,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        MaxHeight = 32
                    };
                    textStack.Children.Add(previewTb);

                    var metaStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2.5, 0, 0) };
                    var timeTb = new TextBlock
                    {
                        Text = item.GetRelativeTime(),
                        Foreground = Freeze(new SolidColorBrush(Color.FromRgb(142, 142, 147))),
                        FontSize = 9.5,
                        FontWeight = FontWeights.Normal
                    };
                    var dotTb = new TextBlock
                    {
                        Text = " • ",
                        Foreground = Freeze(new SolidColorBrush(Color.FromRgb(90, 90, 100))),
                        FontSize = 9.5
                    };
                    string lengthStr = item.LineCount > 1 ? $"{item.LineCount} lines" : $"{item.CharCount} chars";
                    var lenTb = new TextBlock
                    {
                        Text = lengthStr,
                        Foreground = Freeze(new SolidColorBrush(Color.FromRgb(142, 142, 147))),
                        FontSize = 9.5
                    };
                    metaStack.Children.Add(timeTb);
                    metaStack.Children.Add(dotTb);
                    metaStack.Children.Add(lenTb);

                    textStack.Children.Add(metaStack);
                    dock.Children.Add(textStack);

                    card.Child = dock;

                    // Clicking the card copies it to clipboard and shows feedback
                    card.MouseLeftButtonDown += (s, e) =>
                    {
                        e.Handled = true;
                        _clipboardManager.CopyToClipboard(item.Content);
                        FlashCardCopied(card);
                    };

                    ClipboardItemsPanel.Children.Add(card);
                }
            }
            catch { }
        }

        private static Border CreateTypePill(string icon, string hexColor)
        {
            var c = (Color)ColorConverter.ConvertFromString(hexColor);
            var b = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(6),
                Background = Freeze(new SolidColorBrush(Color.FromArgb(36, c.R, c.G, c.B))),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var tb = new TextBlock
            {
                Text = icon,
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            b.Child = tb;
            return b;
        }

        private void FlashCardCopied(Border card)
        {
            var greenFlash = Freeze(new SolidColorBrush(Color.FromArgb(60, 48, 209, 88)));
            var origBg = card.Background;
            card.Background = greenFlash;

            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                card.Background = origBg;
            };
            timer.Start();

            // In-place Copied Toast animation
            if (ClipboardCopiedToast != null)
            {
                ClipboardCopiedToast.BeginAnimation(OpacityProperty, null);
                var fadeIn = new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)) { EasingFunction = FadeEase };
                ClipboardCopiedToast.BeginAnimation(OpacityProperty, fadeIn);

                var toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1100) };
                toastTimer.Tick += (_, _) =>
                {
                    toastTimer.Stop();
                    var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(280)) { EasingFunction = FadeEase };
                    ClipboardCopiedToast.BeginAnimation(OpacityProperty, fadeOut);
                };
                toastTimer.Start();
            }
        }

        private void ClipboardClear_Click(object sender, RoutedEventArgs e)
        {
            _clipboardManager.ClearAll();
        }
        #endregion
        #endregion

        private bool _isSettingsOpen = false;

        private void OpenSettings_Click(object sender, RoutedEventArgs e)
        {
            if (_isSettingsOpen) return;
            _isSettingsOpen = true;

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            TimeSpan dur = TimeSpan.FromMilliseconds(280);

            // Animate Notch Height Taller for Settings Page (Apple Dynamic Height Morph)
            double targetH = SettingsManager.Current.EnableBlur ? 580 : 540;
            MorphNotch(440, targetH, 28, 26, TimeSpan.FromMilliseconds(420), ExpandEase);

            // Ensure SettingsPageView is visible and active
            SettingsPageView.Visibility = Visibility.Visible;
            SettingsPageView.IsHitTestVisible = true;

            UpdateThemeSegmentButtons();
            UpdateThemeSelectionUI();
            UpdateIslandStyleUI();
            UpdateFontTilesUI(SettingsManager.Current.FontFamilyId);

            // Slide Main Content Page Out to Left
            var mainSlide = new DoubleAnimation(-35, dur) { EasingFunction = ease };
            var mainFade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease };
            mainFade.Completed += (_, _) =>
            {
                if (_isSettingsOpen)
                {
                    MainContentPage.Visibility = Visibility.Collapsed;
                }
            };
            MainPageTransform.BeginAnimation(TranslateTransform.XProperty, mainSlide);
            MainContentPage.BeginAnimation(OpacityProperty, mainFade);
            MainContentPage.IsHitTestVisible = false;

            // Frosted blur-in effect on entrance (Performance safe, detaches immediately on complete)
            var blur = new BlurEffect { Radius = 10, RenderingBias = RenderingBias.Performance };
            SettingsPageView.Effect = blur;
            var blurAnim = new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease };
            blurAnim.Completed += (_, _) => SettingsPageView.Effect = null;
            blur.BeginAnimation(BlurEffect.RadiusProperty, blurAnim);

            // Slide Settings Page In from Right
            SettingsPageTransform.X = 35;
            var setSlide = new DoubleAnimation(0, dur) { EasingFunction = ease };
            var setFade = new DoubleAnimation(1, dur) { EasingFunction = ease };
            SettingsPageTransform.BeginAnimation(TranslateTransform.XProperty, setSlide);
            SettingsPageView.BeginAnimation(OpacityProperty, setFade);
        }

        private void CloseSettings_Click(object sender, RoutedEventArgs e)
        {
            if (!_isSettingsOpen) return;
            _isSettingsOpen = false;

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            TimeSpan dur = TimeSpan.FromMilliseconds(280);

            // Animate Notch Height Back to Normal Expanded Size (or active tab height)
            double returnH = GetTabExpandedHeight(_currentTab);
            MorphNotch(440, returnH, 28, 26, TimeSpan.FromMilliseconds(380), CollapseEase);

            // Ensure MainContentPage is visible before animating in
            MainContentPage.Visibility = Visibility.Visible;
            MainContentPage.IsHitTestVisible = true;

            // Slide Settings Page Out to Right
            var setSlide = new DoubleAnimation(35, dur) { EasingFunction = ease };
            var setFade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease };
            setFade.Completed += (_, _) =>
            {
                if (!_isSettingsOpen)
                {
                    SettingsPageView.Visibility = Visibility.Collapsed;
                    SettingsPageTransform.BeginAnimation(TranslateTransform.XProperty, null);
                    SettingsPageTransform.X = 40;
                    SettingsPageView.BeginAnimation(OpacityProperty, null);
                    SettingsPageView.Opacity = 0;
                    SettingsPageView.Effect = null;
                }
            };
            SettingsPageTransform.BeginAnimation(TranslateTransform.XProperty, setSlide);
            SettingsPageView.BeginAnimation(OpacityProperty, setFade);
            SettingsPageView.IsHitTestVisible = false;

            // Slide Main Content Page In from Left
            MainPageTransform.X = -35;
            var mainSlide = new DoubleAnimation(0, dur) { EasingFunction = ease };
            var mainFade = new DoubleAnimation(1, dur) { EasingFunction = ease };
            mainFade.Completed += (_, _) =>
            {
                if (!_isSettingsOpen)
                {
                    MainPageTransform.BeginAnimation(TranslateTransform.XProperty, null);
                    MainPageTransform.X = 0;
                    MainContentPage.BeginAnimation(OpacityProperty, null);
                    MainContentPage.Opacity = 1;
                }
            };
            MainPageTransform.BeginAnimation(TranslateTransform.XProperty, mainSlide);
            MainContentPage.BeginAnimation(OpacityProperty, mainFade);
        }

        private void StartupToggle_Click(object sender, RoutedEventArgs e)
        {
            SettingsManager.SetStartup(StartupToggle.IsChecked == true);
        }

        private void PinToggle_Click(object sender, RoutedEventArgs e)
        {
            _isPinned = PinToggle.IsChecked == true;
            SettingsManager.Current.IsPinned = _isPinned;
            SettingsManager.Save();
        }

        private void CompactClockToggle_Click(object sender, RoutedEventArgs e)
        {
            SettingsManager.Current.CompactShowClock = CompactClockToggle.IsChecked == true;
            SettingsManager.Save();
            ApplyCompactElementsVisibility();
        }

        private void CompactDateToggle_Click(object sender, RoutedEventArgs e)
        {
            SettingsManager.Current.CompactShowDate = CompactDateToggle.IsChecked == true;
            SettingsManager.Save();
            ApplyCompactElementsVisibility();
        }

        private void CompactBatteryToggle_Click(object sender, RoutedEventArgs e)
        {
            bool enabled = CompactBatteryToggle.IsChecked == true;
            SettingsManager.Current.CompactShowBattery = enabled;
            SettingsManager.Current.ShowBattery = enabled;
            SettingsManager.Save();
            ApplyCompactElementsVisibility();
        }

        private void CompactWeatherToggle_Click(object sender, RoutedEventArgs e)
        {
            SettingsManager.Current.CompactShowWeather = CompactWeatherToggle.IsChecked == true;
            SettingsManager.Save();
            ApplyCompactElementsVisibility();
        }

        private void CompactShelfToggle_Click(object sender, RoutedEventArgs e)
        {
            SettingsManager.Current.CompactShowShelfPill = CompactShelfToggle.IsChecked == true;
            SettingsManager.Save();
            ApplyCompactElementsVisibility();
        }

        private void BlurToggle_Click(object sender, RoutedEventArgs e)
        {
            bool enabled = BlurToggle.IsChecked == true;
            SettingsManager.Current.EnableBlur = enabled;
            BlurSliderRow.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            ApplyBlurEffect(enabled, BlurSlider.Value);
            if (enabled && _state == IslandState.Expanded) UpdateBlurLayer(true);
            SettingsManager.Save();

            if (_isSettingsOpen)
            {
                double targetH = enabled ? 550 : 510;
                MorphNotch(440, targetH, 28, 26, TimeSpan.FromMilliseconds(320), enabled ? ExpandEase : CollapseEase);
            }
        }

        private void BlurSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (BlurPercentText == null) return;
            int val = (int)Math.Round(e.NewValue);
            BlurPercentText.Text = $"%{val}";
            if (SettingsManager.Current.EnableBlur)
            {
                SettingsManager.Current.BlurLevel = val;
                ApplyBlurEffect(true, val);
                SettingsManager.Save();
            }
        }

        #region Font Family Selection
        private static FontFamily ResolveFontFamily(string fontId)
        {
            try
            {
                if (string.Equals(fontId, "segoe", StringComparison.OrdinalIgnoreCase))
                {
                    return new FontFamily("Segoe UI Variable, Segoe UI, -apple-system, sans-serif");
                }

                string fontsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Fonts");
                if (!Directory.Exists(fontsDir))
                {
                    string devDir = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Fonts"));
                    if (Directory.Exists(devDir))
                        fontsDir = devDir;
                }

                if (Directory.Exists(fontsDir))
                {
                    var baseUri = new Uri(fontsDir.EndsWith(Path.DirectorySeparatorChar.ToString()) ? fontsDir : fontsDir + Path.DirectorySeparatorChar);
                    return fontId?.ToLowerInvariant() switch
                    {
                        "poppins" => new FontFamily(baseUri, "./#Poppins"),
                        "jetbrains" => new FontFamily(baseUri, "./#JetBrains Mono"),
                        _ => new FontFamily(baseUri, "./#Inter")
                    };
                }
            }
            catch { }

            return fontId?.ToLowerInvariant() switch
            {
                "poppins" => new FontFamily("Poppins, sans-serif"),
                "jetbrains" => new FontFamily("JetBrains Mono, Consolas, monospace"),
                "segoe" => new FontFamily("Segoe UI Variable, Segoe UI, sans-serif"),
                _ => new FontFamily("Inter, -apple-system, Segoe UI Variable, sans-serif")
            };
        }

        private void InitializeFontPreviews()
        {
            try
            {
                if (FontPreviewInterTitle != null) FontPreviewInterTitle.FontFamily = ResolveFontFamily("inter");
                if (FontPreviewSegoeTitle != null) FontPreviewSegoeTitle.FontFamily = ResolveFontFamily("segoe");
                if (FontPreviewPoppinsTitle != null) FontPreviewPoppinsTitle.FontFamily = ResolveFontFamily("poppins");
                if (FontPreviewJetBrainsTitle != null) FontPreviewJetBrainsTitle.FontFamily = ResolveFontFamily("jetbrains");
            }
            catch { }
        }

        private void ApplyFontFamily(string fontId)
        {
            try
            {
                FontFamily family = ResolveFontFamily(fontId);
                this.FontFamily = family;
            }
            catch { }

            InitializeFontPreviews();
            UpdateFontTilesUI(fontId);
        }

        private void UpdateFontTilesUI(string activeFontId)
        {
            var tiles = new (Border? tile, string id, string name)[]
            {
                (FontTileInter, "inter", "Inter"),
                (FontTileSegoe, "segoe", "Segoe UI"),
                (FontTilePoppins, "poppins", "Poppins"),
                (FontTileJetBrains, "jetbrains", "JetBrains Mono")
            };

            foreach (var (tile, id, name) in tiles)
            {
                if (tile == null) continue;
                bool isSelected = id == activeFontId;
                tile.Background = isSelected ? Freeze(new SolidColorBrush(Color.FromArgb(40, 10, 132, 255))) : Freeze(new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)));
                tile.BorderBrush = isSelected ? Freeze(new SolidColorBrush(Color.FromRgb(10, 132, 255))) : Freeze(new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)));
                tile.BorderThickness = new Thickness(isSelected ? 1.5 : 1.0);

                if (isSelected && SelectedFontNameText != null)
                {
                    SelectedFontNameText.Text = name;
                }
            }
        }

        private void FontTile_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.Tag is string fontId)
            {
                SettingsManager.Current.FontFamilyId = fontId;
                SettingsManager.Save();
                ApplyFontFamily(fontId);
            }
        }
        #endregion

        #region Island Style Selection (Notch vs Pill)
        private void ApplyIslandStyle(bool animated = false)
        {
            bool isPill = string.Equals(SettingsManager.Current?.IslandStyle, "pill", StringComparison.OrdinalIgnoreCase);
            double topMargin = isPill ? 10.0 : 0.0;

            if (animated)
            {
                var dur = TimeSpan.FromMilliseconds(320);
                var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };

                var compactMarginAnim = new ThicknessAnimation(
                    CompactView.Margin,
                    new Thickness(0, topMargin, 0, 0),
                    dur) { EasingFunction = ease };
                CompactView.BeginAnimation(FrameworkElement.MarginProperty, compactMarginAnim);

                var notifMarginAnim = new ThicknessAnimation(
                    NotificationView.Margin,
                    new Thickness(0, topMargin, 0, 0),
                    dur) { EasingFunction = ease };
                NotificationView.BeginAnimation(FrameworkElement.MarginProperty, notifMarginAnim);

                var expandedMarginAnim = new ThicknessAnimation(
                    ExpandedView.Margin,
                    new Thickness(0, isPill ? 22 : 14, 0, 10),
                    dur) { EasingFunction = ease };
                ExpandedView.BeginAnimation(FrameworkElement.MarginProperty, expandedMarginAnim);
            }
            else
            {
                CompactView.Margin = new Thickness(0, topMargin, 0, 0);
                NotificationView.Margin = new Thickness(0, topMargin, 0, 0);
                ExpandedView.Margin = new Thickness(0, isPill ? 22 : 14, 0, 10);
            }

            UpdateNotch(1.0);
            UpdateIslandStyleUI();
        }

        private void UpdateIslandStyleUI()
        {
            bool isPill = string.Equals(SettingsManager.Current?.IslandStyle, "pill", StringComparison.OrdinalIgnoreCase);

            if (StyleTileNotch != null)
            {
                StyleTileNotch.Background = !isPill ? Freeze(new SolidColorBrush(Color.FromArgb(40, 10, 132, 255))) : Freeze(new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)));
                StyleTileNotch.BorderBrush = !isPill ? Freeze(new SolidColorBrush(Color.FromRgb(10, 132, 255))) : Freeze(new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)));
                StyleTileNotch.BorderThickness = new Thickness(!isPill ? 1.5 : 1.0);
            }

            if (StyleTilePill != null)
            {
                StyleTilePill.Background = isPill ? Freeze(new SolidColorBrush(Color.FromArgb(40, 10, 132, 255))) : Freeze(new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)));
                StyleTilePill.BorderBrush = isPill ? Freeze(new SolidColorBrush(Color.FromRgb(10, 132, 255))) : Freeze(new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)));
                StyleTilePill.BorderThickness = new Thickness(isPill ? 1.5 : 1.0);
            }

            if (SelectedIslandStyleNameText != null)
            {
                SelectedIslandStyleNameText.Text = isPill ? "Pill (Floating Bar)" : "Notch (Attached to Top)";
            }
        }

        private void StyleTile_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.Tag is string style)
            {
                SettingsManager.Current.IslandStyle = style;
                SettingsManager.Save();
                ApplyIslandStyle(animated: true);
            }
        }
        #endregion

        #region Island Custom Appearance Themes (Apple Grade Curated Colors - Open vs Closed)
        private record IslandTheme(string Id, string Name, Brush BackgroundBrush, Brush BlurTintBrush);

        private static LinearGradientBrush CreateGradient(Color c1, Color c2, Color? c3 = null, Point? start = null, Point? end = null)
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = start ?? new Point(0, 0),
                EndPoint = end ?? new Point(1, 1)
            };
            if (c3.HasValue)
            {
                brush.GradientStops.Add(new GradientStop(c1, 0.0));
                brush.GradientStops.Add(new GradientStop(c2, 0.48));
                brush.GradientStops.Add(new GradientStop(c3.Value, 1.0));
            }
            else
            {
                brush.GradientStops.Add(new GradientStop(c1, 0.0));
                brush.GradientStops.Add(new GradientStop(c2, 1.0));
            }
            brush.Freeze();
            return brush;
        }

        private static readonly Dictionary<string, IslandTheme> AvailableThemes = new()
        {
            // --- 1. SOLID COLORS (Minimal Shades) ---
            ["oled_black"] = new IslandTheme(
                "oled_black",
                "Black",
                Freeze(new SolidColorBrush(Color.FromRgb(0, 0, 0))), // Pure black
                Freeze(new SolidColorBrush(Color.FromRgb(0, 0, 0)))
            ),
            ["space_gray"] = new IslandTheme(
                "space_gray",
                "Space Gray",
                Freeze(new SolidColorBrush(Color.FromRgb(24, 24, 28))),
                Freeze(new SolidColorBrush(Color.FromRgb(20, 20, 24)))
            ),
            ["solid_navy"] = new IslandTheme(
                "solid_navy",
                "Deep Navy",
                Freeze(new SolidColorBrush(Color.FromRgb(8, 14, 28))),
                Freeze(new SolidColorBrush(Color.FromRgb(8, 14, 28)))
            ),
            ["solid_forest"] = new IslandTheme(
                "solid_forest",
                "Dark Forest",
                Freeze(new SolidColorBrush(Color.FromRgb(6, 22, 14))),
                Freeze(new SolidColorBrush(Color.FromRgb(6, 22, 14)))
            ),

            // --- 2. DARK GRADIENTS (Atmospheric Gradients) ---
            ["midnight_navy"] = new IslandTheme(
                "midnight_navy",
                "Midnight Navy",
                CreateGradient(Color.FromRgb(18, 36, 74), Color.FromRgb(10, 20, 48), Color.FromRgb(3, 7, 18)),
                Freeze(new SolidColorBrush(Color.FromRgb(8, 16, 36)))
            ),
            ["aurora_borealis"] = new IslandTheme(
                "aurora_borealis",
                "Aurora Borealis",
                CreateGradient(Color.FromRgb(12, 50, 36), Color.FromRgb(8, 32, 40), Color.FromRgb(2, 12, 18)),
                Freeze(new SolidColorBrush(Color.FromRgb(6, 26, 24)))
            ),
            ["deep_violet"] = new IslandTheme(
                "deep_violet",
                "Cosmic Violet",
                CreateGradient(Color.FromRgb(50, 16, 68), Color.FromRgb(30, 8, 42), Color.FromRgb(8, 2, 16)),
                Freeze(new SolidColorBrush(Color.FromRgb(24, 6, 34)))
            ),
            ["sunset_crimson"] = new IslandTheme(
                "sunset_crimson",
                "Sunset Crimson",
                CreateGradient(Color.FromRgb(58, 14, 22), Color.FromRgb(36, 8, 14), Color.FromRgb(10, 2, 4)),
                Freeze(new SolidColorBrush(Color.FromRgb(28, 6, 10)))
            ),
            ["cyber_night"] = new IslandTheme(
                "cyber_night",
                "Cyberpunk",
                CreateGradient(Color.FromRgb(34, 16, 84), Color.FromRgb(46, 8, 50), Color.FromRgb(10, 3, 22)),
                Freeze(new SolidColorBrush(Color.FromRgb(18, 6, 36)))
            ),
            ["abyssal_ocean"] = new IslandTheme(
                "abyssal_ocean",
                "Abyssal Ocean",
                CreateGradient(Color.FromRgb(10, 40, 52), Color.FromRgb(6, 24, 34), Color.FromRgb(1, 8, 14)),
                Freeze(new SolidColorBrush(Color.FromRgb(4, 18, 26)))
            ),
            ["cyber_amber"] = new IslandTheme(
                "cyber_amber",
                "Amber Glow",
                CreateGradient(Color.FromRgb(54, 28, 6), Color.FromRgb(32, 14, 2), Color.FromRgb(10, 4, 0)),
                Freeze(new SolidColorBrush(Color.FromRgb(26, 12, 2)))
            ),
            ["glacier_cyan"] = new IslandTheme(
                "glacier_cyan",
                "Glacier Cyan",
                CreateGradient(Color.FromRgb(14, 44, 62), Color.FromRgb(8, 26, 38), Color.FromRgb(2, 8, 16)),
                Freeze(new SolidColorBrush(Color.FromRgb(6, 20, 30)))
            ),

            // Backwards compatibility fallbacks
            ["emerald_forest"] = new IslandTheme(
                "emerald_forest",
                "Dark Forest",
                Freeze(new SolidColorBrush(Color.FromRgb(6, 22, 14))),
                Freeze(new SolidColorBrush(Color.FromRgb(6, 22, 14)))
            ),
            ["rose_gold"] = new IslandTheme(
                "rose_gold",
                "Rose Gold",
                CreateGradient(Color.FromRgb(56, 18, 30), Color.FromRgb(34, 10, 18), Color.FromRgb(10, 2, 6)),
                Freeze(new SolidColorBrush(Color.FromRgb(26, 8, 14)))
            )
        };

        private bool _themeTargetIsExpanded = true;

        private void ApplyCurrentStateTheme(bool isExpanded)
        {
            string themeId = isExpanded
                ? (string.IsNullOrEmpty(SettingsManager.Current.ExpandedThemeId) ? "midnight_navy" : SettingsManager.Current.ExpandedThemeId)
                : (string.IsNullOrEmpty(SettingsManager.Current.CompactThemeId) ? "oled_black" : SettingsManager.Current.CompactThemeId);

            ApplyThemeBrush(themeId);
        }

        private void ApplyThemeBrush(string? themeId)
        {
            if (string.IsNullOrEmpty(themeId) || !AvailableThemes.TryGetValue(themeId, out var theme))
            {
                themeId = "oled_black";
                theme = AvailableThemes["oled_black"];
            }

            Island.Background = theme.BackgroundBrush;
            BlurTintBorder.Background = theme.BlurTintBrush;
        }

        private void ThemeTargetExpanded_Click(object sender, RoutedEventArgs e)
        {
            _themeTargetIsExpanded = true;
            UpdateThemeSegmentButtons();
            UpdateThemeSelectionUI();
            UpdateFontTilesUI(SettingsManager.Current.FontFamilyId);
        }

        private void ThemeTargetCompact_Click(object sender, RoutedEventArgs e)
        {
            _themeTargetIsExpanded = false;
            UpdateThemeSegmentButtons();
            UpdateThemeSelectionUI();
            UpdateFontTilesUI(SettingsManager.Current.FontFamilyId);
        }

        private void UpdateThemeSegmentButtons()
        {
            var activeBg = Freeze(new SolidColorBrush(Color.FromArgb(52, 255, 255, 255)));
            ThemeTargetExpandedBtn.Background = _themeTargetIsExpanded ? activeBg : Brushes.Transparent;
            ThemeTargetExpandedText.Foreground = _themeTargetIsExpanded ? Brushes.White : InactiveTabText;
            ThemeTargetExpandedText.FontWeight = _themeTargetIsExpanded ? FontWeights.Bold : FontWeights.SemiBold;

            ThemeTargetCompactBtn.Background = !_themeTargetIsExpanded ? activeBg : Brushes.Transparent;
            ThemeTargetCompactText.Foreground = !_themeTargetIsExpanded ? Brushes.White : InactiveTabText;
            ThemeTargetCompactText.FontWeight = !_themeTargetIsExpanded ? FontWeights.Bold : FontWeights.SemiBold;
        }

        private void UpdateThemeSelectionUI()
        {
            string targetId = _themeTargetIsExpanded
                ? SettingsManager.Current.ExpandedThemeId
                : SettingsManager.Current.CompactThemeId;

            if (string.IsNullOrEmpty(targetId) || !AvailableThemes.ContainsKey(targetId))
            {
                targetId = _themeTargetIsExpanded ? "midnight_navy" : "oled_black";
            }

            if (SelectedThemeNameText != null)
            {
                string targetLabel = _themeTargetIsExpanded ? "Expanded" : "Compact";
                string themeName = AvailableThemes.TryGetValue(targetId, out var t) ? t.Name : "Black";
                SelectedThemeNameText.Text = $"{targetLabel}: {themeName}";
            }

            var tiles = new (string id, Border? tile, TextBlock? check)[]
            {
                // 1. Düz Renkler
                ("oled_black", ThemeTile_oled_black, ThemeCheck_oled_black),
                ("space_gray", ThemeTile_space_gray, ThemeCheck_space_gray),
                ("solid_navy", ThemeTile_solid_navy, ThemeCheck_solid_navy),
                ("solid_forest", ThemeTile_solid_forest, ThemeCheck_solid_forest),

                // 2. Koyu Gradyanlar
                ("midnight_navy", ThemeTile_midnight_navy, ThemeCheck_midnight_navy),
                ("aurora_borealis", ThemeTile_aurora_borealis, ThemeCheck_aurora_borealis),
                ("deep_violet", ThemeTile_deep_violet, ThemeCheck_deep_violet),
                ("sunset_crimson", ThemeTile_sunset_crimson, ThemeCheck_sunset_crimson),
                ("cyber_night", ThemeTile_cyber_night, ThemeCheck_cyber_night),
                ("abyssal_ocean", ThemeTile_abyssal_ocean, ThemeCheck_abyssal_ocean),
                ("cyber_amber", ThemeTile_cyber_amber, ThemeCheck_cyber_amber),
                ("glacier_cyan", ThemeTile_glacier_cyan, ThemeCheck_glacier_cyan)
            };

            var activeBorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(10, 132, 255)));
            var activeBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(40, 10, 132, 255)));
            var inactiveBorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)));
            var inactiveBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)));

            foreach (var item in tiles)
            {
                if (item.tile == null) continue;
                bool isSelected = item.id.Equals(targetId, StringComparison.OrdinalIgnoreCase);

                item.tile.BorderBrush = isSelected ? activeBorderBrush : inactiveBorderBrush;
                item.tile.BorderThickness = isSelected ? new Thickness(1.5) : new Thickness(1);
                item.tile.Background = isSelected ? activeBgBrush : inactiveBgBrush;

                if (item.check != null)
                {
                    item.check.Visibility = isSelected ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        private void ThemeTile_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement el && el.Tag is string themeId)
            {
                if (_themeTargetIsExpanded)
                {
                    SettingsManager.Current.ExpandedThemeId = themeId;
                    ApplyThemeBrush(themeId);
                }
                else
                {
                    SettingsManager.Current.CompactThemeId = themeId;
                    if (_state == IslandState.Compact)
                    {
                        ApplyThemeBrush(themeId);
                    }
                }

                SettingsManager.Save();
                UpdateThemeSelectionUI();
            }
        }
        #endregion

        private void TestNotification_Click(object sender, RoutedEventArgs e)
            => ShowNotification("WhatsApp", "John: Are we meeting tonight?", NotificationType.General);

        private void TestChargingNotification_Click(object sender, RoutedEventArgs e)
            => ShowNotification("Charging", "85% • Power Connected", NotificationType.Charging);

        private void TestHeadphoneNotification_Click(object sender, RoutedEventArgs e)
            => ShowNotification("Connected", "AirPods Pro", NotificationType.Headphones);

        private void TestBluetoothNotification_Click(object sender, RoutedEventArgs e)
            => ShowNotification("Connected", "Logitech MX Master 3S", NotificationType.Bluetooth);

        private void ExitApp_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

        #region Ada Rafı (Quick Drop Shelf - Drag & Drop)
        private void DragWatchdogTimer_Tick(object? sender, EventArgs e)
        {
            if (!_isDropTargetActive)
            {
                _dragWatchdogTimer.Stop();
                return;
            }

            // If mouse button was released anywhere (or ESC was pressed to cancel drag)
            bool isLeftButtonDown = (GetAsyncKeyState(0x01) & 0x8000) != 0;
            if (!isLeftButtonDown)
            {
                _dragWatchdogTimer.Stop();
                ShowDropTarget(false);
                return;
            }

            // Check if cursor moved away from the Island landing zone
            if (GetCursorPos(out POINT_API ptScreen))
            {
                try
                {
                    Point winOrigin = PointToScreen(new Point(0, 0));
                    var dpi = VisualTreeHelper.GetDpi(this);
                    double relX = (ptScreen.x - winOrigin.X) / dpi.DpiScaleX;
                    double relY = (ptScreen.y - winOrigin.Y) / dpi.DpiScaleY;

                    // If outside the island drop area
                    if (relX < -20 || relY < -20 || relX > (WindowW + 20) || relY > 165)
                    {
                        _dragWatchdogTimer.Stop();
                        ShowDropTarget(false);
                    }
                }
                catch
                {
                    _dragWatchdogTimer.Stop();
                    ShowDropTarget(false);
                }
            }
        }

        private void Window_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                if (_isTucked) Untuck();
                ShowDropTarget(true);
                e.Handled = true;
            }
        }

        private void Window_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                if (!_isDropTargetActive) ShowDropTarget(true);
                e.Handled = true;
            }
        }

        private void Window_DragLeave(object sender, DragEventArgs e)
        {
            if (GetCursorPos(out POINT_API ptScreen))
            {
                try
                {
                    Point winOrigin = PointToScreen(new Point(0, 0));
                    var dpi = VisualTreeHelper.GetDpi(this);
                    double relX = (ptScreen.x - winOrigin.X) / dpi.DpiScaleX;
                    double relY = (ptScreen.y - winOrigin.Y) / dpi.DpiScaleY;
                    if (relX < -10 || relY < -10 || relX > (WindowW + 10) || relY > 160)
                    {
                        ShowDropTarget(false);
                    }
                }
                catch
                {
                    ShowDropTarget(false);
                }
            }
            else
            {
                ShowDropTarget(false);
            }
        }

        private void Window_Drop(object sender, DragEventArgs e)
        {
            _dragWatchdogTimer.Stop();
            _isDropTargetActive = false;
            Fade(DropTargetOverlay, 0, 160);
            DropTargetOverlay.IsHitTestVisible = false;
            DropTargetOverlay.Visibility = Visibility.Collapsed;

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                {
                    AddFilesToShelf(files);
                }
                e.Handled = true;
            }
            else
            {
                ShowDropTarget(false);
            }
        }

        private void DropTargetOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ShowDropTarget(false);
        }

        private void ShowDropTarget(bool show)
        {
            if (show)
            {
                if (_isDropTargetActive) return;
                _isDropTargetActive = true;
                _dragWatchdogTimer.Start();

                DropTargetOverlay.Visibility = Visibility.Visible;
                DropTargetOverlay.IsHitTestVisible = false; // Never block tunneling mouse drop events
                Fade(DropTargetOverlay, 1, 200);

                if (_state == IslandState.Compact)
                {
                    MorphNotch(440, 140, 24, 24, TimeSpan.FromMilliseconds(320), ExpandEase);
                    Fade(CompactView, 0, 100);
                }
            }
            else
            {
                if (!_isDropTargetActive && DropTargetOverlay.Opacity == 0 && DropTargetOverlay.Visibility == Visibility.Collapsed) return;
                _isDropTargetActive = false;
                _dragWatchdogTimer.Stop();

                Fade(DropTargetOverlay, 0, 180);
                DropTargetOverlay.IsHitTestVisible = false;

                var hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(190) };
                hideTimer.Tick += (_, _) =>
                {
                    hideTimer.Stop();
                    if (!_isDropTargetActive)
                    {
                        DropTargetOverlay.Visibility = Visibility.Collapsed;
                    }
                };
                hideTimer.Start();

                if (_state == IslandState.Compact)
                {
                    double compactW = GetCompactWidth();
                    CompactView.Width = compactW;
                    MorphNotch(compactW, 34, 16, 22, TimeSpan.FromMilliseconds(320), CollapseEase);
                    Fade(CompactView, 1, 200, 60);
                }
                else if (_state == IslandState.Expanded)
                {
                    MorphNotch(440, GetTabExpandedHeight(_currentTab), 28, 26, TimeSpan.FromMilliseconds(320), CollapseEase);
                    Fade(ExpandedView, 1, 200, 60);
                }
            }
        }

        public void AddFilesToShelf(string[] filePaths)
        {
            int addedCount = 0;
            foreach (var path in filePaths)
            {
                if (!System.IO.File.Exists(path) && !System.IO.Directory.Exists(path)) continue;

                var existing = _shelfItems.FirstOrDefault(i => i.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    _shelfItems.Remove(existing);
                    _shelfItems.Insert(0, existing);
                    addedCount++;
                }
                else
                {
                    var item = ShelfItem.FromFilePath(path);
                    _shelfItems.Insert(0, item);
                    addedCount++;
                }
            }

            if (addedCount > 0 || _shelfItems.Count > 0)
            {
                _state = IslandState.Expanded;
                _collapseTimer.Stop();
                UpdateBlurLayer(true);

                UpdateShelfUI();

                double targetH = GetTabExpandedHeight(_currentTab);
                MorphNotch(440, targetH, 28, 26, TimeSpan.FromMilliseconds(420), ExpandEase);

                Fade(CompactView, 0, 100);
                Fade(ExpandedView, 1, 200, 40);
                ExpandedView.IsHitTestVisible = true;
                Scale(ExpandedScale, 1.0, 420, ExpandEase);
            }
        }

        private void TestAddFileToShelf_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "IslandShelfDemo");
                System.IO.Directory.CreateDirectory(tempDir);
                string testFile1 = System.IO.Path.Combine(tempDir, "Photo_IslandShelf.png");
                string testFile2 = System.IO.Path.Combine(tempDir, "Report_Presentation.pdf");

                if (!System.IO.File.Exists(testFile1))
                {
                    System.IO.File.WriteAllBytes(testFile1, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
                }
                if (!System.IO.File.Exists(testFile2))
                {
                    System.IO.File.WriteAllText(testFile2, "Island Shelf Test Document");
                }

                CloseSettings_Click(sender, e);
                AddFilesToShelf(new[] { testFile1, testFile2 });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ShelfTest] Error: {ex.Message}");
            }
        }

        private void ClearShelf_Click(object sender, RoutedEventArgs e)
        {
            _shelfItems.Clear();
            UpdateShelfUI();

            if (_state == IslandState.Expanded)
            {
                MorphNotch(440, GetTabExpandedHeight(_currentTab), 28, 26, TimeSpan.FromMilliseconds(350), ExpandEase);
            }
        }

        #region Quick Screenshot & Snipping Tool Integration (Win + Shift + S)
        private bool _isAwaitingScreenshot = false;
        private DispatcherTimer? _screenshotWatchdog;
        private DateTime _lastScreenshotCapturedTime = DateTime.MinValue;

        private void QuickScreenshot_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _isAwaitingScreenshot = true;

                // Seamlessly tuck island up into bezel so it doesn't block the screen during snipping
                TuckAway();

                // Safety watchdog in case user hits ESC to cancel snipping
                _screenshotWatchdog?.Stop();
                _screenshotWatchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(35) };
                _screenshotWatchdog.Tick += (_, _) =>
                {
                    _screenshotWatchdog.Stop();
                    _isAwaitingScreenshot = false;
                    Untuck();
                };
                _screenshotWatchdog.Start();

                // Launch Windows Snipping Tool rectangular area clip (native ms-screenclip, same as Win+Shift+S)
                Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true });
            }
            catch
            {
                _isAwaitingScreenshot = false;
                Untuck();
                ShowNotification("Screen Snip", "You can use the Win + Shift + S shortcut.", NotificationType.General);
            }
        }

        private async void CheckForScreenshotOnClipboard()
        {
            bool shouldCapture = _isAwaitingScreenshot || SettingsManager.Current.AutoShelfScreenshots;
            if (!shouldCapture) return;

            // Retry checking clipboard because Windows Snipping Tool may write data asynchronously
            for (int attempt = 0; attempt < 8; attempt++)
            {
                await Task.Delay(100);
                try
                {
                    if (System.Windows.Clipboard.ContainsImage())
                    {
                        var now = DateTime.UtcNow;
                        if ((now - _lastScreenshotCapturedTime).TotalMilliseconds < 1800)
                        {
                            return;
                        }

                        var img = System.Windows.Clipboard.GetImage();
                        if (img != null)
                        {
                            _lastScreenshotCapturedTime = now;
                            _isAwaitingScreenshot = false;
                            _screenshotWatchdog?.Stop();

                            Untuck();
                            SaveAndAddScreenshotToShelf(img);
                            return;
                        }
                    }
                }
                catch
                {
                    // Clipboard may be momentarily locked by writing process
                }
            }
        }

        private void SaveAndAddScreenshotToShelf(BitmapSource img)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WindowsDynamicIsland",
                    "Screenshots");

                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                string fileName = $"Screen_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                string filePath = Path.Combine(folder, fileName);

                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(img));
                using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
                {
                    encoder.Save(fs);
                }

                AddFilesToShelf(new[] { filePath });
                ShowNotification("Island Shelf", "Screenshot added to shelf 📸", NotificationType.General);
            }
            catch { }
        }

        private void AutoShelfScreenshotsToggle_Click(object sender, RoutedEventArgs e)
        {
            SettingsManager.Current.AutoShelfScreenshots = AutoShelfScreenshotsToggle.IsChecked == true;
            SettingsManager.Save();
        }
        #endregion

        private void CompactShelfPill_Click(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            GoExpanded();
        }

        private void UpdateCompactShelfPills()
        {
            bool showShelf = SettingsManager.Current.CompactShowShelfPill && _shelfItems.Count > 0;
            var vis = showShelf ? Visibility.Visible : Visibility.Collapsed;
            string countStr = _shelfItems.Count.ToString();

            CompactShelfIdlePill.Visibility = vis;
            CompactShelfIdleCountText.Text = countStr;

            CompactShelfMediaPill.Visibility = vis;
            CompactShelfMediaCountText.Text = countStr;

            if (_state == IslandState.Compact)
            {
                double compactW = GetCompactWidth();
                CompactView.Width = compactW;
                MorphNotch(compactW, 34, 16, 22, TimeSpan.FromMilliseconds(260), ExpandEase);
            }
        }

        private void UpdateShelfUI()
        {
            ShelfItemsStack.Children.Clear();
            ShelfCountBadge.Text = _shelfItems.Count.ToString();
            IslandShelfTray.Visibility = _shelfItems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateCompactShelfPills();

            foreach (var item in _shelfItems)
            {
                var card = CreateShelfCard(item);
                ShelfItemsStack.Children.Add(card);
            }

            if (_state == IslandState.Expanded)
            {
                MorphNotch(440, GetTabExpandedHeight(_currentTab), 28, 26, TimeSpan.FromMilliseconds(320), ExpandEase);
            }
        }

        private Border CreateShelfCard(ShelfItem item)
        {
            var card = new Border
            {
                Tag = item,
                Height = 44,
                MinWidth = 125,
                MaxWidth = 180,
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x20)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x28, 0x28, 0x30)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Cursor = Cursors.Hand,
                ToolTip = $"{item.FileName}\n{item.FileSizeFormatted}\n(Drag and drop anywhere or double-click to open)"
            };

            var dock = new DockPanel { Margin = new Thickness(6, 4, 6, 4) };

            // Thumbnail / Icon (Left)
            var iconBorder = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(6),
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (item.IsImage && item.Thumbnail != null)
            {
                iconBorder.Background = new ImageBrush(item.Thumbnail) { Stretch = Stretch.UniformToFill };
            }
            else
            {
                iconBorder.Background = item.AccentBrush;
                var extText = new TextBlock
                {
                    Text = item.FileExtension,
                    Foreground = Brushes.White,
                    FontSize = 9,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                iconBorder.Child = extText;
            }
            DockPanel.SetDock(iconBorder, Dock.Left);
            dock.Children.Add(iconBorder);

            // Remove Button (Right)
            var removeBtn = new Button
            {
                Style = (Style)FindResource("MiniGearButtonStyle"),
                Width = 16,
                Height = 16,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Remove from Shelf"
            };
            var removeCross = new TextBlock
            {
                Text = "✕",
                Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x96)),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            removeBtn.Content = removeCross;
            removeBtn.Click += (s, e) =>
            {
                e.Handled = true;
                _shelfItems.Remove(item);
                UpdateShelfUI();
            };
            DockPanel.SetDock(removeBtn, Dock.Right);
            dock.Children.Add(removeBtn);

            // File info (Center)
            var textStack = new StackPanel
            {
                Margin = new Thickness(7, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var nameText = new TextBlock
            {
                Text = item.FileName,
                Foreground = Brushes.White,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 85
            };
            var sizeText = new TextBlock
            {
                Text = item.FileSizeFormatted,
                Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x96)),
                FontSize = 9.5
            };
            textStack.Children.Add(nameText);
            textStack.Children.Add(sizeText);
            dock.Children.Add(textStack);

            card.Child = dock;

            // Drag-out events (User can drag this file out into WhatsApp, Discord, Folder, etc.)
            card.PreviewMouseLeftButtonDown += (s, e) =>
            {
                _shelfDragStartPoint = e.GetPosition(this);
            };

            card.MouseMove += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && !_isDraggingShelfItemOut)
                {
                    Point cur = e.GetPosition(this);
                    Vector diff = _shelfDragStartPoint - cur;
                    if (Math.Abs(diff.X) > 4 || Math.Abs(diff.Y) > 4)
                    {
                        if (System.IO.File.Exists(item.FilePath))
                        {
                            _isDraggingShelfItemOut = true;
                            var data = new DataObject(DataFormats.FileDrop, new string[] { item.FilePath });
                            DragDrop.DoDragDrop(card, data, DragDropEffects.Copy | DragDropEffects.Move);
                            _isDraggingShelfItemOut = false;
                        }
                    }
                }
            };

            // Double click to open
            card.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2)
                {
                    e.Handled = true;
                    try
                    {
                        Process.Start(new ProcessStartInfo(item.FilePath) { UseShellExecute = true });
                    }
                    catch { }
                }
            };

            // Right click context menu
            var cm = new ContextMenu();
            var miOpen = new MenuItem { Header = "📂 Open File" };
            miOpen.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(item.FilePath) { UseShellExecute = true }); } catch { } };

            var miReveal = new MenuItem { Header = "🔍 Show in File Explorer" };
            miReveal.Click += (_, _) => { try { Process.Start("explorer.exe", $"/select,\"{item.FilePath}\""); } catch { } };

            var miCopy = new MenuItem { Header = "📋 Copy File" };
            miCopy.Click += (_, _) =>
            {
                try
                {
                    var sc = new System.Collections.Specialized.StringCollection { item.FilePath };
                    Clipboard.SetFileDropList(sc);
                    ShowNotification("Island Shelf", "File copied to clipboard", NotificationType.General);
                }
                catch { }
            };

            var miRemove = new MenuItem { Header = "🗑️ Remove from Shelf" };
            miRemove.Click += (_, _) =>
            {
                _shelfItems.Remove(item);
                UpdateShelfUI();
            };

            cm.Items.Add(miOpen);
            cm.Items.Add(miReveal);
            cm.Items.Add(miCopy);
            cm.Items.Add(new Separator());
            cm.Items.Add(miRemove);
            card.ContextMenu = cm;

            return card;
        }
        #endregion
        #endregion
    }

    /// <summary>
    /// True physical Apple CASpringAnimation / iOS fluid spring oscillator.
    /// Provides soft, continuous, natural spring bounce without mechanical polynomial jerk.
    /// </summary>
    public class AppleSpringEase : EasingFunctionBase
    {
        public double Damping { get; set; } = 0.75;
        public double Frequency { get; set; } = 3.2;

        public AppleSpringEase() { }
        public AppleSpringEase(double damping, double frequency)
        {
            Damping = damping;
            Frequency = frequency;
            EasingMode = EasingMode.EaseOut;
        }

        protected override Freezable CreateInstanceCore() => new AppleSpringEase(Damping, Frequency);

        protected override double EaseInCore(double normalizedTime)
        {
            double t = 1.0 - normalizedTime;
            return 1.0 - CalculateSpring(t);
        }

        private double CalculateSpring(double t)
        {
            if (t <= 0.0) return 0.0;
            if (t >= 1.0) return 1.0;

            double d = Math.Clamp(Damping, 0.3, 0.98);
            double omega = Math.Max(1.0, Frequency) * Math.PI;
            double beta = omega * Math.Sqrt(1.0 - d * d);

            // Damped harmonic response starting from rest at 0
            double decay = Math.Exp(-d * omega * t);
            double response = Math.Cos(beta * t) + ((d * omega) / beta) * Math.Sin(beta * t);

            return 1.0 - decay * response;
        }
    }
}
