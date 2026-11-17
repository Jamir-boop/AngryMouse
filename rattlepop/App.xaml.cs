using rattlepop.Mouse;
using rattlepop.Screen;
using rattlepop.Util;
using rattlepop.Startup;
using rattlepop.Cursors;
using rattlepop.Licensing;
using Gma.System.MouseKeyHook;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Threading;

namespace rattlepop
{
    /// <summary>
    /// Main app
    /// </summary>
    public partial class App
    {
        private const string SingleInstanceMutexName = @"Local\JamirBoop.rattlepop.SingleInstance";
        private const string SingleInstanceOpenSettingsEventName = @"Local\JamirBoop.rattlepop.OpenSettings";
        private const string SingleInstanceShutdownEventName = @"Local\JamirBoop.rattlepop.Shutdown";

        internal static string DisplayVersion
        {
            get
            {
                return typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                       ?? typeof(App).Assembly.GetName().Version.ToString(3);
            }
        }

        internal static string DisplayNameWithVersion => "rattlepop " + DisplayVersion;

        private Mutex _singleInstanceMutex;

        private EventWaitHandle _singleInstanceOpenSettingsEvent;

        private EventWaitHandle _singleInstanceShutdownEvent;

        private Thread _singleInstanceSignalThread;

        private volatile bool _singleInstanceSignalListenerStopping;

        private bool _singleInstanceReady;

        /// <summary>
        /// Debug mode
        /// </summary>
        private bool _debug;

        /// <summary>
        /// Notification icon in the task bar.
        /// </summary>
        private NotifyIcon _notifyIcon;

        private System.Drawing.Icon _normalNotifyIcon;

        private System.Drawing.Icon _laserNotifyIcon;

        private ToolStripMenuItem _updateMenuItem;

        private ToolStripMenuItem _licenseMenuItem;

        private ToolStripMenuItem _startupMenuItem;

        private ToolStripMenuItem _laserPointerMenuItem;

        private UpdateInfo _availableUpdate;

        private bool _updateDownloadActive;

        private UpdateWindow _updateWindow;

        private DispatcherTimer _licenseClockTimer;

        private bool _licenseRefreshActive;

        private DateTime _lastLicensePromptUtc = DateTime.MinValue;

        /// <summary>
        /// The thing that detects shakes.
        /// </summary>
        private MouseShakeDetector _detector;

        /// <summary>
        /// The list of screens.
        /// </summary>
        private List<ScreenInfo> _screenInfos;

        /// <summary>
        /// The list of overlay windows that draw the big mouse.
        /// </summary>
        private readonly List<OverlayWindow> _overlayWindows = new List<OverlayWindow>();

        private readonly List<LaserOverlayWindow> _laserOverlayWindows = new List<LaserOverlayWindow>();

        private LaserTrailState _laserTrailState;

        private bool _laserPointerActive;

        private bool _laserLeftButtonDown;

        private MouseButtons _suppressedMouseButtons;

        private SettingsWindow _settingsWindow;

        private DebugInfoWindow _debugInfoWindow;

        private string _lastCursorIdentity;

        private int _pendingMouseX;

        private int _pendingMouseY;

        private bool _mouseMoveQueued;

        private readonly object _mouseMoveLock = new object();

        private CancellationTokenSource _prewarmCancellation;

        private readonly object _prewarmLock = new object();

        private bool _detectorShaking;

        private bool _rolePreviewActive;

        private string _rolePreviewRoleKey;

        private bool _shellUiActive;

        internal event EventHandler LaserPointerActiveChanged;

        internal bool IsLaserPointerActive => _laserPointerActive;

        protected override void OnStartup(StartupEventArgs e)
        {
            var autostartLaunch = HasFlag(e.Args, "--autostart");
            var showSettingsLaunch = HasFlag(e.Args, "--show-settings");
            var shutdownLaunch = HasFlag(e.Args, "--shutdown");
            var deactivateLaunch = HasFlag(e.Args, "--deactivate-and-exit");
            CreateSingleInstanceSignalEvents();
            if (!TryAcquireSingleInstance())
            {
                if (shutdownLaunch)
                {
                    SignalExistingInstance(SingleInstanceShutdownEventName);
                    WaitForExistingInstanceToExit();
                }
                else if (deactivateLaunch)
                {
                    Shutdown(2);
                    return;
                }
                else if (showSettingsLaunch || !autostartLaunch)
                {
                    SignalExistingInstance(SingleInstanceOpenSettingsEventName);
                }

                Shutdown(0);
                return;
            }

            if (shutdownLaunch)
            {
                StopSingleInstanceSignalListener();
                ReleaseSingleInstance();
                Shutdown(0);
                return;
            }

            if (deactivateLaunch)
            {
                if (!LicenseState.HasLocalState)
                {
                    ReleaseSingleInstance();
                    Shutdown(0);
                    return;
                }

                LicenseState.Initialize();
                var result = LicenseState.DeactivateAsync().GetAwaiter().GetResult();
                LicenseState.Shutdown();
                ReleaseSingleInstance();
                Shutdown(LicenseState.GetDeactivationExitCode(result));
                return;
            }

            ForceRestoreAllSystemCursors();
            RegisterSystemCursorRestoreHandlers();
            StartSingleInstanceSignalListener();

            base.OnStartup(e);
            _ = UpdateCheck.CleanupDownloadsAsync();
            var firstRun = UpgradeSettingsAndDetectFirstRun();
            RunTuned3001DefaultsSelfCheck();
            RunStartupDisplayPolicySelfCheck();
            UpdateCheck.RunDebugSelfCheck();
            CursorCollectionManager.RunDebugSelfCheck();
            CursorVisualCache.RunDebugSelfCheck();
            OverlayWindow.RunDebugSelfCheck();
            LaserOverlayWindow.RunDebugSelfCheck();
            LaserTrailSurface.RunDebugSelfCheck();
            LaserTrailState.RunDebugSelfCheck();
            RunLaserPointerUiSelfCheck();
            DebugLog.RunDebugSelfCheck();
            LicenseService.RunDebugSelfCheck();
            LicenseState.RunDebugSelfCheck();
            LicenseState.Initialize();
            AppTheme.Initialize();

            _debug = HasFlag(e.Args, "-d", "--debug");

            CursorCollectionManager.InitializeDefaults();

            _normalNotifyIcon = (System.Drawing.Icon)rattlepop.Properties.Resources.icon.Clone();
            _laserNotifyIcon = (System.Drawing.Icon)rattlepop.Properties.Resources.iconLaser.Clone();
            _notifyIcon = new NotifyIcon
            {
                Visible = true,
                Icon = _normalNotifyIcon,
                Text = DisplayNameWithVersion
            };

            CreateContextMenu();
            LicenseState.Changed += LicenseStateOnChanged;
            _licenseClockTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _licenseClockTimer.Tick += LicenseClockTimerOnTick;
            _licenseClockTimer.Start();
            UpdateLicenseUi();
            RefreshLicenseInBackground();
            ShellUiDetector.ShellUiActiveChanged += OnShellUiActiveChanged;
            ShellUiDetector.Start();
            rattlepop.Properties.Settings.Default.PropertyChanged += SettingsOnPropertyChanged;
            CursorCollectionManager.CollectionChanged += CursorCollectionManagerOnCollectionChanged;

            _screenInfos = GetScreenInfos();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            CreateOverlayWindows();

            ApplyCurrentCursorVisual(force: true);
            StartActiveCollectionPrewarm();

            // Install the global mouse/keyboard hook only after the windows and first cursor
            // visual are ready. The hook is serviced on this UI thread, so any heavy startup
            // work done while it is installed stalls cursor movement system-wide.
            _detector = new MouseShakeDetector();
            _detector.MouseShake += OnMouseShake;
            _detector.MouseMove += OnMouseMove;
            _detector.MouseDown += OnMouseDown;
            _detector.MouseUp += OnMouseUp;
            _detector.MouseWheel += OnMouseWheel;
            _detector.LaserToggleRequested += OnLaserToggleRequested;
            _detector.LaserHoldChanged += OnLaserHoldChanged;
            _detector.LaserCancelRequested += OnLaserCancelRequested;

            if (_debug)
            {
                // Debug window. Only shown when the -d option is used.
                OpenDiagnosticsWindow();
            }

            _singleInstanceReady = true;
            if (ShouldOpenSettings(
                autostartLaunch,
                showSettingsLaunch,
                rattlepop.Properties.Settings.Default.StartMinimizedToTray))
            {
                OpenSettingsWindow();
            }
            else
            {
                DebugLog.Write(autostartLaunch
                    ? "Autostart launch. Settings window suppressed."
                    : "Startup minimized to tray. Settings window suppressed.");
            }

            if (!firstRun)
            {
                _ = CheckForUpdatesAsync(false);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            ClearLaserPointerState();
            CloseLaserOverlayWindows();
            _laserTrailState?.Dispose();
            _laserTrailState = null;
            if (_licenseClockTimer != null)
            {
                _licenseClockTimer.Stop();
                _licenseClockTimer.Tick -= LicenseClockTimerOnTick;
                _licenseClockTimer = null;
            }
            LicenseState.Changed -= LicenseStateOnChanged;
            LicenseState.Shutdown();
            ShellUiDetector.ShellUiActiveChanged -= OnShellUiActiveChanged;
            ShellUiDetector.Stop();
            RestoreAllSystemCursors();
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _singleInstanceReady = false;
            StopSingleInstanceSignalListener();
            UnregisterSystemCursorRestoreHandlers();
            AppTheme.Dispose();
            ReleaseSingleInstance();
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }
            _normalNotifyIcon?.Dispose();
            _normalNotifyIcon = null;
            _laserNotifyIcon?.Dispose();
            _laserNotifyIcon = null;
            DebugLog.Close();
            base.OnExit(e);
        }

