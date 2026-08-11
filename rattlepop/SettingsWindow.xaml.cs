using rattlepop.Cursors;
using rattlepop.Licensing;
using rattlepop.Startup;
using rattlepop.Util;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Input = System.Windows.Input;

namespace rattlepop
{
    internal enum SettingsSection
    {
        Overview,
        Cursor,
        Triggers,
        License,
        Advanced,
        About
    }

    /// <summary>
    /// Interaction logic for SettingsWindow.xaml
    /// </summary>
    public partial class SettingsWindow
    {
        private bool _loading = true;
        private CancellationTokenSource _prewarmCancellation;
        private readonly DispatcherTimer _debounceTimer;
        private bool _needsCursorEditorUpdate;
        private bool _needsCursorStatusUpdate;
        private bool _needsRemoveCollectionButtonUpdate;
        private bool _needsCollectionUiAvailabilityUpdate;
        private bool _needsPrewarmRestart;
        private bool _settingsSaveErrorShown;
        private bool _syncingCollectionSelector;
        private bool _licenseStateSubscribed;
        private bool _cursorSectionInitialized;
        private bool _needsSettingsSave;
        private bool _closed;
        private readonly HashSet<string> _recordingHotkeyModifiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _recordingHotkey;
        private bool _suppressNextAltGrControlKeyUp;
        private string _recordingHotkeyKey = HotkeySettings.DefaultKey;
        private static readonly string[] CursorSettingNames =
        {
            "CursorSize",
            "CursorAnimationLength",
            "CursorVisibleDuration",
            "HideBuiltInCursor"
        };

        private static readonly string[] ShakeSettingNames =
        {
            "ShakeActivationEnabled",
            "HotkeyActivationEnabled",
            "HotkeyActivationMode",
            "HotkeyActivationMethod",
            "HotkeyDoubleControlRequireWindowsKey",
            "HotkeyModifiers",
            "HotkeyKey",
            "ShakeTrackingInterval",
            "ShakeMinimumSpeed",
            "ShakeMinimumTurns"
        };

        public SettingsWindow()
        {
            InitializeComponent();
            ConstrainToWorkArea();
            AnimationLengthSlider.Minimum = CursorAnimationSettings.MinimumAnimationLength;
            LoadActivationComboItems();
            Title = App.DisplayNameWithVersion;
            VersionTextBlock.Text = App.DisplayNameWithVersion;
            OverviewNavigationButton.IsChecked = true;
            LicensePanelControl.ActivationCelebrationChanged += LicensePanelControl_OnActivationCelebrationChanged;
            _debounceTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(100)
            };
            _debounceTimer.Tick += DebounceTimer_Tick;
        }

        private void ConstrainToWorkArea()
        {
            const double windowMargin = 16;
            var workArea = SystemParameters.WorkArea;
            var availableWidth = Math.Max(1, workArea.Width - windowMargin);
            var availableHeight = Math.Max(1, workArea.Height - windowMargin);

            MinWidth = Math.Min(MinWidth, availableWidth);
            MinHeight = Math.Min(MinHeight, availableHeight);
            MaxWidth = availableWidth;
            MaxHeight = availableHeight;
            Width = Math.Min(Width, availableWidth);
            Height = Math.Min(Height, availableHeight);
        }

        /// <summary>
        /// Called when the window is successfully loaded. Does view initialization.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            LoadSettingsToControls();
            _loading = false;
            if (!_licenseStateSubscribed)
            {
                LicenseState.Changed += LicenseStateOnChanged;
                _licenseStateSubscribed = true;
            }
        }

        private void LoadSettingsToControls()
        {
            _loading = true;

            SelectThemeMode(Properties.Settings.Default.ThemeMode);
            StartMinimizedToTrayCheckBox.IsChecked = Properties.Settings.Default.StartMinimizedToTray;
            RunAtWindowsStartupCheckBox.IsChecked = RunOnStartup.isRunOnStartup();
            DebugEnabledCheckBox.IsChecked = Properties.Settings.Default.DebugEnabled;
            ShakeActivationEnabledCheckBox.IsChecked = Properties.Settings.Default.ShakeActivationEnabled;
            HotkeyActivationEnabledCheckBox.IsChecked = Properties.Settings.Default.HotkeyActivationEnabled;
            EnsureActivationSourceSelected();
            NormalizeHotkeySettingValues();
            SelectComboBoxItemByTag(HotkeyActivationModeComboBox, Properties.Settings.Default.HotkeyActivationMode);
            SelectComboBoxItemByTag(HotkeyActivationMethodComboBox, Properties.Settings.Default.HotkeyActivationMethod);
            HotkeyDoubleControlRequireWindowsKeyCheckBox.IsChecked =
                Properties.Settings.Default.HotkeyDoubleControlRequireWindowsKey;
            UpdateHotkeyDisplay();
            UpdateActivationUiAvailability();
            ShakeTrackingIntervalSlider.Value = Properties.Settings.Default.ShakeTrackingInterval;
            ShakeMinimumSpeedSlider.Value = Properties.Settings.Default.ShakeMinimumSpeed;
            ShakeMinimumTurnsSlider.Value = Properties.Settings.Default.ShakeMinimumTurns;

            if (_cursorSectionInitialized)
            {
                LoadCursorSettingsToControls();
            }

            UpdateShellSummary();
            UpdateAboutInformation();
        }

        private void LoadCursorSettingsToControls()
        {
            SelectCursorSourceMode(GetSavedCursorSourceMode());
            LoadCollectionsToControls();
            NormalizeCursorTimingSettings();
            SizeSlider.Value = Properties.Settings.Default.CursorSize;
            AnimationLengthSlider.Value = Properties.Settings.Default.CursorAnimationLength;
            VisibleDurationSlider.Value = Properties.Settings.Default.CursorVisibleDuration;
            HideBuiltInCursorCheckBox.IsChecked = Properties.Settings.Default.HideBuiltInCursor;
            SyncHideBuiltInCursorAvailability(saveWhenChanged: true);
            UpdateCursorEditor(loadPreviews: false);
            UpdateCursorStatus();
            UpdateRemoveCollectionButton();
            UpdateCollectionUiAvailability();
        }

        private void EnsureCursorSectionInitialized()
        {
            if (_cursorSectionInitialized)
            {
                return;
            }

            _cursorSectionInitialized = true;
            var wasLoading = _loading;
            _loading = true;
            try
            {
                CursorCollectionManager.InitializeDefaults();
                LoadBundledCollectionImages();
                LoadCursorSettingsToControls();
            }
            finally
            {
                _loading = wasLoading;
            }
        }

        private void LoadCollectionsToControls()
        {
            var collectionNames = CursorCollectionManager.GetCollectionNames();

            CollectionComboBox.Items.Clear();
            foreach (var collectionName in collectionNames)
            {
                CollectionComboBox.Items.Add(collectionName);
            }

            SelectCollection(Properties.Settings.Default.CursorCollectionName);
            UpdateBundledCollectionSelector();
            LoadRemoveCollections(collectionNames, null);
        }

        private void LoadRemoveCollections(IEnumerable<string> collectionNames, string preferredCollectionName)
        {
            RemoveCollectionComboBox.Items.Clear();
            foreach (var collectionName in collectionNames.Where(CursorCollectionManager.CanRemoveCollection))
            {
                RemoveCollectionComboBox.Items.Add(collectionName);
            }

            SelectRemoveCollection(preferredCollectionName);
            UpdateRemoveCollectionButton();
        }

        private void LoadBundledCollectionImages()
        {
            LoadCollectionImage(CursorCollectionManager.DefaultCollectionName, StandardCollectionImage);
            LoadCollectionImage("Standard Black", StandardBlackCollectionImage);
            LoadCollectionImage("Adwaita", ClassicAdwaitaCollectionImage);
            LoadCollectionImage("Adwaita Yellow", AdwaitaYellowCollectionImage);
        }

        private static void LoadCollectionImage(string collectionName, Image image)
        {
            try
            {
                var assignments = CursorCollectionManager.LoadAssignments(collectionName);
                string fileName;
                if (!assignments.TryGetValue("arrow", out fileName) || string.IsNullOrWhiteSpace(fileName))
                {
                    return;
                }

                var filePath = Path.Combine(CursorCollectionManager.GetCollectionPath(collectionName), Path.GetFileName(fileName));
                image.Source = File.Exists(filePath) ? CursorVisualLoader.LoadPngPreview(filePath) : null;
            }
            catch (Exception ex) when (IsExpectedUserFileException(ex))
            {
                DebugLog.WriteException("Collection selector preview failed: " + collectionName, ex);
            }
        }

        private void SelectThemeMode(string mode)
        {
            var normalized = AppTheme.NormalizeThemeMode(mode);
            SystemThemeRadioButton.IsChecked = string.Equals(normalized, AppTheme.SystemMode, StringComparison.OrdinalIgnoreCase);
            LightThemeRadioButton.IsChecked = string.Equals(normalized, AppTheme.LightMode, StringComparison.OrdinalIgnoreCase);
            DarkThemeRadioButton.IsChecked = string.Equals(normalized, AppTheme.DarkMode, StringComparison.OrdinalIgnoreCase);
        }

        private void UpdateBundledCollectionSelector()
        {
            var selected = GetSelectedCollectionName();
            _syncingCollectionSelector = true;
            try
            {
                StandardCollectionRadioButton.IsChecked = string.Equals(selected, "Standard", StringComparison.OrdinalIgnoreCase);
                StandardBlackCollectionRadioButton.IsChecked = string.Equals(selected, "Standard Black", StringComparison.OrdinalIgnoreCase);
                ClassicAdwaitaCollectionRadioButton.IsChecked = string.Equals(selected, "Adwaita", StringComparison.OrdinalIgnoreCase);
                AdwaitaYellowCollectionRadioButton.IsChecked = string.Equals(selected, "Adwaita Yellow", StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                _syncingCollectionSelector = false;
            }
        }

        private void SelectCursorSourceMode(string mode)
        {
            foreach (var item in CursorSourceComboBox.Items)
            {
                var comboBoxItem = item as ComboBoxItem;
                if (string.Equals(comboBoxItem?.Tag as string, mode, StringComparison.OrdinalIgnoreCase))
                {
                    CursorSourceComboBox.SelectedItem = comboBoxItem;
                    return;
                }
            }

            CursorSourceComboBox.SelectedIndex = 0;
        }

        private void LoadActivationComboItems()
        {
            HotkeyActivationModeComboBox.Items.Clear();
            AddComboBoxItem(HotkeyActivationModeComboBox, "Hold", HotkeySettings.HoldMode);
            AddComboBoxItem(HotkeyActivationModeComboBox, "Toggle", HotkeySettings.ToggleMode);

            HotkeyActivationMethodComboBox.Items.Clear();
            AddComboBoxItem(HotkeyActivationMethodComboBox, "Shortcut", HotkeySettings.ShortcutMethod);
            AddComboBoxItem(HotkeyActivationMethodComboBox, "Double Left Ctrl", HotkeySettings.DoubleLeftControlMethod);
            AddComboBoxItem(HotkeyActivationMethodComboBox, "Double Right Ctrl", HotkeySettings.DoubleRightControlMethod);
            AddComboBoxItem(HotkeyActivationMethodComboBox, "Double Either Ctrl", HotkeySettings.DoubleEitherControlMethod);
        }

        private static void AddComboBoxItem(ComboBox comboBox, string content, string tag)
        {
            comboBox.Items.Add(new ComboBoxItem
            {
                Content = content,
                Tag = tag
            });
        }

        private static void SelectComboBoxItemByTag(ComboBox comboBox, string tag)
        {
            foreach (var item in comboBox.Items)
            {
                var comboBoxItem = item as ComboBoxItem;
                if (string.Equals(comboBoxItem?.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
                {
                    comboBox.SelectedItem = comboBoxItem;
                    return;
                }
            }

            comboBox.SelectedIndex = comboBox.Items.Count > 0 ? 0 : -1;
        }

        private static string GetSelectedComboBoxTag(ComboBox comboBox, string fallback)
        {
            var comboBoxItem = comboBox.SelectedItem as ComboBoxItem;
            return comboBoxItem?.Tag as string ?? fallback;
        }

        internal void SelectSection(SettingsSection section)
        {
            var navigationButton = GetNavigationButton(section);
            if (navigationButton.IsChecked == true)
            {
                ShowSection(section);
                return;
            }

            navigationButton.IsChecked = true;
        }

        private RadioButton GetNavigationButton(SettingsSection section)
        {
            switch (section)
            {
                case SettingsSection.Cursor:
                    return CursorNavigationButton;
                case SettingsSection.Triggers:
                    return TriggersNavigationButton;
                case SettingsSection.License:
                    return LicenseNavigationButton;
                case SettingsSection.Advanced:
                    return AdvancedNavigationButton;
                case SettingsSection.About:
                    return AboutNavigationButton;
                default:
                    return OverviewNavigationButton;
            }
        }

        private void NavigationButton_OnChecked(object sender, RoutedEventArgs e)
        {
            var button = sender as RadioButton;
            SettingsSection section;
            if (button == null || !Enum.TryParse(button.Tag as string, true, out section))
            {
                return;
            }

            ShowSection(section);
        }

        private void ShowSection(SettingsSection section)
        {
            if (section == SettingsSection.Cursor)
            {
                EnsureCursorSectionInitialized();
            }

            OverviewPage.Visibility = section == SettingsSection.Overview ? Visibility.Visible : Visibility.Collapsed;
            CursorPage.Visibility = section == SettingsSection.Cursor ? Visibility.Visible : Visibility.Collapsed;
            TriggersPage.Visibility = section == SettingsSection.Triggers ? Visibility.Visible : Visibility.Collapsed;
            LicensePage.Visibility = section == SettingsSection.License ? Visibility.Visible : Visibility.Collapsed;
            AdvancedPage.Visibility = section == SettingsSection.Advanced ? Visibility.Visible : Visibility.Collapsed;
            AboutPage.Visibility = section == SettingsSection.About ? Visibility.Visible : Visibility.Collapsed;

            if (section != SettingsSection.Cursor)
            {
                (Application.Current as App)?.EndCursorRolePreview();
            }

            if (section == SettingsSection.License)
            {
                LicensePanelControl.FocusLicenseKey();
            }

            if (section == SettingsSection.About)
            {
                UpdateAboutInformation();
            }

            MainScrollViewer.ScrollToTop();
        }

        private void OverviewRouteButton_OnClick(object sender, RoutedEventArgs e)
        {
            var button = sender as FrameworkElement;
            SettingsSection section;
            if (button != null && Enum.TryParse(button.Tag as string, true, out section))
            {
                SelectSection(section);
            }
        }

        private void SelectCollection(string collectionName)
        {
            foreach (var item in CollectionComboBox.Items)
            {
                var itemText = item as string;
                if (string.Equals(itemText, collectionName, StringComparison.OrdinalIgnoreCase))
                {
                    CollectionComboBox.SelectedItem = itemText;
                    return;
                }
            }

            if (CollectionComboBox.Items.Count > 0)
            {
                CollectionComboBox.SelectedIndex = 0;
            }
        }

        private void SelectRemoveCollection(string collectionName)
        {
            if (!string.IsNullOrWhiteSpace(collectionName))
            {
                foreach (var item in RemoveCollectionComboBox.Items)
                {
                    var itemText = item as string;
                    if (string.Equals(itemText, collectionName, StringComparison.OrdinalIgnoreCase))
                    {
                        RemoveCollectionComboBox.SelectedItem = itemText;
                        return;
                    }
                }
            }

            RemoveCollectionComboBox.SelectedIndex = RemoveCollectionComboBox.Items.Count > 0 ? 0 : -1;
        }

        private string GetCursorSourceMode()
        {
            var comboBoxItem = CursorSourceComboBox.SelectedItem as ComboBoxItem;
            return comboBoxItem?.Tag as string ?? GetSavedCursorSourceMode();
        }

        private static string GetSavedCursorSourceMode()
        {
            return string.Equals(Properties.Settings.Default.CursorSourceMode, CursorCollectionManager.SystemMode, StringComparison.OrdinalIgnoreCase)
                ? CursorCollectionManager.SystemMode
                : CursorCollectionManager.CollectionMode;
        }

        private string GetSelectedCollectionName()
        {
            var selected = CollectionComboBox.SelectedItem as string;
            if (!string.IsNullOrWhiteSpace(selected))
            {
                return selected;
            }

            var saved = Properties.Settings.Default.CursorCollectionName;
            return string.IsNullOrWhiteSpace(saved) ? CursorCollectionManager.DefaultCollectionName : saved;
        }

        private string GetSelectedRemoveCollectionName()
        {
            return RemoveCollectionComboBox.SelectedItem as string;
        }

        private void EnsureActivationSourceSelected(object changedSource = null)
        {
            if (ShakeActivationEnabledCheckBox.IsChecked != true && HotkeyActivationEnabledCheckBox.IsChecked != true)
            {
                if (ReferenceEquals(changedSource, ShakeActivationEnabledCheckBox))
                {
                    HotkeyActivationEnabledCheckBox.IsChecked = true;
                }
                else
                {
                    ShakeActivationEnabledCheckBox.IsChecked = true;
                }

                DebugLog.Write("Activation source fallback: at least one source must stay enabled.");
            }
        }

        private void NormalizeHotkeySettingValues()
        {
            Properties.Settings.Default.HotkeyActivationMode =
                HotkeySettings.NormalizeActivationMode(Properties.Settings.Default.HotkeyActivationMode);
            Properties.Settings.Default.HotkeyActivationMethod =
                HotkeySettings.NormalizeActivationMethod(Properties.Settings.Default.HotkeyActivationMethod);
            Properties.Settings.Default.HotkeyModifiers = HotkeySettings.NormalizeModifiers(Properties.Settings.Default.HotkeyModifiers);
            Properties.Settings.Default.HotkeyKey = HotkeySettings.NormalizeKey(Properties.Settings.Default.HotkeyKey);

            if (HotkeySettings.IsEmpty(Properties.Settings.Default.HotkeyModifiers, Properties.Settings.Default.HotkeyKey))
            {
                Properties.Settings.Default.HotkeyModifiers = HotkeySettings.DefaultModifiers;
                Properties.Settings.Default.HotkeyKey = HotkeySettings.DefaultKey;
            }
        }

        private void NormalizeCursorTimingSettings()
        {
            var normalizedAnimationLength = CursorAnimationSettings.NormalizeLength(Properties.Settings.Default.CursorAnimationLength);
            if (Properties.Settings.Default.CursorAnimationLength == normalizedAnimationLength)
            {
                return;
            }

            DebugLog.Write(
                "Cursor animation length normalized: configuredMs=" +
                Properties.Settings.Default.CursorAnimationLength +
                ", effectiveMs=" +
                normalizedAnimationLength);
            Properties.Settings.Default.CursorAnimationLength = normalizedAnimationLength;
            SaveSettings();
        }

        private void SaveActivationSettings(object changedSource = null)
        {
            EnsureActivationSourceSelected(changedSource);
            NormalizeHotkeySettingValues();

            var oldConfig = GetActivationLogSummary();
            Properties.Settings.Default.ShakeActivationEnabled = ShakeActivationEnabledCheckBox.IsChecked == true;
            Properties.Settings.Default.HotkeyActivationEnabled = HotkeyActivationEnabledCheckBox.IsChecked == true;
            Properties.Settings.Default.HotkeyActivationMode = GetSelectedComboBoxTag(HotkeyActivationModeComboBox, HotkeySettings.HoldMode);
            Properties.Settings.Default.HotkeyActivationMethod = GetSelectedComboBoxTag(
                HotkeyActivationMethodComboBox,
                HotkeySettings.ShortcutMethod);
            Properties.Settings.Default.HotkeyDoubleControlRequireWindowsKey =
                HotkeyDoubleControlRequireWindowsKeyCheckBox.IsChecked == true;
            NormalizeHotkeySettingValues();
            SaveSettings();
            UpdateActivationUiAvailability();
            UpdateHotkeyDisplay();

            var newConfig = GetActivationLogSummary();
            if (!string.Equals(oldConfig, newConfig, StringComparison.Ordinal))
            {
                DebugLog.Write("Activation settings saved: " + newConfig);
            }

            UpdateShellSummary();
        }

        private void UpdateActivationUiAvailability()
        {
            var shakeEnabled = ShakeActivationEnabledCheckBox.IsChecked == true;
            var hotkeyEnabled = HotkeyActivationEnabledCheckBox.IsChecked == true;
            var method = GetSelectedComboBoxTag(
                HotkeyActivationMethodComboBox,
                HotkeySettings.ShortcutMethod);
            var doubleControl = HotkeySettings.IsDoubleControlMethod(method);
            var toggleMode = string.Equals(
                GetSelectedComboBoxTag(HotkeyActivationModeComboBox, HotkeySettings.HoldMode),
                HotkeySettings.ToggleMode,
                StringComparison.OrdinalIgnoreCase);

            HotkeyActivationControlsGrid.IsEnabled = hotkeyEnabled;
            ShakeActivationControlsGrid.IsEnabled = shakeEnabled;
            HotkeyRecorderPanel.Visibility = doubleControl ? Visibility.Collapsed : Visibility.Visible;
            DoubleControlOptionsPanel.Visibility = doubleControl ? Visibility.Visible : Visibility.Collapsed;
            HotkeyInputLabel.Content = doubleControl ? "Options" : "Shortcut";
            DoubleControlHelpTextBlock.Text =
                (toggleMode
                    ? "Press the selected Ctrl key twice to toggle activation. "
                    : "Tap the selected Ctrl key once, then hold the second press until you want to deactivate. ") +
                "The keys are passed through to Windows and other apps. StickyKeys may latch Ctrl, FilterKeys may ignore the second press, and the gesture may also trigger PowerToys or Windows pointer-location effects.";
        }

        private void UpdateHotkeyDisplay()
        {
            if (_recordingHotkey)
            {
                return;
            }

            HotkeyDisplayTextBox.Text = HotkeySettings.FormatDisplay(
                Properties.Settings.Default.HotkeyModifiers,
                Properties.Settings.Default.HotkeyKey);
            HotkeyRecordButton.Content = "_Record";
        }

        private string GetActivationLogSummary()
        {
            return "Shake=" + (Properties.Settings.Default.ShakeActivationEnabled ? "On" : "Off") +
                   ", Hotkey=" + (Properties.Settings.Default.HotkeyActivationEnabled ? "On" : "Off") +
                   ", Mode=" + HotkeySettings.NormalizeActivationMode(Properties.Settings.Default.HotkeyActivationMode) +
                   ", Method=" + HotkeySettings.FormatActivationMethod(Properties.Settings.Default.HotkeyActivationMethod) +
                   ", WinGuard=" + (Properties.Settings.Default.HotkeyDoubleControlRequireWindowsKey ? "On" : "Off") +
                   ", Shortcut=" + HotkeySettings.FormatDisplay(
                       Properties.Settings.Default.HotkeyModifiers,
                       Properties.Settings.Default.HotkeyKey);
        }

        private void HotkeyRecordButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            StartHotkeyRecording();
        }

        private void HotkeyResetButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            if (_recordingHotkey)
            {
                StopHotkeyRecording();
            }

            SaveHotkeyShortcut(HotkeySettings.DefaultModifiers, HotkeySettings.DefaultKey, "Hotkey shortcut reset");
        }

        private void StartHotkeyRecording()
        {
            _recordingHotkey = true;
            _suppressNextAltGrControlKeyUp = false;
            _recordingHotkeyModifiers.Clear();
            _recordingHotkeyKey = HotkeySettings.DefaultKey;
            HotkeyDisplayTextBox.Text = "Press shortcut...";
            HotkeyRecordButton.Content = "Recording";
            HotkeyDisplayTextBox.Focus();
            Input.Keyboard.Focus(HotkeyDisplayTextBox);

            // Silence the live hotkey detector so keys typed into the recorder do not
            // activate the overlay while recording.
            (Application.Current as App)?.SetHotkeyRecording(true);
        }

        private void StopHotkeyRecording()
        {
            var wasRecording = _recordingHotkey;
            _recordingHotkey = false;
            _suppressNextAltGrControlKeyUp = false;
            _recordingHotkeyModifiers.Clear();
            _recordingHotkeyKey = HotkeySettings.DefaultKey;
            HotkeyRecordButton.Content = "_Record";

            if (wasRecording)
            {
                (Application.Current as App)?.SetHotkeyRecording(false);
            }
        }

        private void CancelHotkeyRecording()
        {
            StopHotkeyRecording();
            UpdateHotkeyDisplay();
            DebugLog.Write("Hotkey shortcut recording canceled.");
        }

        private void HotkeyDisplayTextBox_OnLostKeyboardFocus(object sender, Input.KeyboardFocusChangedEventArgs e)
        {
            if (_recordingHotkey)
            {
                CancelHotkeyRecording();
            }
        }

        private void HotkeyDisplayTextBox_OnPreviewKeyDown(object sender, Input.KeyEventArgs e)
        {
            if (!_recordingHotkey)
            {
                return;
            }

            e.Handled = true;
            var key = GetEffectiveKey(e);
            if (IsAltGrActive(key))
            {
                IgnoreAltGrRecordingKey();
                return;
            }

            if (key == Input.Key.Escape)
            {
                CancelHotkeyRecording();
                return;
            }

            if (key == Input.Key.Back || key == Input.Key.Delete)
            {
                StopHotkeyRecording();
                SaveHotkeyShortcut(HotkeySettings.DefaultModifiers, HotkeySettings.DefaultKey, "Hotkey shortcut reset");
                return;
            }

            CaptureCurrentModifiers();
            var modifier = GetModifierFromInputKey(key);
            if (modifier != null)
            {
                _recordingHotkeyModifiers.Add(modifier);
                UpdateRecordingHotkeyDisplay();
                return;
            }

            var settingKey = GetSettingKeyFromInputKey(key);
            if (settingKey != null)
            {
                // A non-modifier key completes the shortcut (e.g. Ctrl+A). Commit immediately
                // so the user does not have to release keys in a particular order.
                _recordingHotkeyKey = settingKey;
                UpdateRecordingHotkeyDisplay();
                FinalizeHotkeyRecording();
                return;
            }

            // Non-modifier key we cannot bind: tell the user instead of silently ignoring it.
            HotkeyDisplayTextBox.Text = "Unsupported key. Use letters, digits, F1-F12 or Space.";
        }

        private void HotkeyDisplayTextBox_OnPreviewKeyUp(object sender, Input.KeyEventArgs e)
        {
            if (!_recordingHotkey)
            {
                return;
            }

            e.Handled = true;
            var key = GetEffectiveKey(e);
            if (IsAltGrActive(key))
            {
                IgnoreAltGrRecordingKey();
                return;
            }

            if (_suppressNextAltGrControlKeyUp && IsControlInputKey(key))
            {
                _suppressNextAltGrControlKeyUp = false;
                _recordingHotkeyModifiers.Remove("Control");
                UpdateRecordingHotkeyDisplay();
                return;
            }

            // A non-modifier key commits on key-down. On key-up we only finalize modifier-only
            // shortcuts, and only once every tracked key is released, so combos like Ctrl+Shift
            // can be built up without an early partial-release commit.
            if (HasRecordedHotkey() && AreAllRecordingKeysReleased())
            {
                FinalizeHotkeyRecording();
            }
        }

        private static bool AreAllRecordingKeysReleased()
        {
            return !Input.Keyboard.IsKeyDown(Input.Key.LeftCtrl) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.RightCtrl) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.LeftAlt) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.RightAlt) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.LeftShift) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.RightShift);
        }

        private void UpdateRecordingHotkeyDisplay()
        {
            HotkeyDisplayTextBox.Text = HasRecordedHotkey()
                ? HotkeySettings.FormatDisplay(GetRecordingModifiers(), _recordingHotkeyKey)
                : "Press shortcut...";
        }

        private bool HasRecordedHotkey()
        {
            return _recordingHotkeyModifiers.Count > 0 ||
                   !string.Equals(_recordingHotkeyKey, HotkeySettings.DefaultKey, StringComparison.OrdinalIgnoreCase);
        }

        private void FinalizeHotkeyRecording()
        {
            var modifiers = GetRecordingModifiers();
            var key = _recordingHotkeyKey;
            StopHotkeyRecording();
            SaveHotkeyShortcut(modifiers, key, "Hotkey shortcut recorded");
        }

        private void SaveHotkeyShortcut(string modifiers, string key, string logMessage)
        {
            var normalizedModifiers = HotkeySettings.NormalizeModifiers(modifiers);
            var normalizedKey = HotkeySettings.NormalizeKey(key);
            if (HotkeySettings.IsEmpty(normalizedModifiers, normalizedKey))
            {
                normalizedModifiers = HotkeySettings.DefaultModifiers;
                normalizedKey = HotkeySettings.DefaultKey;
            }

            var oldConfig = GetActivationLogSummary();
            Properties.Settings.Default.HotkeyModifiers = normalizedModifiers;
            Properties.Settings.Default.HotkeyKey = normalizedKey;
            SaveSettings();
            UpdateHotkeyDisplay();
            UpdateActivationUiAvailability();

            var newConfig = GetActivationLogSummary();
            if (!string.Equals(oldConfig, newConfig, StringComparison.Ordinal))
            {
                DebugLog.Write("Activation settings saved: " + newConfig);
            }

            DebugLog.Write(logMessage + ": " + HotkeySettings.FormatDisplay(normalizedModifiers, normalizedKey));
        }

        private void CaptureCurrentModifiers()
        {
            if (Input.Keyboard.IsKeyDown(Input.Key.LeftCtrl) ||
                Input.Keyboard.IsKeyDown(Input.Key.RightCtrl))
            {
                _recordingHotkeyModifiers.Add("Control");
            }

            if (Input.Keyboard.IsKeyDown(Input.Key.LeftAlt))
            {
                _recordingHotkeyModifiers.Add("Alt");
            }

            if (Input.Keyboard.IsKeyDown(Input.Key.LeftShift) ||
                Input.Keyboard.IsKeyDown(Input.Key.RightShift))
            {
                _recordingHotkeyModifiers.Add("Shift");
            }
        }

        private string GetRecordingModifiers()
        {
            var parts = new List<string>();
            if (_recordingHotkeyModifiers.Contains("Control"))
            {
                parts.Add("Control");
            }

            if (_recordingHotkeyModifiers.Contains("Alt"))
            {
                parts.Add("Alt");
            }

            if (_recordingHotkeyModifiers.Contains("Shift"))
            {
                parts.Add("Shift");
            }

            return parts.Count == 0 ? HotkeySettings.DefaultKey : string.Join("+", parts);
        }

        private static Input.Key GetEffectiveKey(Input.KeyEventArgs e)
        {
            if (e.Key == Input.Key.System && e.SystemKey != Input.Key.None)
            {
                return e.SystemKey;
            }

            return e.Key == Input.Key.ImeProcessed && e.ImeProcessedKey != Input.Key.None
                ? e.ImeProcessedKey
                : e.Key;
        }

        private void IgnoreAltGrRecordingKey()
        {
            // Ignore only the AltGr event itself. The synthetic Left-Ctrl that Windows injects
            // with AltGr is removed on its key-up via _suppressNextAltGrControlKeyUp. Do not wipe
            // an in-progress combo the user already recorded.
            _suppressNextAltGrControlKeyUp = true;
            _recordingHotkeyModifiers.Remove("Alt");
            UpdateRecordingHotkeyDisplay();
        }

        private static bool IsAltGrActive(Input.Key key)
        {
            return key == Input.Key.RightAlt || Input.Keyboard.IsKeyDown(Input.Key.RightAlt);
        }

        private static bool IsControlInputKey(Input.Key key)
        {
            return key == Input.Key.LeftCtrl || key == Input.Key.RightCtrl;
        }

        private static string GetModifierFromInputKey(Input.Key key)
        {
            switch (key)
            {
                case Input.Key.LeftCtrl:
                case Input.Key.RightCtrl:
                    return "Control";
                case Input.Key.LeftAlt:
                    return "Alt";
                case Input.Key.LeftShift:
                case Input.Key.RightShift:
                    return "Shift";
                default:
                    return null;
            }
        }

        private static string GetSettingKeyFromInputKey(Input.Key key)
        {
            if (key >= Input.Key.A && key <= Input.Key.Z)
            {
                return key.ToString();
            }

            if (key >= Input.Key.D0 && key <= Input.Key.D9)
            {
                return key.ToString();
            }

            if (key >= Input.Key.F1 && key <= Input.Key.F12)
            {
                return key.ToString();
            }

            return key == Input.Key.Space ? "Space" : null;
        }

        private void CursorSourceComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            Properties.Settings.Default.CursorSourceMode = GetCursorSourceMode();
            SaveSettings();
            SyncHideBuiltInCursorAvailability(saveWhenChanged: true);

            _needsCursorEditorUpdate = true;
            _needsCursorStatusUpdate = true;
            _needsRemoveCollectionButtonUpdate = true;
            _needsCollectionUiAvailabilityUpdate = true;
            _needsPrewarmRestart = true;

            ScheduleDebouncedUpdate();
            UpdateShellSummary();
        }

        private void CollectionComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            Properties.Settings.Default.CursorCollectionName = GetSelectedCollectionName();
            SaveSettings();
            UpdateBundledCollectionSelector();

            _needsCursorEditorUpdate = true;
            _needsCursorStatusUpdate = true;
            _needsRemoveCollectionButtonUpdate = true;
            _needsPrewarmRestart = true;

            ScheduleDebouncedUpdate();
            UpdateShellSummary();
        }

        private void BundledCollectionRadioButton_OnChecked(object sender, RoutedEventArgs e)
        {
            if (_loading || _syncingCollectionSelector)
            {
                return;
            }

            var button = sender as RadioButton;
            var collectionName = button?.Tag as string;
            if (string.IsNullOrWhiteSpace(collectionName))
            {
                return;
            }

            _loading = true;
            try
            {
                SelectCursorSourceMode(CursorCollectionManager.CollectionMode);
                SelectCollection(collectionName);
            }
            finally
            {
                _loading = false;
            }

            Properties.Settings.Default.CursorSourceMode = CursorCollectionManager.CollectionMode;
            Properties.Settings.Default.CursorCollectionName = collectionName;
            SaveSettings();
            SyncHideBuiltInCursorAvailability(saveWhenChanged: true);
            UpdateCursorEditor(loadPreviews: false);
            UpdateCursorStatus();
            UpdateCollectionUiAvailability();
            UpdateShellSummary();
            StartPrewarmSelectedCollection();
        }

        private void ImportCollectionButton_OnClick(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Import cursor folder",
                CheckFileExists = false,
                CheckPathExists = true,
                ValidateNames = false,
                FileName = "Select Folder"
            };
            var initialDirectory = GetExistingDirectory(Properties.Settings.Default.LastImportCollectionFolder);
            if (initialDirectory != null)
            {
                dialog.InitialDirectory = initialDirectory;
            }

            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            var selectedFolder = Directory.Exists(dialog.FileName)
                ? dialog.FileName
                : Path.GetDirectoryName(dialog.FileName);

            try
            {
                var collectionName = CursorCollectionManager.ImportCollectionFolder(selectedFolder);
                RememberFolder(selectedFolder, folder => Properties.Settings.Default.LastImportCollectionFolder = folder);
                Properties.Settings.Default.CursorCollectionName = collectionName;
                SaveSettings();

                _loading = true;
                try
                {
                    LoadCollectionsToControls();
                    SelectCollection(collectionName);
                }
                finally
                {
                    _loading = false;
                }

                UpdateCollectionUiAvailability();
                UpdateRemoveCollectionButton();
                UpdateCursorEditor(loadPreviews: true);
                UpdateCursorStatus();
                StartPrewarmSelectedCollection();

                MessageBox.Show(
                    this,
                    "Imported cursor folder \"" + collectionName + "\".",
                    "Import cursor folder",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex) when (IsExpectedUserFileException(ex))
            {
                ShowOperationError(this, "Import cursor folder", "Import cursor folder", ex);
            }
        }

        private void ImportSettingsButton_OnClick(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "rattlepop settings package (*.zip)|*.zip",
                CheckFileExists = true
            };
            var initialDirectory = GetExistingDirectory(Properties.Settings.Default.LastImportSettingsFolder);
            if (initialDirectory != null)
            {
                dialog.InitialDirectory = initialDirectory;
            }

            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            try
            {
                var result = CursorCollectionManager.ImportSettingsPackage(dialog.FileName, IncludeCollectionsCheckBox.IsChecked == true);
                RememberFolder(GetDialogFolder(dialog.FileName), folder => Properties.Settings.Default.LastImportSettingsFolder = folder);
                SaveSettings();
                LoadSettingsToControls();
                _loading = false;
                StartPrewarmSelectedCollection();

                MessageBox.Show(
                    this,
                    "Imported settings and " + result.ImportedCollectionCount + " collection(s).",
                    "Import settings",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex) when (IsExpectedUserFileException(ex))
            {
                ShowOperationError(this, "Import settings", "Import settings package", ex);
            }
        }

        private void ExportSettingsButton_OnClick(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "rattlepop settings package (*.zip)|*.zip",
                DefaultExt = ".zip",
                FileName = "rattlepop-settings.zip",
                OverwritePrompt = true
            };
            var initialDirectory = GetExistingDirectory(Properties.Settings.Default.LastExportSettingsFolder);
            if (initialDirectory != null)
            {
                dialog.InitialDirectory = initialDirectory;
            }

            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            try
            {
                CursorCollectionManager.ExportSettingsPackage(dialog.FileName, IncludeCollectionsCheckBox.IsChecked == true);
                RememberFolder(GetDialogFolder(dialog.FileName), folder => Properties.Settings.Default.LastExportSettingsFolder = folder);
                SaveSettings();
                MessageBox.Show(this, "Exported settings package.", "Export settings", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) when (IsExpectedUserFileException(ex))
            {
                ShowOperationError(this, "Export settings", "Export settings package", ex);
            }
        }

        private void RemoveCollectionButton_OnClick(object sender, RoutedEventArgs e)
        {
            var collectionName = GetSelectedRemoveCollectionName();
            if (!CursorCollectionManager.CanRemoveCollection(collectionName))
            {
                return;
            }

            var result = MessageBox.Show(
                this,
                "Remove cursor folder \"" + collectionName + "\"?",
                "Remove cursor folder",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            var removedActiveCollection = string.Equals(
                collectionName,
                Properties.Settings.Default.CursorCollectionName,
                StringComparison.OrdinalIgnoreCase);
            try
            {
                CursorCollectionManager.RemoveCollection(collectionName);
            }
            catch (Exception ex) when (IsExpectedUserFileException(ex))
            {
                ShowOperationError(this, "Remove cursor folder", "Remove cursor folder", ex);
                return;
            }

            LoadSettingsToControls();
            _loading = false;
            if (removedActiveCollection)
            {
                StartPrewarmSelectedCollection();
            }
        }

        private void RemoveCollectionComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            UpdateRemoveCollectionButton();
        }

        private void ThemeModeRadioButton_OnChecked(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            var button = sender as RadioButton;
            Properties.Settings.Default.ThemeMode = AppTheme.NormalizeThemeMode(button?.Tag as string);
            SaveSettings();
            CursorRoleListBox.Items.Refresh();
        }

        private void StartMinimizedToTrayCheckBox_OnChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            Properties.Settings.Default.StartMinimizedToTray = StartMinimizedToTrayCheckBox.IsChecked == true;
            SaveSettings();
            UpdateShellSummary();
        }

        private void RunAtWindowsStartupCheckBox_OnChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            (Application.Current as App)?.SetRunOnStartup(RunAtWindowsStartupCheckBox.IsChecked == true);
            UpdateShellSummary();
        }

        private void DebugEnabledCheckBox_OnChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            Properties.Settings.Default.DebugEnabled = DebugEnabledCheckBox.IsChecked == true;
            SaveSettings();
            DebugLog.Write("Debug logging enabled from settings window.");
        }

        private void OpenDebugLogButton_OnClick(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugLog.OpenInNotepad();
            }
            catch (Exception ex) when (IsExpectedUserFileException(ex))
            {
                ShowOperationError(this, "Open debug log", "Open debug log", ex);
            }
        }

        private void OpenDiagnosticsButton_OnClick(object sender, RoutedEventArgs e)
        {
            (Application.Current as App)?.OpenDiagnosticsWindow();
        }

        private void ManageCollectionsButton_OnClick(object sender, RoutedEventArgs e)
        {
            CursorSettingsPanel.Visibility = Visibility.Collapsed;
            CursorPreviewCenterPanel.Visibility = Visibility.Visible;
            UpdateCursorEditor(loadPreviews: true);
            if (CursorRoleListBox.SelectedIndex < 0 && CursorRoleListBox.Items.Count > 0)
            {
                CursorRoleListBox.SelectedIndex = 0;
            }

            MainScrollViewer.ScrollToTop();
        }

        private void BackToCursorSettingsButton_OnClick(object sender, RoutedEventArgs e)
        {
            (Application.Current as App)?.EndCursorRolePreview();
            CursorPreviewCenterPanel.Visibility = Visibility.Collapsed;
            CursorSettingsPanel.Visibility = Visibility.Visible;
            MainScrollViewer.ScrollToTop();
        }

        private void CursorRoleListBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            (Application.Current as App)?.EndCursorRolePreview();
        }

        private void CursorRoleListBox_OnMouseLeave(object sender, Input.MouseEventArgs e)
        {
            (Application.Current as App)?.EndCursorRolePreview();
        }

        private void PreviewCurrentCursorButton_OnMouseDown(object sender, Input.MouseButtonEventArgs e)
        {
            (Application.Current as App)?.BeginCursorRolePreview("arrow");
        }

        private void PreviewCurrentCursorButton_OnMouseUp(object sender, Input.MouseButtonEventArgs e)
        {
            (Application.Current as App)?.EndCursorRolePreview();
        }

        private void PreviewCurrentCursorButton_OnMouseLeave(object sender, Input.MouseEventArgs e)
        {
            (Application.Current as App)?.EndCursorRolePreview();
        }

        private void LicenseStateOnChanged(object sender, EventArgs e)
        {
            if (Dispatcher.CheckAccess())
            {
                UpdateShellSummary();
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(UpdateShellSummary));
            }
        }

        private void UpdateShellSummary()
        {
            if (!IsLoaded && !_loading)
            {
                return;
            }

            var collection = GetCollectionDisplayName(Properties.Settings.Default.CursorCollectionName);
            var triggers = GetEnabledTriggerSummary();
            if (LicensePanelControl.IsActivationCelebrationVisible)
            {
                StatusReadyTextBlock.Text = "License signal confirmed";
                StatusSummaryTextBlock.Text = "Licensed  ·  " + LicenseState.StatusText;
            }
            else
            {
                StatusReadyTextBlock.Text = "Ready";
                StatusSummaryTextBlock.Text = collection + "  ·  " + triggers;
            }
            OverviewCollectionTextBlock.Text = collection;
            OverviewTriggersTextBlock.Text = triggers;
            OverviewLicenseTextBlock.Text = LicenseState.StatusText;
            OverviewStartupTextBlock.Text = RunOnStartup.isRunOnStartup() ? "Enabled" : "Disabled";
            CurrentCollectionNameTextBlock.Text = collection;
        }

        private void LicensePanelControl_OnActivationCelebrationChanged(object sender, EventArgs e)
        {
            UpdateShellSummary();
        }

        private static string GetEnabledTriggerSummary()
        {
            var enabled = new List<string>();
            if (Properties.Settings.Default.ShakeActivationEnabled)
            {
                enabled.Add("Shake");
            }

            if (Properties.Settings.Default.HotkeyActivationEnabled)
            {
                enabled.Add(HotkeySettings.IsDoubleControlMethod(Properties.Settings.Default.HotkeyActivationMethod)
                    ? "Double Ctrl"
                    : "Hotkey");
            }

            return enabled.Count == 0 ? "No triggers" : string.Join(" + ", enabled);
        }

        private void UpdateAboutInformation()
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            AboutDpiTextBlock.Text = dpi.DpiScaleX.ToString("0.##", CultureInfo.InvariantCulture) + "x";
            AboutScreenCountTextBlock.Text = System.Windows.Forms.Screen.AllScreens.Length.ToString(CultureInfo.InvariantCulture);
            AboutCursorSourceTextBlock.Text = Properties.Settings.Default.CursorSourceMode;
            AboutCollectionTextBlock.Text = GetCollectionDisplayName(Properties.Settings.Default.CursorCollectionName);
        }

        private void ChangeRoleButton_OnClick(object sender, RoutedEventArgs e)
        {
            var row = (sender as FrameworkElement)?.DataContext as CursorRoleRow;
            if (row == null || string.IsNullOrWhiteSpace(row.RoleKey))
            {
                return;
            }

            var collectionName = GetSelectedCollectionName();
            var collectionPath = CursorCollectionManager.GetCollectionPath(collectionName);
            var dialog = new OpenFileDialog
            {
                Filter = "PNG files (*.png)|*.png",
                CheckFileExists = true,
                InitialDirectory = Directory.Exists(collectionPath) ? collectionPath : null
            };

            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            try
            {
                var fileName = CursorCollectionManager.CopyFileIntoCollection(collectionName, dialog.FileName);
                var assignments = CursorCollectionManager.LoadAssignments(collectionName);
                assignments[row.RoleKey] = fileName;
                CursorCollectionManager.SaveAssignments(collectionName, assignments);
            }
            catch (Exception ex) when (IsExpectedUserFileException(ex))
            {
                ShowOperationError(this, "Change cursor file", "Change cursor file", ex);
                return;
            }

            UpdateCursorEditor(loadPreviews: false);
            UpdateCursorStatus();
            StartPrewarmSelectedCollection();
        }

        private void ClearRoleButton_OnClick(object sender, RoutedEventArgs e)
        {
            var row = (sender as FrameworkElement)?.DataContext as CursorRoleRow;
            if (row == null || string.IsNullOrWhiteSpace(row.RoleKey))
            {
                return;
            }

            var collectionName = GetSelectedCollectionName();
            try
            {
                var assignments = CursorCollectionManager.LoadAssignments(collectionName);
                assignments.Remove(row.RoleKey);
                CursorCollectionManager.SaveAssignments(collectionName, assignments);
            }
            catch (Exception ex) when (IsExpectedUserFileException(ex))
            {
                ShowOperationError(this, "Clear cursor file", "Clear cursor file assignment", ex);
                return;
            }

            UpdateCursorEditor(loadPreviews: false);
            UpdateCursorStatus();
            StartPrewarmSelectedCollection();
        }

        private void AdjustRoleButton_OnClick(object sender, RoutedEventArgs e)
        {
            var row = (sender as FrameworkElement)?.DataContext as CursorRoleRow;
            if (row == null || string.IsNullOrWhiteSpace(row.RoleKey) || string.IsNullOrWhiteSpace(row.FilePath))
            {
                return;
            }

            var dialog = new CursorRoleAdjustWindow(GetSelectedCollectionName(), row.RoleKey, row.FilePath)
            {
                Owner = this
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            UpdateCursorEditor(loadPreviews: false);
            UpdateCursorStatus();
            StartPrewarmSelectedCollection();
        }

        private void SizeSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;

            Properties.Settings.Default.CursorSize = e.NewValue;
            ScheduleSettingsSave();
        }

        private void AnimationLengthSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;

            var animationLength = CursorAnimationSettings.NormalizeLength((int)e.NewValue);
            Properties.Settings.Default.CursorAnimationLength = animationLength;
            ScheduleSettingsSave();
            if (DebugLog.IsEnabled)
            {
                DebugLog.Write(
                    "Cursor animation length changed: configuredMs=" +
                    (int)e.NewValue +
                    ", effectiveMs=" +
                    animationLength);
            }
        }

        private void VisibleDurationSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;

            Properties.Settings.Default.CursorVisibleDuration = (int)e.NewValue;
            ScheduleSettingsSave();
        }

        private void HideBuiltInCursorCheckBox_OnChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            SyncHideBuiltInCursorAvailability(saveWhenChanged: false);
            if (!IsSystemMode())
            {
                Properties.Settings.Default.HideBuiltInCursor = HideBuiltInCursorCheckBox.IsChecked == true;
            }

            SaveSettings();
        }

        private void ActivationSourceCheckBox_OnChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            SaveActivationSettings(sender);
        }

        private void HotkeyActivationModeComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            SaveActivationSettings();
        }

        internal void SelectLicenseTab()
        {
            SelectSection(SettingsSection.License);
            LicensePanelControl.FocusLicenseKey();
        }

        private void HotkeyActivationMethodComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            if (_recordingHotkey)
            {
                StopHotkeyRecording();
            }

            SaveActivationSettings();
        }

        private void HotkeyDoubleControlRequireWindowsKeyCheckBox_OnChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            SaveActivationSettings();
        }

        private void ShakeTrackingIntervalSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;

            Properties.Settings.Default.ShakeTrackingInterval = (int)e.NewValue;
            ScheduleSettingsSave();
        }

        private void ShakeMinimumSpeedSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;

            Properties.Settings.Default.ShakeMinimumSpeed = Math.Round(e.NewValue, 1);
            ScheduleSettingsSave();
        }

        private void ShakeMinimumTurnsSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;

            Properties.Settings.Default.ShakeMinimumTurns = (int)e.NewValue;
            ScheduleSettingsSave();
        }

        private void ResetDefaultsButton_OnClick(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                this,
                "Reset all rattlepop settings to defaults?",
                "Reset defaults",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            Properties.Settings.Default.Reset();
            Properties.Settings.Default.Tuned3001DefaultsApplied = true;
            CursorCollectionManager.InitializeDefaults();
            SaveSettings();
            AppTheme.ApplySavedTheme();
            LoadSettingsToControls();
            _loading = false;
            UpdateShellSummary();
            StartPrewarmSelectedCollection();
        }

        private void ResetCursorSettingsButton_OnClick(object sender, RoutedEventArgs e)
        {
            ResetSettingsToDefaults(CursorSettingNames);
            ReloadControlsAfterReset();
        }

        private void ResetShakeSettingsButton_OnClick(object sender, RoutedEventArgs e)
        {
            ResetSettingsToDefaults(ShakeSettingNames);
            ReloadControlsAfterReset();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            FlushPendingSettingsSave();
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            _closed = true;
            _debounceTimer.Stop();
            if (_recordingHotkey)
            {
                StopHotkeyRecording();
            }

            (Application.Current as App)?.EndCursorRolePreview();
            if (_licenseStateSubscribed)
            {
                LicenseState.Changed -= LicenseStateOnChanged;
                _licenseStateSubscribed = false;
            }
        }

        private void CursorRolePreview_OnMouseEnter(object sender, Input.MouseEventArgs e)
        {
            TryBeginCursorRolePreview((sender as FrameworkElement)?.DataContext as CursorRoleRow);
        }

        private void CursorRolePreview_OnMouseLeftButtonDown(object sender, Input.MouseButtonEventArgs e)
        {
            TryBeginCursorRolePreview((sender as FrameworkElement)?.DataContext as CursorRoleRow);
            e.Handled = true;
        }

        private void CursorRolePreview_OnMouseLeave(object sender, Input.MouseEventArgs e)
        {
            (Application.Current as App)?.EndCursorRolePreview();
        }

        private static void TryBeginCursorRolePreview(CursorRoleRow row)
        {
            if (row == null || !row.CanPreview || string.IsNullOrWhiteSpace(row.RoleKey))
            {
                return;
            }

            (Application.Current as App)?.BeginCursorRolePreview(row.RoleKey);
        }

        private void UpdateCursorEditor(bool loadPreviews)
        {
            (Application.Current as App)?.EndCursorRolePreview();

            if (!IsCollectionMode())
            {
                CursorRoleListBox.ItemsSource = null;
                CurrentSelectionImage.Source = null;
                return;
            }

            var collectionName = GetSelectedCollectionName();
            var collectionPath = CursorCollectionManager.GetCollectionPath(collectionName);
            var assignments = CursorCollectionManager.LoadAssignments(collectionName);
            var rows = new List<CursorRoleRow>();

            var roleNumber = 0;
            foreach (var role in CursorCollectionManager.Roles)
            {
                roleNumber++;
                string assignedFile;
                assignments.TryGetValue(role.Key, out assignedFile);

                var filePath = string.IsNullOrWhiteSpace(assignedFile)
                    ? null
                    : Path.Combine(collectionPath, Path.GetFileName(assignedFile));
                var exists = !string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath);

                rows.Add(new CursorRoleRow
                {
                    RoleKey = role.Key,
                    Role = role.DisplayName,
                    ContactSheetLabel = roleNumber.ToString(CultureInfo.InvariantCulture) + ". " + role.DisplayName,
                    FilePath = exists ? filePath : null,
                    AssignedFile = string.IsNullOrWhiteSpace(assignedFile) ? "" : Path.GetFileName(assignedFile),
                    Status = GetRoleStatus(assignedFile, exists),
                    ZoomPreview = loadPreviews && exists ? CursorVisualCache.GetPreview(collectionName, role.Key, filePath) : null,
                    RoleCursor = GetRoleCursor(role.Key),
                    CanAdjust = exists,
                    CanPreview = exists
                });
            }

            var selectedRoleKey = (CursorRoleListBox.SelectedItem as CursorRoleRow)?.RoleKey;
            CursorRoleListBox.ItemsSource = rows;
            CursorRoleListBox.SelectedItem = rows.FirstOrDefault(row =>
                string.Equals(row.RoleKey, selectedRoleKey, StringComparison.OrdinalIgnoreCase)) ?? rows.FirstOrDefault();

            var arrow = rows.FirstOrDefault(row => string.Equals(row.RoleKey, "arrow", StringComparison.OrdinalIgnoreCase));
            CurrentSelectionImage.Source = arrow?.ZoomPreview;
            CurrentCollectionNameTextBlock.Text = GetCollectionDisplayName(collectionName);
        }

        private void StartPrewarmSelectedCollection()
        {
            CancelPrewarm();

            if (!IsCollectionMode())
            {
                HideCursorRenderStatus();
                return;
            }

            var collectionName = GetSelectedCollectionName();
            if (string.IsNullOrWhiteSpace(collectionName))
            {
                return;
            }

            var source = new CancellationTokenSource();
            _prewarmCancellation = source;
            DebugLog.Write("Settings prewarm started: " + collectionName);

            CursorRenderProgressBar.Visibility = Visibility.Visible;
            CursorRenderProgressBar.IsIndeterminate = true;
            CursorRenderProgressBar.Value = 0;
            CursorRenderStatusTextBlock.Visibility = Visibility.Visible;
            CursorRenderStatusTextBlock.Text = "Rendering cursors 0/0";

            var progress = new Progress<CursorPrewarmProgress>(item =>
            {
                if (_closed || source.IsCancellationRequested)
                {
                    return;
                }

                CursorRenderProgressBar.IsIndeterminate = item.Total <= 0;
                CursorRenderProgressBar.Maximum = Math.Max(1, item.Total);
                CursorRenderProgressBar.Value = Math.Min(item.Completed, Math.Max(1, item.Total));
                CursorRenderStatusTextBlock.Text = "Rendering cursors " + item.Completed + "/" + item.Total;
            });

            CursorRenderPrewarmer.PrewarmCollectionAsync(collectionName, progress, source.Token)
                .ContinueWith(task =>
                {
                    if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                    {
                        source.Dispose();
                        return;
                    }

                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        var isCurrent = ReferenceEquals(_prewarmCancellation, source);
                        source.Dispose();

                        if (!isCurrent)
                        {
                            return;
                        }

                        _prewarmCancellation = null;
                        if (_closed)
                        {
                            return;
                        }

                        CursorRenderProgressBar.Visibility = Visibility.Collapsed;

                        if (task.IsCanceled)
                        {
                            DebugLog.Write("Settings prewarm canceled: " + collectionName);
                            CursorRenderStatusTextBlock.Visibility = Visibility.Collapsed;
                            CursorRenderStatusTextBlock.Text = "";
                            return;
                        }

                        if (task.IsFaulted)
                        {
                            DebugLog.WriteException("Settings prewarm failed: " + collectionName, task.Exception?.GetBaseException());
                            var ignored = task.Exception;
                            CursorRenderStatusTextBlock.Visibility = Visibility.Visible;
                            CursorRenderStatusTextBlock.Text = "Cursor render failed.";
                            return;
                        }

                        DebugLog.Write("Settings prewarm completed: " + collectionName);
                        CursorRenderStatusTextBlock.Visibility = Visibility.Collapsed;
                        CursorRenderStatusTextBlock.Text = "";
                        UpdateCursorEditor(loadPreviews: CursorPreviewCenterPanel.Visibility == Visibility.Visible);
                        UpdateCursorStatus();
                    }));
                }, TaskScheduler.Default);
        }

        private void CancelPrewarm()
        {
            var source = _prewarmCancellation;
            if (source == null)
            {
                return;
            }

            _prewarmCancellation = null;
            source.Cancel();
        }

        private void UpdateRemoveCollectionButton()
        {
            RemoveCollectionButton.IsEnabled = IsCollectionMode() && CursorCollectionManager.CanRemoveCollection(GetSelectedRemoveCollectionName());
        }

        private bool IsCollectionMode()
        {
            return string.Equals(GetCursorSourceMode(), CursorCollectionManager.CollectionMode, StringComparison.OrdinalIgnoreCase);
        }

        private bool IsSystemMode()
        {
            return string.Equals(GetCursorSourceMode(), CursorCollectionManager.SystemMode, StringComparison.OrdinalIgnoreCase);
        }

        private void SyncHideBuiltInCursorAvailability(bool saveWhenChanged)
        {
            if (!IsSystemMode())
            {
                HideBuiltInCursorCheckBox.IsEnabled = true;
                return;
            }

            HideBuiltInCursorCheckBox.IsEnabled = false;
            HideBuiltInCursorCheckBox.IsChecked = false;

            if (!Properties.Settings.Default.HideBuiltInCursor)
            {
                return;
            }

            Properties.Settings.Default.HideBuiltInCursor = false;
            if (saveWhenChanged)
            {
                SaveSettings();
            }
        }

        private void UpdateCollectionUiAvailability()
        {
            var collectionMode = IsCollectionMode();

            CollectionLabel.IsEnabled = collectionMode;
            CollectionComboBox.IsEnabled = collectionMode;
            ImportCollectionButton.IsEnabled = collectionMode;
            // Always enable import/export settings buttons, but we might want to adjust their tooltip or meaning
            ImportSettingsButton.IsEnabled = true;
            ExportSettingsButton.IsEnabled = true;
            RemoveCollectionComboBox.IsEnabled = collectionMode;
            CursorRenderPanel.Visibility = collectionMode ? Visibility.Visible : Visibility.Collapsed;
            CursorRoleListBox.Visibility = collectionMode ? Visibility.Visible : Visibility.Collapsed;
            // Always enable the checkbox, but maybe adjust its text/tooltip based on mode?
            IncludeCollectionsCheckBox.IsEnabled = true;

            if (!collectionMode)
            {
                CancelPrewarm();
                HideCursorRenderStatus();
                CursorRoleListBox.ItemsSource = null;
            }

            UpdateRemoveCollectionButton();
        }

        private void HideCursorRenderStatus()
        {
            CursorRenderProgressBar.Visibility = Visibility.Collapsed;
            CursorRenderStatusTextBlock.Visibility = Visibility.Collapsed;
            CursorRenderStatusTextBlock.Text = "";
        }

        private void UpdateCursorStatus()
        {
            var mode = GetCursorSourceMode();
            if (string.Equals(mode, CursorCollectionManager.SystemMode, StringComparison.OrdinalIgnoreCase))
            {
                var info = CursorVisualLoader.LoadSystemCursor();
                CursorStatusTextBlock.Text = info.HasBitmap
                    ? "Using active Windows cursor."
                    : "System cursor unavailable. Using selected collection fallback.";
                return;
            }

            var collectionName = GetSelectedCollectionName();
            var assignments = CursorCollectionManager.LoadAssignments(collectionName);
            var validCount = CursorCollectionManager.Roles.Count(role =>
            {
                string assignedFile;
                if (!assignments.TryGetValue(role.Key, out assignedFile) || string.IsNullOrWhiteSpace(assignedFile))
                {
                    return false;
                }

                return File.Exists(Path.Combine(CursorCollectionManager.GetCollectionPath(collectionName), Path.GetFileName(assignedFile)));
            });

            CursorStatusTextBlock.Text = "Using collection: " + GetCollectionDisplayName(collectionName) + " (" + validCount + "/" + CursorCollectionManager.Roles.Length + " roles assigned).";
        }

        private static string GetCollectionDisplayName(string collectionName)
        {
            return string.Equals(collectionName, "Adwaita", StringComparison.OrdinalIgnoreCase)
                ? "Classic Adwaita"
                : collectionName;
        }

        private static string GetRoleStatus(string assignedFile, bool exists)
        {
            if (string.IsNullOrWhiteSpace(assignedFile))
            {
                return "Unassigned";
            }

            return exists ? "Valid" : "Missing";
        }

        private static Input.Cursor GetRoleCursor(string roleKey)
        {
            switch (roleKey)
            {
                case "arrow":
                    return Input.Cursors.Arrow;
                case "ibeam":
                    return Input.Cursors.IBeam;
                case "wait":
                    return Input.Cursors.Wait;
                case "appstarting":
                    return Input.Cursors.AppStarting;
                case "crosshair":
                    return Input.Cursors.Cross;
                case "uparrow":
                    return Input.Cursors.UpArrow;
                case "sizens":
                    return Input.Cursors.SizeNS;
                case "sizewe":
                    return Input.Cursors.SizeWE;
                case "sizenwse":
                    return Input.Cursors.SizeNWSE;
                case "sizenesw":
                    return Input.Cursors.SizeNESW;
                case "sizeall":
                    return Input.Cursors.SizeAll;
                case "no":
                    return Input.Cursors.No;
                case "hand":
                    return Input.Cursors.Hand;
                case "help":
                    return Input.Cursors.Help;
                default:
                    return Input.Cursors.Arrow;
            }
        }

        private void ReloadControlsAfterReset()
        {
            LoadSettingsToControls();
            _loading = false;
            StartPrewarmSelectedCollection();
        }

        private void ResetSettingsToDefaults(IEnumerable<string> settingNames)
        {
            foreach (var settingName in settingNames)
            {
                Properties.Settings.Default[settingName] = GetSettingDefaultValue(settingName);
            }

            SaveSettings();
        }

        private static object GetSettingDefaultValue(string settingName)
        {
            var property = Properties.Settings.Default.Properties[settingName];
            if (property == null)
            {
                throw new InvalidOperationException("Unknown setting: " + settingName);
            }

            if (property.PropertyType == typeof(string))
            {
                return property.DefaultValue as string ?? string.Empty;
            }

            return Convert.ChangeType(property.DefaultValue, property.PropertyType, CultureInfo.InvariantCulture);
        }

        private static Brush GetThemeBrush(string resourceKey)
        {
            var brush = Application.Current?.Resources[resourceKey] as Brush;
            return brush ?? Brushes.Black;
        }

        private static string GetExistingDirectory(string folder)
        {
            return !string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder)
                ? folder
                : null;
        }

        private static string GetDialogFolder(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            return Directory.Exists(fileName) ? fileName : Path.GetDirectoryName(fileName);
        }

        private static void RememberFolder(string folder, Action<string> assignFolder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                return;
            }

            assignFolder(folder);
        }

        private static bool IsExpectedUserFileException(Exception ex)
        {
            return ex is IOException ||
                   ex is UnauthorizedAccessException ||
                   ex is InvalidDataException ||
                   ex is InvalidOperationException ||
                   ex is System.Xml.XmlException ||
                   ex is ArgumentException ||
                   ex is NotSupportedException ||
                   ex is System.ComponentModel.Win32Exception ||
                   ex is System.Security.SecurityException;
        }

        internal static void ShowOperationError(Window owner, string title, string action, Exception ex)
        {
            DebugLog.WriteException(title + " failed", ex);
            MessageBox.Show(
                owner,
                GetFriendlyOperationErrorMessage(action, ex),
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        private static string GetFriendlyOperationErrorMessage(string action, Exception ex)
        {
            if (ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                return action + " failed. Permission denied. Try running as administrator or choose a different folder.";
            }

            if (ex is DirectoryNotFoundException)
            {
                return action + " failed. Folder not found. It may have been moved or deleted.";
            }

            if (ex is FileNotFoundException)
            {
                return action + " failed. File not found. It may have been moved or deleted.";
            }

            if (ex is PathTooLongException)
            {
                return action + " failed. Path is too long. Choose a shorter folder path.";
            }

            if (ex is InvalidDataException || ex is System.Xml.XmlException)
            {
                return action + " failed. ZIP package is invalid or corrupted. Export it again or choose a different file.";
            }

            if (ex is IOException)
            {
                return action + " failed. File is busy or storage failed. Close other apps using it and try again.";
            }

            if (ex is InvalidOperationException)
            {
                return action + " failed. Selected file or folder is not valid for this operation.";
            }

            if (ex is ArgumentException || ex is NotSupportedException)
            {
                return action + " failed. Path is not valid. Choose a different file or folder.";
            }

            if (ex is System.ComponentModel.Win32Exception)
            {
                return action + " failed. Windows could not open the requested app.";
            }

            return action + " failed.";
        }

        private void SaveSettings()
        {
            try
            {
                Properties.Settings.Default.Save();
                _needsSettingsSave = false;
                _settingsSaveErrorShown = false;
            }
            catch (Exception ex) when (
                ex is System.Configuration.ConfigurationErrorsException ||
                ex is IOException ||
                ex is UnauthorizedAccessException)
            {
                DebugLog.WriteException("Settings save failed", ex);
                if (_settingsSaveErrorShown)
                {
                    return;
                }

                _settingsSaveErrorShown = true;
                MessageBox.Show(
                    this,
                    "rattlepop could not save settings. Changes will remain active for this session, but may be lost when the app exits.",
                    "Settings not saved",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private void ScheduleSettingsSave()
        {
            _needsSettingsSave = true;
            ScheduleDebouncedUpdate();
        }

        private void FlushPendingSettingsSave()
        {
            if (!_needsSettingsSave)
            {
                return;
            }

            SaveSettings();
        }

        private void ScheduleDebouncedUpdate()
        {
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }

        private void DebounceTimer_Tick(object sender, EventArgs e)
        {
            _debounceTimer.Stop();

            if (_loading) return;

            if (_needsCursorEditorUpdate)
            {
                _needsCursorEditorUpdate = false;
                UpdateCursorEditor(loadPreviews: false);
            }

            if (_needsCursorStatusUpdate)
            {
                _needsCursorStatusUpdate = false;
                UpdateCursorStatus();
            }

            if (_needsRemoveCollectionButtonUpdate)
            {
                _needsRemoveCollectionButtonUpdate = false;
                UpdateRemoveCollectionButton();
            }

            if (_needsCollectionUiAvailabilityUpdate)
            {
                _needsCollectionUiAvailabilityUpdate = false;
                UpdateCollectionUiAvailability();
            }

            if (_needsPrewarmRestart)
            {
                _needsPrewarmRestart = false;
                StartPrewarmSelectedCollection();
            }

            FlushPendingSettingsSave();
        }

        private sealed class CursorRoleRow
        {
            public string RoleKey { get; set; }

            public string Role { get; set; }

            public string ContactSheetLabel { get; set; }

            public string FilePath { get; set; }

            public string AssignedFile { get; set; }

            public string Status { get; set; }

            public Brush StatusForeground
            {
                get
                {
                    if (string.Equals(Status, "Valid", StringComparison.OrdinalIgnoreCase))
                    {
                        return GetThemeBrush("Theme.SuccessBrush");
                    }

                    if (string.Equals(Status, "Missing", StringComparison.OrdinalIgnoreCase))
                    {
                        return GetThemeBrush("Theme.AccentRedBrush");
                    }

                    return GetThemeBrush("Theme.SecondaryForegroundBrush");
                }
            }

            public BitmapSource ZoomPreview { get; set; }

            public Input.Cursor RoleCursor { get; set; }

            public bool CanEditRole => !string.IsNullOrWhiteSpace(RoleKey);

            public bool CanAdjust { get; set; }

            public bool CanPreview { get; set; }

            public bool CanClear => CanEditRole && !string.IsNullOrWhiteSpace(AssignedFile);
        }
    }
}