        private void RegisterSystemCursorRestoreHandlers()
        {
            DispatcherUnhandledException += AppOnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomainOnUnhandledException;
            TaskScheduler.UnobservedTaskException += TaskSchedulerOnUnobservedTaskException;
        }

        private void UnregisterSystemCursorRestoreHandlers()
        {
            DispatcherUnhandledException -= AppOnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException -= CurrentDomainOnUnhandledException;
            TaskScheduler.UnobservedTaskException -= TaskSchedulerOnUnobservedTaskException;
        }

        private void AppOnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs args)
        {
            ForceRestoreAllSystemCursors();
            DebugLog.WriteCrashException("Unhandled dispatcher exception", args.Exception);
        }

        private static void CurrentDomainOnUnhandledException(object sender, UnhandledExceptionEventArgs args)
        {
            ForceRestoreAllSystemCursors();
            DebugLog.WriteCrashException("Unhandled application exception", args.ExceptionObject as Exception);
        }

        private static void TaskSchedulerOnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs args)
        {
            DebugLog.WriteException("Unobserved task exception", args.Exception?.GetBaseException());
        }

        private static void RestoreAllSystemCursors()
        {
            SystemCursorOverride.Restore();
            SystemCursorHider.Restore();
        }

        private static void ForceRestoreAllSystemCursors()
        {
            SystemCursorOverride.ForceRestore();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnDisplaySettingsChanged(sender, e)));
                return;
            }

            SetLaserPointerActive(false);
            CloseLaserOverlayWindows();
            foreach (var window in _overlayWindows)
            {
                window.Close();
            }

            _overlayWindows.Clear();
            _screenInfos = GetScreenInfos();
            CreateOverlayWindows();
            _debugInfoWindow?.UpdateScreens(_screenInfos);
            _lastCursorIdentity = null;
            ApplyCurrentCursorVisual(force: true);
            UpdateSystemCursorVisibility();
            UpdateOverlayMousePosition();
            _overlayWindows.ForEach(window => window.SetMouseShake(_rolePreviewActive || _detectorShaking));
        }

        private void CreateOverlayWindows()
        {
            foreach (var screen in _screenInfos)
            {
                var window = new OverlayWindow(screen, _debug);
                window.Show();
                _overlayWindows.Add(window);
            }
        }

        private void EnsureLaserOverlayWindows()
        {
            if (_laserOverlayWindows.Count > 0)
            {
                return;
            }

            if (_laserTrailState == null)
            {
                _laserTrailState = new LaserTrailState(
                    rattlepop.Properties.Settings.Default.LaserTrailDurationMilliseconds);
            }

            foreach (var screen in _screenInfos)
            {
                var window = new LaserOverlayWindow(screen, _laserTrailState);
                window.Show();
                _laserOverlayWindows.Add(window);
            }
        }

        private void CloseLaserOverlayWindows()
        {
            foreach (var window in _laserOverlayWindows)
            {
                window.SetPointerInputShieldEnabled(false);
                window.Close();
            }

            _laserOverlayWindows.Clear();
        }

        private void SetLaserPointerInputShield(bool enabled)
        {
            foreach (var window in _laserOverlayWindows)
            {
                window.SetPointerInputShieldEnabled(enabled);
            }
        }

        private static bool HasFlag(IEnumerable<string> args, params string[] names)
        {
            if (args == null)
            {
                return false;
            }

            foreach (var arg in args)
            {
                foreach (var name in names)
                {
                    if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool ShouldOpenSettings(
            bool autostartLaunch,
            bool showSettingsLaunch,
            bool startMinimizedToTray)
        {
            return showSettingsLaunch || (!autostartLaunch && !startMinimizedToTray);
        }

        private void SetSystemCursorOverrideOnOverlays(bool active)
        {
            _overlayWindows.ForEach(window => window.SetSystemCursorOverrideActive(active));
        }

        private void UpdateOverlayMousePosition()
        {
            var position = System.Windows.Forms.Cursor.Position;
            _overlayWindows.ForEach(window => window.UpdateMousePosition(position.X, position.Y));
        }

        private bool TryAcquireSingleInstance()
        {
            bool createdNew;

            try
            {
                _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }

            if (createdNew)
            {
                return true;
            }

            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            return false;
        }

        private void CreateSingleInstanceSignalEvents()
        {
            _singleInstanceOpenSettingsEvent = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                SingleInstanceOpenSettingsEventName);
            _singleInstanceShutdownEvent = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                SingleInstanceShutdownEventName);
        }

        private static void SignalExistingInstance(string eventName)
        {
            try
            {
                using (var signal = EventWaitHandle.OpenExisting(eventName))
                {
                    signal.Set();
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static void WaitForExistingInstanceToExit()
        {
            try
            {
                using (var mutex = Mutex.OpenExisting(SingleInstanceMutexName))
                {
                    try
                    {
                        if (mutex.WaitOne(TimeSpan.FromSeconds(10)))
                        {
                            mutex.ReleaseMutex();
                        }
                    }
                    catch (AbandonedMutexException)
                    {
                    }
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private void StartSingleInstanceSignalListener()
        {
            _singleInstanceSignalListenerStopping = false;
            _singleInstanceSignalThread = new Thread(WaitForSingleInstanceSignals)
            {
                IsBackground = true,
                Name = "rattlepopSingleInstanceSignal"
            };
            _singleInstanceSignalThread.Start();
        }

        private void WaitForSingleInstanceSignals()
        {
            var signals = new WaitHandle[]
            {
                _singleInstanceOpenSettingsEvent,
                _singleInstanceShutdownEvent
            };

            while (!_singleInstanceSignalListenerStopping)
            {
                int signalIndex;
                try
                {
                    signalIndex = WaitHandle.WaitAny(signals);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                if (_singleInstanceSignalListenerStopping)
                {
                    return;
                }

                Current.Dispatcher.BeginInvoke(signalIndex == 0
                    ? new Action(OpenSettingsWindowFromSingleInstanceSignal)
                    : new Action(ExitApp));
            }
        }

        private void OpenSettingsWindowFromSingleInstanceSignal()
        {
            if (!_singleInstanceReady)
            {
                return;
            }

            OpenSettingsWindow();
        }

        private void StopSingleInstanceSignalListener()
        {
            _singleInstanceSignalListenerStopping = true;

            if (_singleInstanceOpenSettingsEvent == null)
            {
                return;
            }

            try
            {
                if (_singleInstanceSignalThread != null)
                {
                    _singleInstanceOpenSettingsEvent.Set();
                }
            }
            catch (ObjectDisposedException)
            {
            }

            _singleInstanceOpenSettingsEvent.Dispose();
            _singleInstanceOpenSettingsEvent = null;
            _singleInstanceShutdownEvent.Dispose();
            _singleInstanceShutdownEvent = null;
            _singleInstanceSignalThread = null;
        }

        private void ReleaseSingleInstance()
        {
            if (_singleInstanceMutex == null)
            {
                return;
            }

            _singleInstanceMutex.ReleaseMutex();
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        /// <summary>
        /// Create the context menu for the notification icon.
        /// </summary>
        private void CreateContextMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            menu.Items.Add("Settings").Click += (s, e) => OpenSettingsWindow(SettingsSection.Overview);
            _laserPointerMenuItem = new ToolStripMenuItem("Laser pointer");
            _laserPointerMenuItem.Click += (s, e) => SetLaserPointerActive(!_laserPointerActive);
            menu.Items.Add(_laserPointerMenuItem);
            _licenseMenuItem = new ToolStripMenuItem();
            _licenseMenuItem.Click += (s, e) => OpenLicenseSettings();
            menu.Items.Add(_licenseMenuItem);
            menu.Items.Add("About").Click += (s, e) => OpenSettingsWindow(SettingsSection.About);
            _updateMenuItem = new ToolStripMenuItem("Check for updates...");
            _updateMenuItem.Click += async (s, e) =>
            {
                if (_availableUpdate != null)
                {
                    OpenUpdatePrompt(_availableUpdate);
                    return;
                }

                await CheckForUpdatesAsync(true);
            };
            menu.Items.Add(_updateMenuItem);
            _startupMenuItem = new ToolStripMenuItem("Run at Windows startup");
            _startupMenuItem.Checked = RunOnStartup.isRunOnStartup();
            _startupMenuItem.Click += (s, e) =>
            {
                SetRunOnStartup(!_startupMenuItem.Checked);
            };
            menu.Items.Add(_startupMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            
            menu.Items.Add("Exit").Click += (s, e) => ExitApp();

            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.DoubleClick += (s, e) => Current.Dispatcher.BeginInvoke(new Action(OpenSettingsWindow));
        }

        private static bool UpgradeSettingsAndDetectFirstRun()
        {
            var settings = rattlepop.Properties.Settings.Default;
            if (settings.SettingsUpgradeRequired)
            {
                try
                {
                    settings.Upgrade();
                    ApplyTuned3001Defaults(settings);
                    settings.SettingsUpgradeRequired = false;
                }
                catch (Exception ex)
                {
                    DebugLog.WriteException("Settings upgrade failed", ex);
                }
            }

            var firstRun = !settings.HasRunBefore;
            settings.HasRunBefore = true;
            TrySaveApplicationSettings("Startup settings save failed");
            return firstRun;
        }

        private static void ApplyTuned3001Defaults(rattlepop.Properties.Settings settings)
        {
            if (settings.Tuned3001DefaultsApplied)
            {
                return;
            }

            settings.CursorSize = 8;
            settings.CursorAnimationLength = 150;
            settings.CursorVisibleDuration = 1000;
            settings.HideBuiltInCursor = false;
            settings.ShakeActivationEnabled = true;
            settings.ShakeTrackingInterval = 200;
            settings.ShakeMinimumSpeed = 0.5;
            settings.ShakeMinimumTurns = 2;
            settings.Tuned3001DefaultsApplied = true;
        }

        [System.Diagnostics.Conditional("DEBUG")]
        private static void RunTuned3001DefaultsSelfCheck()
        {
            var settings = new rattlepop.Properties.Settings
            {
                CursorSize = 6,
                CursorAnimationLength = 300,
                CursorVisibleDuration = 800,
                HideBuiltInCursor = true,
                ShakeActivationEnabled = false,
                HotkeyActivationEnabled = false,
                ShakeTrackingInterval = 500,
                ShakeMinimumSpeed = 1,
                ShakeMinimumTurns = 4,
                Tuned3001DefaultsApplied = false
            };

            ApplyTuned3001Defaults(settings);
            if (settings.CursorSize != 8 ||
                settings.CursorAnimationLength != 150 ||
                settings.CursorVisibleDuration != 1000 ||
                settings.HideBuiltInCursor ||
                !settings.ShakeActivationEnabled ||
                settings.HotkeyActivationEnabled ||
                settings.ShakeTrackingInterval != 200 ||
                settings.ShakeMinimumSpeed != 0.5 ||
                settings.ShakeMinimumTurns != 2 ||
                !settings.Tuned3001DefaultsApplied)
            {
                throw new InvalidOperationException("Tuned defaults migration self-check failed.");
            }

            settings.CursorSize = 7;
            ApplyTuned3001Defaults(settings);
            if (settings.CursorSize != 7)
            {
                throw new InvalidOperationException("Tuned defaults migration repeated.");
            }
        }

        [System.Diagnostics.Conditional("DEBUG")]
        private static void RunStartupDisplayPolicySelfCheck()
        {
            if (!ShouldOpenSettings(true, true, true) ||
                ShouldOpenSettings(true, false, false) ||
                ShouldOpenSettings(false, false, true) ||
                !ShouldOpenSettings(false, false, false))
            {
                throw new InvalidOperationException("Startup display policy self-check failed.");
            }
        }

        [System.Diagnostics.Conditional("DEBUG")]
        private static void RunLaserPointerUiSelfCheck()
        {
            var inactiveText = BuildNotifyIconText("rattlepop", "Licensed", false);
            var activeText = BuildNotifyIconText("rattlepop", "Licensed", true);
            var longActiveText = BuildNotifyIconText(new string('x', 80), new string('y', 80), true);
            if (inactiveText.IndexOf("Laser on", StringComparison.Ordinal) >= 0 ||
                activeText.IndexOf("Laser on", StringComparison.Ordinal) < 0 ||
                longActiveText.Length > 63 ||
                longActiveText.IndexOf("Laser on", StringComparison.Ordinal) < 0)
            {
                throw new InvalidOperationException("Laser tray state self-check failed.");
            }

            var suppressed = MouseButtons.None;
            if (SuppressMouseButton(MouseButtons.Left, true, false, ref suppressed) ||
                SuppressMouseButton(MouseButtons.Left, false, true, ref suppressed) ||
                !SuppressMouseButton(MouseButtons.Left, true, true, ref suppressed) ||
                !SuppressMouseButton(MouseButtons.Right, true, true, ref suppressed) ||
                !SuppressMouseButton(MouseButtons.Left, false, false, ref suppressed) ||
                !SuppressMouseButton(MouseButtons.Right, false, false, ref suppressed) ||
                suppressed != MouseButtons.None)
            {
                throw new InvalidOperationException("Laser mouse-button pairing self-check failed.");
            }
        }

        private async Task CheckForUpdatesAsync(bool userInitiated)
        {
            var settings = rattlepop.Properties.Settings.Default;
            var now = DateTime.UtcNow;
            if (!userInitiated && !IsUpdateCheckDue(settings.LastUpdateCheckUtc, now))
            {
                return;
            }

            settings.LastUpdateCheckUtc = now.ToString("O", CultureInfo.InvariantCulture);
            TrySaveApplicationSettings("Update check timestamp save failed");

            if (_updateMenuItem != null)
            {
                _updateMenuItem.Enabled = false;
                _updateMenuItem.Text = "Checking for updates...";
            }

            try
            {
                var update = await UpdateCheck.GetAvailableAsync();
                if (update == null)
                {
                    _availableUpdate = null;
                    if (userInitiated)
                    {
                        _notifyIcon?.ShowBalloonTip(3000, "rattlepop is up to date", "You have the latest version.", ToolTipIcon.Info);
                    }
                    return;
                }

                _availableUpdate = update;
                var version = update.Version.ToString(3);
                if (_updateMenuItem != null)
                {
                    _updateMenuItem.Text = "Install rattlepop " + version + "...";
                }

                if (!userInitiated && string.Equals(settings.LastNotifiedVersion, version, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                settings.LastNotifiedVersion = version;
                TrySaveApplicationSettings("Update notification settings save failed");
                OpenUpdatePrompt(update);
            }
            catch (Exception ex)
            {
                DebugLog.WriteException("Update check failed", ex);
                if (userInitiated)
                {
                    _notifyIcon?.ShowBalloonTip(4000, "Update check unavailable", "Check your connection and try again.", ToolTipIcon.Warning);
                }
            }
            finally
            {
                if (_updateMenuItem != null)
                {
                    _updateMenuItem.Enabled = true;
                    if (_availableUpdate == null)
                    {
                        _updateMenuItem.Text = "Check for updates...";
                    }
                }
            }
        }

        private static bool IsUpdateCheckDue(string lastCheckValue, DateTime nowUtc)
        {
            DateTime lastCheck;
            return !DateTime.TryParse(lastCheckValue, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out lastCheck) ||
                   lastCheck.ToUniversalTime() > nowUtc ||
                   nowUtc - lastCheck.ToUniversalTime() >= TimeSpan.FromHours(24);
        }

        private async void OpenUpdatePrompt(UpdateInfo update)
        {
            if (_updateWindow != null)
            {
                if (_updateWindow.WindowState == WindowState.Minimized)
                {
                    _updateWindow.WindowState = WindowState.Normal;
                }

                _updateWindow.Activate();
                return;
            }

            if (_updateDownloadActive)
            {
                return;
            }

            _updateDownloadActive = true;
            if (_updateMenuItem != null)
            {
                _updateMenuItem.Enabled = false;
            }

            try
            {
                var entitlement = await LicenseState.ValidateForUpdateAsync();
                // A Licensed user keeps update access through a server outage; only a definitive Invalid answer blocks it.
                if (!entitlement.IsSuccess &&
                    (entitlement.Status == LicenseOperationStatus.Invalid || !LicenseState.IsLicensed))
                {
                    if (!LicenseState.IsLicensed)
                    {
                        OpenLicenseSettings();
                    }

                    _notifyIcon?.ShowBalloonTip(
                        4000,
                        "Update download unavailable",
                        entitlement.Message,
                        ToolTipIcon.Warning);
                    return;
                }

                _updateWindow = new UpdateWindow(update);
                _updateWindow.Closed += (sender, args) => _updateWindow = null;
                _updateWindow.Show();
                _updateWindow.Activate();
            }
            catch (Exception ex)
            {
                DebugLog.WriteException("Opening update prompt failed", ex);
                _notifyIcon?.ShowBalloonTip(
                    4000,
                    "Could not prepare the update",
                    "Check your connection and try again.",
                    ToolTipIcon.Warning);
            }
            finally
            {
                _updateDownloadActive = false;
                if (_updateMenuItem != null)
                {
                    _updateMenuItem.Enabled = true;
                }
            }
        }

        private static void TrySaveApplicationSettings(string context)
        {
            try
            {
                rattlepop.Properties.Settings.Default.Save();
            }
            catch (Exception ex)
            {
                DebugLog.WriteException(context, ex);
            }
        }

        private void OpenSettingsWindow()
        {
            OpenSettingsWindow(SettingsSection.Overview);
        }

        private void OpenSettingsWindow(SettingsSection section)
        {
            if (_settingsWindow != null)
            {
                if (_settingsWindow.WindowState == WindowState.Minimized)
                {
                    _settingsWindow.WindowState = WindowState.Normal;
                }

                _settingsWindow.Show();
                _settingsWindow.Activate();
                _settingsWindow.Focus();
                _settingsWindow.SelectSection(section);
                return;
            }

            _settingsWindow = new SettingsWindow();
            _settingsWindow.Closed += (sender, args) => { _settingsWindow = null; };
            _settingsWindow.SelectSection(section);
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        private void OpenLicenseSettings()
        {
            OpenSettingsWindow(SettingsSection.License);
            _settingsWindow?.SelectLicenseTab();
        }

        internal void OpenDiagnosticsWindow()
        {
            if (_debugInfoWindow != null)
            {
                if (_debugInfoWindow.WindowState == WindowState.Minimized)
                {
                    _debugInfoWindow.WindowState = WindowState.Normal;
                }

                _debugInfoWindow.Show();
                _debugInfoWindow.Activate();
                return;
            }

            if (_detector == null || _screenInfos == null)
            {
                return;
            }

            _debugInfoWindow = new DebugInfoWindow(_detector, _screenInfos);
            _debugInfoWindow.Closed += (sender, args) => { _debugInfoWindow = null; };
            _debugInfoWindow.Show();
        }

        internal void SetRunOnStartup(bool enabled)
        {
            RunOnStartup.setRunOnStartup(enabled);
            if (_startupMenuItem != null)
            {
                _startupMenuItem.Checked = RunOnStartup.isRunOnStartup();
            }
        }

        private void LicenseClockTimerOnTick(object sender, EventArgs e)
        {
            LicenseState.ObserveClock();
            RefreshLicenseInBackground();
        }

        private void LicenseStateOnChanged(object sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => LicenseStateOnChanged(sender, e)));
                return;
            }

            if (LicenseState.IsActivationDenied(true))
            {
                _detector?.CancelActivation("license required");
                SetLaserPointerActive(false);
            }

            UpdateLicenseUi();
        }

        private void UpdateLicenseUi()
        {
            if (_licenseMenuItem != null)
            {
                _licenseMenuItem.Text = LicenseState.StatusText;
            }

            if (_notifyIcon != null)
            {
                UpdateNotifyIconText();
            }

            if (LicenseState.Status == LicenseStatus.Expired &&
                !LicenseState.HasActivatedLicense &&
                !LicenseState.TrialExpiryNotified)
            {
                _notifyIcon?.ShowBalloonTip(
                    5000,
                    "Your rattlepop trial has ended",
                    "Activate a license to keep using cursor activation.",
                    ToolTipIcon.Info);
                LicenseState.MarkTrialExpiryNotified();
            }
        }

        private async void RefreshLicenseInBackground()
        {
            if (_licenseRefreshActive)
            {
                return;
            }

            _licenseRefreshActive = true;
            try
            {
                var result = await LicenseState.RefreshLicenseAsync(false);
                if (result.Status == LicenseOperationStatus.Unavailable &&
                    result.Message.StartsWith("Connect to the internet", StringComparison.Ordinal))
                {
                    _notifyIcon?.ShowBalloonTip(
                        5000,
                        "License refresh needed",
                        result.Message,
                        ToolTipIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteException("Background license refresh failed", ex);
            }
            finally
            {
                _licenseRefreshActive = false;
            }
        }

        private void ShowLicensePrompt()
        {
            var now = DateTime.UtcNow;
            if (now - _lastLicensePromptUtc < TimeSpan.FromSeconds(5))
            {
                return;
            }

            _lastLicensePromptUtc = now;
            OpenLicenseSettings();
        }

        internal void SetHotkeyRecording(bool active)
        {
            _detector?.SetRecordingActive(active);
        }

        internal void SetLaserPointerActive(bool active)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => SetLaserPointerActive(active)));
                return;
            }

            if (active && LicenseState.IsActivationDenied(true))
            {
                ClearLaserPointerState();
                ShowLicensePrompt();
                return;
            }

            if (active)
            {
                EnsureLaserOverlayWindows();
                SetLaserPointerInputShield(true);
            }
            else
            {
                SetLaserPointerInputShield(false);
            }

            if (_laserPointerActive == active)
            {
                UpdateLaserPointerUi();
                return;
            }

            _laserPointerActive = active;
            if (!active)
            {
                _laserLeftButtonDown = false;
                _laserTrailState?.Clear();
            }

            DebugLog.Write("Laser pointer mode changed: " + (active ? "On" : "Off"));
            UpdateLaserPointerUi();
            LaserPointerActiveChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ClearLaserPointerState()
        {
            SetLaserPointerInputShield(false);
            _laserPointerActive = false;
            _laserLeftButtonDown = false;
            _laserTrailState?.Clear();
            UpdateLaserPointerUi();
        }

        private void UpdateLaserPointerUi()
        {
            if (_laserPointerMenuItem != null)
            {
                _laserPointerMenuItem.Checked = _laserPointerActive;
            }

            if (_notifyIcon != null)
            {
                _notifyIcon.Icon = _laserPointerActive ? _laserNotifyIcon : _normalNotifyIcon;
            }

            UpdateNotifyIconText();
        }

        private void UpdateNotifyIconText()
        {
            if (_notifyIcon == null)
            {
                return;
            }

            _notifyIcon.Text = BuildNotifyIconText(
                DisplayNameWithVersion,
                LicenseState.StatusText,
                _laserPointerActive);
        }

        private static string BuildNotifyIconText(string displayName, string licenseStatus, bool laserActive)
        {
            var text = displayName + " — " + licenseStatus;
            if (!laserActive)
            {
                return text.Length > 63 ? text.Substring(0, 63) : text;
            }

            const string laserSuffix = " — Laser on";
            var maximumBaseLength = 63 - laserSuffix.Length;
            if (text.Length > maximumBaseLength)
            {
                text = text.Substring(0, maximumBaseLength);
            }

            return text + laserSuffix;
        }

        internal void BeginCursorRolePreview(string roleKey)
        {
            if (!Current.Dispatcher.CheckAccess())
            {
                Current.Dispatcher.BeginInvoke(new Action(() => BeginCursorRolePreview(roleKey)));
                return;
            }

            _rolePreviewActive = true;
            _rolePreviewRoleKey = string.IsNullOrWhiteSpace(roleKey) ? "arrow" : roleKey;
            _lastCursorIdentity = null;
            if (!UpdateSystemCursorVisibility() && !SystemCursorHider.IsHidden)
            {
                ApplyCurrentCursorVisual(force: true);
            }

            var position = System.Windows.Forms.Cursor.Position;
            _overlayWindows.ForEach(window =>
            {
                window.UpdateMousePosition(position.X, position.Y);
                window.SetMouseShake(true);
            });
        }

        internal void EndCursorRolePreview()
        {
            if (!Current.Dispatcher.CheckAccess())
            {
                Current.Dispatcher.BeginInvoke(new Action(EndCursorRolePreview));
                return;
            }

            if (!_rolePreviewActive)
            {
                return;
            }

            _rolePreviewActive = false;
            _rolePreviewRoleKey = null;
            _lastCursorIdentity = null;
            _overlayWindows.ForEach(window => window.SetMouseShake(_detectorShaking));
            if (!UpdateSystemCursorVisibility() && !SystemCursorHider.IsHidden)
            {
                ApplyCurrentCursorVisual(force: true);
            }
        }

        /// <summary>
        /// Close the windows and remove the notification icon.
        /// </summary>
        private void ExitApp()
        {
            ShellUiDetector.ShellUiActiveChanged -= OnShellUiActiveChanged;
            ShellUiDetector.Stop();
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            RestoreAllSystemCursors();
            rattlepop.Properties.Settings.Default.PropertyChanged -= SettingsOnPropertyChanged;
            CursorCollectionManager.CollectionChanged -= CursorCollectionManagerOnCollectionChanged;
            CancelActiveCollectionPrewarm();
            _detector.MouseMove -= OnMouseMove;
            _detector.MouseShake -= OnMouseShake;
            _detector.MouseDown -= OnMouseDown;
            _detector.MouseUp -= OnMouseUp;
            _detector.MouseWheel -= OnMouseWheel;
            _detector.LaserToggleRequested -= OnLaserToggleRequested;
            _detector.LaserHoldChanged -= OnLaserHoldChanged;
            _detector.LaserCancelRequested -= OnLaserCancelRequested;
            _detector.Dispose();
            Current.Shutdown();
        }

        /// <summary>
        /// Called when mouse shake is detected or when shaking is stopped.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnMouseShake(object sender, MouseShakeArgs e)
        {
            if (!Current.Dispatcher.CheckAccess())
            {
                Current.Dispatcher.BeginInvoke(new Action(() => OnMouseShake(sender, e)));
                return;
            }

            if (LicenseState.IsActivationDenied(e.IsShaking))
            {
                _detector?.CancelActivation("license required");
                ShowLicensePrompt();
                return;
            }

            var performanceTimer = e.IsShaking && DebugLog.IsEnabled ? Stopwatch.StartNew() : null;

            _detectorShaking = e.IsShaking;

            // Stop the overlay animator before ShellUiDetector synchronously restores native cursors.
            if (!e.IsShaking && !_rolePreviewActive)
            {
                _overlayWindows.ForEach(window => window.SetMouseShake(false));
            }

            ShellUiDetector.SetActive(e.IsShaking);
            UpdateSystemCursorVisibility();
            var systemCursorMilliseconds = performanceTimer?.Elapsed.TotalMilliseconds ?? 0;

            if (_rolePreviewActive)
            {
                return;
            }

            if (e.IsShaking)
            {
                // Per-move work is gated off while idle, so refresh the visual + position
                // once on shake start before the overlay grows.
                if (!SystemCursorOverride.IsActive)
                {
                    ApplyCurrentCursorVisual(force: false);
                }

                UpdateOverlayMousePosition();
            }

            var visualMilliseconds = performanceTimer?.Elapsed.TotalMilliseconds ?? 0;

            if (e.IsShaking)
            {
                _overlayWindows.ForEach(window => window.SetMouseShake(true));
            }
            if (performanceTimer != null)
            {
                var totalMilliseconds = performanceTimer.Elapsed.TotalMilliseconds;
                DebugLog.Write(
                    "Activation performance: systemCursorMs=" +
                    systemCursorMilliseconds.ToString("F1", CultureInfo.InvariantCulture) +
                    ", visualPositionMs=" +
                    (visualMilliseconds - systemCursorMilliseconds).ToString("F1", CultureInfo.InvariantCulture) +
                    ", overlayMs=" +
                    (totalMilliseconds - visualMilliseconds).ToString("F1", CultureInfo.InvariantCulture) +
                    ", totalMs=" +
                    totalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) +
                    ", renderTier=" +
                    (RenderCapability.Tier >> 16));
            }
        }

        private void OnShellUiActiveChanged(bool active)
        {
            if (!Current.Dispatcher.CheckAccess())
            {
                Current.Dispatcher.BeginInvoke(new Action(() => OnShellUiActiveChanged(active)));
                return;
            }

            _shellUiActive = active;
            UpdateSystemCursorVisibility();
            if (!active && _detectorShaking)
            {
                UpdateOverlayMousePosition();
            }
        }

        private void OnMouseMove(object sender, MouseEventExtArgs e)
        {
            lock (_mouseMoveLock)
            {
                _pendingMouseX = e.X;
                _pendingMouseY = e.Y;

                if (_mouseMoveQueued)
                {
                    return;
                }

                _mouseMoveQueued = true;
            }

            Current.Dispatcher.BeginInvoke(new Action(ProcessPendingMouseMove));
        }

        private void OnMouseDown(object sender, MouseEventExtArgs e)
        {
            if (SuppressMouseButton(e.Button, true, _laserPointerActive, ref _suppressedMouseButtons))
            {
                e.Handled = true;
            }

            Action draw = () =>
            {
                if (_laserPointerActive && e.Button == MouseButtons.Left)
                {
                    _laserLeftButtonDown = true;
                    _laserTrailState?.StartStroke(e.X, e.Y);
                }
            };
            if (Dispatcher.CheckAccess()) draw();
            else Dispatcher.BeginInvoke(draw);
        }

        private void OnMouseUp(object sender, MouseEventExtArgs e)
        {
            if (SuppressMouseButton(e.Button, false, _laserPointerActive, ref _suppressedMouseButtons))
            {
                e.Handled = true;
            }

            Action draw = () =>
            {
                if (_laserPointerActive && _laserLeftButtonDown && e.Button == MouseButtons.Left)
                {
                    _laserLeftButtonDown = false;
                    _laserTrailState?.EndStroke(e.X, e.Y);
                }
            };
            if (Dispatcher.CheckAccess()) draw();
            else Dispatcher.BeginInvoke(draw);
        }

        private static bool SuppressMouseButton(
            MouseButtons button, bool down, bool laserActive, ref MouseButtons suppressed)
        {
            if (down)
            {
                suppressed = laserActive ? suppressed | button : suppressed & ~button;
                return laserActive;
            }

            var handled = (suppressed & button) != MouseButtons.None;
            suppressed &= ~button;
            return handled;
        }

        private void OnMouseWheel(object sender, MouseEventExtArgs e)
        {
            if (_laserPointerActive)
            {
                e.Handled = true;
            }
        }

        private void OnLaserToggleRequested(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(
                DispatcherPriority.Input,
                new Action(() => SetLaserPointerActive(!_laserPointerActive)));
        }

        private void OnLaserHoldChanged(bool active)
        {
            Dispatcher.BeginInvoke(
                DispatcherPriority.Input,
                new Action(() => SetLaserPointerActive(active)));
        }

        private void OnLaserCancelRequested(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(
                DispatcherPriority.Input,
                new Action(() =>
                {
                    if (_laserPointerActive)
                    {
                        SetLaserPointerActive(false);
                    }
                }));
        }

        private void ProcessPendingMouseMove()
        {
            int x;
            int y;

            lock (_mouseMoveLock)
            {
                x = _pendingMouseX;
                y = _pendingMouseY;
                _mouseMoveQueued = false;
            }

            if (_laserPointerActive && _laserLeftButtonDown)
            {
                _laserTrailState?.AddPoint(x, y);
            }

            // Nothing is visible while idle: skip all per-move work (cost #2).
            if (!_detectorShaking && !_rolePreviewActive)
            {
                return;
            }

            if (!SystemCursorOverride.IsActive)
            {
                ApplyCurrentCursorVisual(force: false);
            }

            _overlayWindows.ForEach(window => window.UpdateMousePosition(x, y));
        }

        private void SettingsOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "CursorSourceMode" ||
                e.PropertyName == "CursorCollectionName" ||
                e.PropertyName == "CursorSize")
            {
                if ((e.PropertyName == "CursorSourceMode" || e.PropertyName == "CursorCollectionName") &&
                    string.Equals(
                        rattlepop.Properties.Settings.Default.CursorSourceMode,
                        CursorCollectionManager.CollectionMode,
                        StringComparison.OrdinalIgnoreCase))
                {
                    string fallbackCollectionName;
                    if (CursorCollectionManager.TryFallbackMissingSelectedCollection(out fallbackCollectionName))
                    {
                        ShowCollectionFallbackNotification(fallbackCollectionName);
                        return;
                    }
                }

                if (SystemCursorOverride.IsActive)
                {
                    SystemCursorOverride.Restore();
                    SetSystemCursorOverrideOnOverlays(false);
                }

                _lastCursorIdentity = null;
                if (!SystemCursorHider.IsHidden)
                {
                    ApplyCurrentCursorVisual(force: true);
                }

                if (e.PropertyName != "CursorSize" && _settingsWindow == null)
                {
                    StartActiveCollectionPrewarm();
                }
                if (e.PropertyName == "CursorSize")
                {
                    _overlayWindows.ForEach(window => window.ConfigureFollowBox());
                }
                UpdateSystemCursorVisibility();
            }

            if (e.PropertyName == "HideBuiltInCursor")
            {
                UpdateSystemCursorVisibility();
            }

            if (e.PropertyName == "LaserTrailDurationMilliseconds")
            {
                var settings = rattlepop.Properties.Settings.Default;
                var normalized = LaserTrailState.NormalizeTrailDurationMilliseconds(
                    settings.LaserTrailDurationMilliseconds);
                if (settings.LaserTrailDurationMilliseconds != normalized)
                {
                    settings.LaserTrailDurationMilliseconds = normalized;
                    return;
                }

                _laserTrailState?.SetTrailDurationMilliseconds(normalized);
            }
        }

        private void CursorCollectionManagerOnCollectionChanged(object sender, EventArgs e)
        {
            // NotifyCollectionChanged can fire on a background prewarm thread (e.g. when a
            // missing assignments file is written during load). Marshal to the UI thread
            // before touching windows, cursor state, or _prewarmCancellation.
            if (!Current.Dispatcher.CheckAccess())
            {
                Current.Dispatcher.BeginInvoke(new Action(() => CursorCollectionManagerOnCollectionChanged(sender, e)));
                return;
            }

            if (SystemCursorOverride.IsActive)
            {
                SystemCursorOverride.Restore();
                SetSystemCursorOverrideOnOverlays(false);
            }

            _lastCursorIdentity = null;
            if (!SystemCursorHider.IsHidden)
            {
                ApplyCurrentCursorVisual(force: true);
            }

            if (_settingsWindow == null)
            {
                StartActiveCollectionPrewarm();
            }
            UpdateSystemCursorVisibility();
        }

        private bool UpdateSystemCursorVisibility()
        {
            if (!Current.Dispatcher.CheckAccess())
            {
                Current.Dispatcher.BeginInvoke(new Action(() => UpdateSystemCursorVisibility()));
                return false;
            }

            var changed = false;
            var shouldOverrideCursor = _detectorShaking && _shellUiActive && !_rolePreviewActive;
            if (shouldOverrideCursor)
            {
                if (SystemCursorOverride.IsActive)
                {
                    SetSystemCursorOverrideOnOverlays(true);
                    return false;
                }

                if (SystemCursorHider.IsHidden)
                {
                    changed = SystemCursorHider.Restore();
                }

                _lastCursorIdentity = null;
                ApplyCurrentCursorVisual(force: true);
                var applied = SystemCursorOverride.ApplyScaledCursors();
                SetSystemCursorOverrideOnOverlays(applied);
                return applied || changed;
            }

            if (SystemCursorOverride.IsActive)
            {
                var restored = SystemCursorOverride.Restore();
                SetSystemCursorOverrideOnOverlays(false);
                if (!restored)
                {
                    return false;
                }

                _lastCursorIdentity = null;
                ApplyCurrentCursorVisual(force: true);
                changed = true;
            }
            else
            {
                SetSystemCursorOverrideOnOverlays(false);
            }

            var shouldHide = rattlepop.Properties.Settings.Default.HideBuiltInCursor &&
                             !string.Equals(
                                 rattlepop.Properties.Settings.Default.CursorSourceMode,
                                 CursorCollectionManager.SystemMode,
                                 StringComparison.OrdinalIgnoreCase) &&
                             (_detectorShaking || _rolePreviewActive);
            if (shouldHide)
            {
                if (SystemCursorHider.IsHidden)
                {
                    return changed;
                }

                _lastCursorIdentity = null;
                ApplyCurrentCursorVisual(force: true);
                SystemCursorHider.Hide();
                return true;
            }

            if (!SystemCursorHider.IsHidden)
            {
                return changed;
            }

            if (!SystemCursorHider.Restore())
            {
                return false;
            }

            _lastCursorIdentity = null;
            ApplyCurrentCursorVisual(force: true);
            return true;
        }

        private void ApplyCurrentCursorVisual(bool force)
        {
            if (!Current.Dispatcher.CheckAccess())
            {
                Current.Dispatcher.BeginInvoke(new Action(() => ApplyCurrentCursorVisual(force)));
                return;
            }

            var mode = rattlepop.Properties.Settings.Default.CursorSourceMode;

            if (_rolePreviewActive)
            {
                var previewRoleKey = string.IsNullOrWhiteSpace(_rolePreviewRoleKey) ? "arrow" : _rolePreviewRoleKey;
                var previewRole = CursorCollectionManager.GetRole(previewRoleKey);
                var previewIdentity = string.Equals(mode, CursorCollectionManager.SystemMode, StringComparison.OrdinalIgnoreCase)
                    ? "preview-system|" + previewRole.WindowsCursorId
                    : "preview-collection|" + rattlepop.Properties.Settings.Default.CursorCollectionName + "|" + previewRoleKey;

                if (!force && string.Equals(previewIdentity, _lastCursorIdentity, StringComparison.Ordinal))
                {
                    return;
                }

                _lastCursorIdentity = previewIdentity;
                var previewCursorVisual = string.Equals(mode, CursorCollectionManager.SystemMode, StringComparison.OrdinalIgnoreCase)
                    ? CursorVisualLoader.LoadSystemCursorRole(previewRole.WindowsCursorId)
                    : CursorVisualCache.GetRuntimeVisual(previewRoleKey);
                _overlayWindows.ForEach(window => window.SetCursorVisual(previewCursorVisual));
                return;
            }

            var systemCursorHandle = CursorVisualLoader.GetCurrentSystemCursorHandle();
            string roleKey;
            var hasKnownRole = CursorVisualLoader.TryGetWindowsCursorRoleKey(systemCursorHandle, out roleKey);
            var identity = string.Equals(mode, CursorCollectionManager.SystemMode, StringComparison.OrdinalIgnoreCase)
                ? "system|" + systemCursorHandle
                : hasKnownRole
                    ? "collection|" + rattlepop.Properties.Settings.Default.CursorCollectionName + "|" + roleKey
                    : "collection-system|" + systemCursorHandle;

            if (!force && string.Equals(identity, _lastCursorIdentity, StringComparison.Ordinal))
            {
                return;
            }

            _lastCursorIdentity = identity;
            var cursorVisual = !string.Equals(mode, CursorCollectionManager.SystemMode, StringComparison.OrdinalIgnoreCase) && !hasKnownRole
                ? CursorVisualLoader.LoadSystemCursor()
                : CursorVisualLoader.LoadFromSettings(roleKey);
            _overlayWindows.ForEach(window => window.SetCursorVisual(cursorVisual));
        }

        private void ShowCollectionFallbackNotification(string collectionName)
        {
            DebugLog.Write("Cursor collection fallback: " + collectionName + " -> " + CursorCollectionManager.DefaultCollectionName);

            try
            {
                _notifyIcon?.ShowBalloonTip(
                    5000,
                    "Cursor collection unavailable",
                    "\"" + collectionName + "\" is missing or empty. Using " + CursorCollectionManager.DefaultCollectionName + ".",
                    ToolTipIcon.Warning);
            }
            catch
            {
            }
        }

        private void StartActiveCollectionPrewarm()
        {
            CancelActiveCollectionPrewarm();

            if (!string.Equals(
                    rattlepop.Properties.Settings.Default.CursorSourceMode,
                    CursorCollectionManager.CollectionMode,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var source = new CancellationTokenSource();
            lock (_prewarmLock)
            {
                _prewarmCancellation = source;
            }
            var collectionName = rattlepop.Properties.Settings.Default.CursorCollectionName;
            DebugLog.Write("Active collection prewarm started: " + collectionName);

            CursorRenderPrewarmer.PrewarmCollectionAsync(collectionName, null, source.Token)
                .ContinueWith(task =>
                {
                    lock (_prewarmLock)
                    {
                        if (ReferenceEquals(_prewarmCancellation, source))
                        {
                            _prewarmCancellation = null;
                        }

                        source.Dispose();
                    }

                    if (task.IsCanceled)
                    {
                        DebugLog.Write("Active collection prewarm canceled: " + collectionName);
                    }
                    else if (task.IsFaulted)
                    {
                        DebugLog.WriteException("Active collection prewarm failed: " + collectionName, task.Exception?.GetBaseException());
                    }
                    else
                    {
                        DebugLog.Write("Active collection prewarm completed: " + collectionName);
                    }

                }, TaskScheduler.Default);
        }

        private void CancelActiveCollectionPrewarm()
        {
            lock (_prewarmLock)
            {
                var source = _prewarmCancellation;
                if (source == null)
                {
                    return;
                }

                _prewarmCancellation = null;
                source.Cancel();
            }
        }

        private List<ScreenInfo> GetScreenInfos()
        {
            List<ScreenInfo> screenInfos = new List<ScreenInfo>();

            foreach (System.Windows.Forms.Screen screen in System.Windows.Forms.Screen.AllScreens)
            {
                screenInfos.Add(new ScreenInfo()
                {
                    Name = screen.DeviceName,
                    BoundX = screen.Bounds.X,
                    BoundY = screen.Bounds.Y,
                    BoundWidth = screen.Bounds.Width,
                    BoundHeight = screen.Bounds.Height,
                    WorkX = screen.WorkingArea.X,
                    WorkY = screen.WorkingArea.Y,
                    WorkWidth = screen.WorkingArea.Width,
                    WorkHeight = screen.WorkingArea.Height,
                    Primary = screen.Primary,
                    Bpp = screen.BitsPerPixel
                });
            }

            return screenInfos;
        }
    }

    internal static class AppTheme
    {
        public const string SystemMode = "System";
        public const string DarkMode = "Dark";
        public const string LightMode = "Light";

        private static bool _initialized;

        public static void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            ApplySavedTheme();
            rattlepop.Properties.Settings.Default.PropertyChanged += SettingsOnPropertyChanged;
            SystemEvents.UserPreferenceChanged += SystemEventsOnUserPreferenceChanged;
        }

        public static void Dispose()
        {
            if (!_initialized)
            {
                return;
            }

            rattlepop.Properties.Settings.Default.PropertyChanged -= SettingsOnPropertyChanged;
            SystemEvents.UserPreferenceChanged -= SystemEventsOnUserPreferenceChanged;
            _initialized = false;
        }

        public static bool IsDarkMode(string mode)
        {
            var normalized = NormalizeThemeMode(mode);
            return string.Equals(normalized, SystemMode, StringComparison.OrdinalIgnoreCase)
                ? !IsWindowsLightTheme()
                : string.Equals(normalized, DarkMode, StringComparison.OrdinalIgnoreCase);
        }

        public static string NormalizeThemeMode(string mode)
        {
            if (string.Equals(mode, SystemMode, StringComparison.OrdinalIgnoreCase))
            {
                return SystemMode;
            }

            return string.Equals(mode, LightMode, StringComparison.OrdinalIgnoreCase) ? LightMode : DarkMode;
        }

        public static void ApplySavedTheme()
        {
            var app = System.Windows.Application.Current;
            if (app == null)
            {
                return;
            }

            if (!app.Dispatcher.CheckAccess())
            {
                app.Dispatcher.BeginInvoke(new Action(ApplySavedTheme));
                return;
            }

            ApplyTheme(rattlepop.Properties.Settings.Default.ThemeMode);
        }

        private static void SettingsOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "ThemeMode")
            {
                ApplySavedTheme();
            }
        }

        private static void SystemEventsOnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (string.Equals(
                NormalizeThemeMode(rattlepop.Properties.Settings.Default.ThemeMode),
                SystemMode,
                StringComparison.OrdinalIgnoreCase))
            {
                ApplySavedTheme();
            }
        }

        private static void ApplyTheme(string mode)
        {
            var app = System.Windows.Application.Current;
            if (app == null)
            {
                return;
            }

            var light = !IsDarkMode(mode);
            var resources = app.Resources;

            SetBrush(resources, "Theme.WindowBackgroundBrush", light ? "#FFF7F7F7" : "#FF1E1F23");
            SetBrush(resources, "Theme.ControlBackgroundBrush", light ? "#FFFFFFFF" : "#FF25272D");
            SetBrush(resources, "Theme.ControlBackgroundHoverBrush", light ? "#FFF3F4F6" : "#FF30333B");
            SetBrush(resources, "Theme.ControlForegroundBrush", light ? "#FF111827" : "#FFE5E7EB");
            SetBrush(resources, "Theme.SecondaryForegroundBrush", light ? "#FF4B5563" : "#FFB4BBC7");
            SetBrush(resources, "Theme.BorderBrush", light ? "#FFB9C0C9" : "#FF4B5563");
            SetBrush(resources, "Theme.InputBackgroundBrush", light ? "#FFFFFFFF" : "#FF15171B");
            SetBrush(resources, "Theme.InputForegroundBrush", light ? "#FF111827" : "#FFE5E7EB");
            SetBrush(resources, "Theme.ButtonBackgroundBrush", light ? "#FFFFFFFF" : "#FF2D3038");
            SetBrush(resources, "Theme.ButtonHoverBrush", light ? "#FFE8EEF8" : "#FF3A3F4A");
            SetBrush(resources, "Theme.ButtonPressedBrush", light ? "#FFD7E3F5" : "#FF474E5C");
            SetBrush(resources, "Theme.DisabledForegroundBrush", light ? "#FF8B95A3" : "#FF737A86");
            SetBrush(resources, "Theme.SelectionBrush", light ? "#FF2563EB" : "#FF60A5FA");
            SetBrush(resources, "Theme.SelectionForegroundBrush", "#FFFFFFFF");
            SetBrush(resources, "Theme.GridHeaderBrush", light ? "#FFF0F2F5" : "#FF2B2E36");
            SetBrush(resources, "Theme.GridAltBrush", light ? "#FFF8FAFC" : "#FF202228");
            SetBrush(resources, "Theme.AccentBlueBrush", light ? "#FF2563EB" : "#FF60A5FA");
            SetBrush(resources, "Theme.AccentRedBrush", light ? "#FFDC2626" : "#FFF87171");
            SetBrush(resources, "Theme.SuccessBrush", light ? "#FF16A34A" : "#FF4ADE80");
            SetBrush(resources, "Theme.PreviewCheckerBaseBrush", light ? "#FFE5E7EB" : "#FF181A1F");
            SetBrush(resources, "Theme.PreviewCheckerAltBrush", light ? "#FFFFFFFF" : "#FF252830");
            SetBrush(resources, "Theme.RailBackgroundBrush", light ? "#FFFBFBFA" : "#FF15181D");
            SetBrush(resources, "Theme.SurfaceBrush", light ? "#FFFFFFFF" : "#FF1B1F25");
            SetBrush(resources, "Theme.SurfaceAltBrush", light ? "#FFF5F6F7" : "#FF20252C");
            SetBrush(resources, "Theme.AccentStrongBrush", light ? "#FF075CCB" : "#FF0A66E8");
            SetBrush(resources, "Theme.AccentSoftBrush", light ? "#FFE8EEF8" : "#FF233044");
            SetBrush(resources, "Theme.FocusBrush", light ? "#FF075CCB" : "#FF5AA2FF");
            SetBrush(resources, "Theme.WarningBrush", light ? "#FFF0A900" : "#FFFFBE18");
            SetBrush(resources, "Theme.CheckerCornerBrush", light ? "#FF075CCB" : "#FF2B8DFF");

            SetBrush(resources, SystemColors.WindowBrushKey, light ? "#FFFFFFFF" : "#FF15171B");
            SetBrush(resources, SystemColors.WindowTextBrushKey, light ? "#FF111827" : "#FFE5E7EB");
            SetBrush(resources, SystemColors.ControlBrushKey, light ? "#FFF7F7F7" : "#FF25272D");
            SetBrush(resources, SystemColors.ControlTextBrushKey, light ? "#FF111827" : "#FFE5E7EB");
            SetBrush(resources, SystemColors.HighlightBrushKey, light ? "#FF2563EB" : "#FF60A5FA");
            SetBrush(resources, SystemColors.HighlightTextBrushKey, "#FFFFFFFF");
            SetBrush(resources, SystemColors.GrayTextBrushKey, light ? "#FF8B95A3" : "#FF737A86");
            SetBrush(resources, SystemColors.MenuBrushKey, light ? "#FFFFFFFF" : "#FF15171B");
            SetBrush(resources, SystemColors.MenuTextBrushKey, light ? "#FF111827" : "#FFE5E7EB");
            SetBrush(resources, SystemColors.InfoBrushKey, "#FFFFFFFF");
            SetBrush(resources, SystemColors.InfoTextBrushKey, "#FF000000");
        }

        private static bool IsWindowsLightTheme()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var value = key?.GetValue("AppsUseLightTheme");
                    return !(value is int) || (int)value != 0;
                }
            }
            catch (Exception ex) when (
                ex is UnauthorizedAccessException ||
                ex is System.Security.SecurityException ||
                ex is System.IO.IOException)
            {
                DebugLog.WriteException("Windows theme read failed", ex);
                return false;
            }
        }

        private static void SetBrush(ResourceDictionary resources, object key, string color)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            resources[key] = brush;
        }
    }
}
