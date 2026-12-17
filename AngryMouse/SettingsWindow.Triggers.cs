using AngryMouse.Util;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Input = System.Windows.Input;

namespace AngryMouse
{
    public partial class SettingsWindow
    {
        private readonly HashSet<string> _recordingHotkeyModifiers =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _recordingHotkey;
        private bool _recordingLaserHotkey;
        private bool _suppressNextAltGrControlKeyUp;
        private string _recordingHotkeyKey = HotkeySettings.DefaultKey;
        private Input.Key _recordingPhysicalKey = Input.Key.None;
        private bool _syncingLaserPointerState;
        private bool _laserPointerStateSubscribed;

        private static readonly string[] TriggerSettingNames =
        {
            "ShakeActivationEnabled",
            "HotkeyActivationEnabled",
            "HotkeyActivationMode",
            "HotkeyActivationMethod",
            "HotkeyDoubleControlRequireWindowsKey",
            "HotkeyModifiers",
            "HotkeyKey",
            "LaserHotkeyModifiers",
            "LaserHotkeyKey",
            "LaserHotkeyActivationMode",
            "LaserTrailDurationMilliseconds",
            "ShakeTrackingInterval",
            "ShakeMinimumSpeed",
            "ShakeMinimumTurns"
        };

        private bool IsRecordingHotkey => _recordingHotkey || _recordingLaserHotkey;

        private TextBox ActiveHotkeyTextBox =>
            _recordingLaserHotkey ? LaserHotkeyDisplayTextBox : HotkeyDisplayTextBox;

        private Button ActiveHotkeyRecordButton =>
            _recordingLaserHotkey ? LaserHotkeyRecordButton : HotkeyRecordButton;

        private void SubscribeLaserPointerState()
        {
            if (_laserPointerStateSubscribed)
            {
                return;
            }

            var app = Application.Current as App;
            if (app == null)
            {
                return;
            }

            app.LaserPointerActiveChanged += AppOnLaserPointerActiveChanged;
            _laserPointerStateSubscribed = true;
            SyncLaserPointerState();
        }

        private void UnsubscribeLaserPointerState()
        {
            if (!_laserPointerStateSubscribed)
            {
                return;
            }

            var app = Application.Current as App;
            if (app != null)
            {
                app.LaserPointerActiveChanged -= AppOnLaserPointerActiveChanged;
            }

            _laserPointerStateSubscribed = false;
        }

        private void AppOnLaserPointerActiveChanged(object sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(SyncLaserPointerState));
                return;
            }

            SyncLaserPointerState();
        }

        private void SyncLaserPointerState()
        {
            _syncingLaserPointerState = true;
            LaserPointerActiveCheckBox.IsChecked = (Application.Current as App)?.IsLaserPointerActive == true;
            _syncingLaserPointerState = false;
            UpdateShellSummary();
        }

        private void NormalizeLaserHotkeySettingValues()
        {
            Properties.Settings.Default.LaserHotkeyModifiers =
                HotkeySettings.NormalizeModifiers(Properties.Settings.Default.LaserHotkeyModifiers);
            Properties.Settings.Default.LaserHotkeyKey =
                HotkeySettings.NormalizeKey(Properties.Settings.Default.LaserHotkeyKey);
            Properties.Settings.Default.LaserHotkeyActivationMode =
                HotkeySettings.NormalizeActivationMode(Properties.Settings.Default.LaserHotkeyActivationMode);
            if (string.Equals(Properties.Settings.Default.LaserHotkeyKey, "Escape", StringComparison.OrdinalIgnoreCase))
            {
                Properties.Settings.Default.LaserHotkeyModifiers = HotkeySettings.DefaultKey;
                Properties.Settings.Default.LaserHotkeyKey = HotkeySettings.DefaultKey;
            }
        }

        private void NormalizeLaserTrailDurationSetting()
        {
            Properties.Settings.Default.LaserTrailDurationMilliseconds =
                LaserTrailState.NormalizeTrailDurationMilliseconds(
                    Properties.Settings.Default.LaserTrailDurationMilliseconds);
        }

        private void UpdateLaserTrailDurationValueLabel()
        {
            if (LaserTrailDurationValueLabel == null)
            {
                return;
            }

            LaserTrailDurationValueLabel.Text =
                (Properties.Settings.Default.LaserTrailDurationMilliseconds / 1000.0)
                .ToString("0.00", CultureInfo.InvariantCulture) + " s";
        }

        private void UpdateLaserHotkeyDisplay()
        {
            if (_recordingLaserHotkey)
            {
                return;
            }

            var modifiers = Properties.Settings.Default.LaserHotkeyModifiers;
            var key = Properties.Settings.Default.LaserHotkeyKey;
            LaserHotkeyDisplayTextBox.Text = HotkeySettings.IsEmpty(modifiers, key)
                ? "Not assigned"
                : HotkeySettings.FormatDisplay(modifiers, key);
            LaserHotkeyRecordButton.Content = "_Record";
        }

        private void LaserPointerActiveCheckBox_OnChanged(object sender, RoutedEventArgs e)
        {
            if (_loading || _syncingLaserPointerState)
            {
                return;
            }

            (Application.Current as App)?.SetLaserPointerActive(LaserPointerActiveCheckBox.IsChecked == true);
            SyncLaserPointerState();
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

        private void LaserHotkeyActivationModeComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            Properties.Settings.Default.LaserHotkeyActivationMode = HotkeySettings.NormalizeActivationMode(
                GetSelectedComboBoxTag(LaserHotkeyActivationModeComboBox, HotkeySettings.ToggleMode));
            ScheduleSettingsSave();
        }

        private void HotkeyActivationMethodComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            if (IsRecordingHotkey)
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

        private void LaserTrailDurationSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            UpdateLaserTrailDurationValueLabel();
            if (_loading)
            {
                return;
            }

            var normalized = LaserTrailState.NormalizeTrailDurationMilliseconds((int)Math.Round(e.NewValue));
            if (Math.Abs(e.NewValue - normalized) > 0.01)
            {
                LaserTrailDurationSlider.Value = normalized;
                return;
            }

            Properties.Settings.Default.LaserTrailDurationMilliseconds = normalized;
            UpdateLaserTrailDurationValueLabel();
            ScheduleSettingsSave();
        }

        private void HotkeyRecordButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            StartHotkeyRecording(false);
        }

        private void HotkeyResetButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            if (IsRecordingHotkey)
            {
                StopHotkeyRecording();
            }

            SaveHotkeyShortcut(HotkeySettings.DefaultModifiers, HotkeySettings.DefaultKey, "Hotkey shortcut reset");
        }

        private void LaserHotkeyRecordButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            StartHotkeyRecording(true);
        }

        private void LaserHotkeyClearButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            if (IsRecordingHotkey)
            {
                StopHotkeyRecording();
            }

            SaveLaserHotkeyShortcut(HotkeySettings.DefaultKey, HotkeySettings.DefaultKey, "Laser shortcut cleared");
        }

        private void StartHotkeyRecording(bool laser)
        {
            if (IsRecordingHotkey)
            {
                StopHotkeyRecording();
            }

            _recordingLaserHotkey = laser;
            _recordingHotkey = !laser;
            _suppressNextAltGrControlKeyUp = false;
            _recordingHotkeyModifiers.Clear();
            _recordingHotkeyKey = HotkeySettings.DefaultKey;
            ActiveHotkeyTextBox.Text = "Press shortcut...";
            ActiveHotkeyRecordButton.Content = "Recording";
            ActiveHotkeyTextBox.Focus();
            Input.Keyboard.Focus(ActiveHotkeyTextBox);

            (Application.Current as App)?.SetHotkeyRecording(true);
        }

        private void StopHotkeyRecording()
        {
            var wasRecording = IsRecordingHotkey;
            _recordingHotkey = false;
            _recordingLaserHotkey = false;
            _suppressNextAltGrControlKeyUp = false;
            _recordingHotkeyModifiers.Clear();
            _recordingHotkeyKey = HotkeySettings.DefaultKey;
            _recordingPhysicalKey = Input.Key.None;
            HotkeyRecordButton.Content = "_Record";
            LaserHotkeyRecordButton.Content = "_Record";

            if (wasRecording)
            {
                (Application.Current as App)?.SetHotkeyRecording(false);
            }
        }

        private void CancelHotkeyRecording()
        {
            StopHotkeyRecording();
            UpdateHotkeyDisplay();
            UpdateLaserHotkeyDisplay();
            DebugLog.Write("Hotkey shortcut recording canceled.");
        }

        private void HotkeyDisplayTextBox_OnLostKeyboardFocus(object sender, Input.KeyboardFocusChangedEventArgs e)
        {
            if (IsRecordingHotkey)
            {
                CancelHotkeyRecording();
            }
        }

        private void LaserHotkeyDisplayTextBox_OnLostKeyboardFocus(object sender, Input.KeyboardFocusChangedEventArgs e)
        {
            HotkeyDisplayTextBox_OnLostKeyboardFocus(sender, e);
        }

        private void HotkeyDisplayTextBox_OnPreviewKeyDown(object sender, Input.KeyEventArgs e)
        {
            if (!IsRecordingHotkey)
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
                var laser = _recordingLaserHotkey;
                StopHotkeyRecording();
                if (laser)
                {
                    SaveLaserHotkeyShortcut(HotkeySettings.DefaultKey, HotkeySettings.DefaultKey, "Laser shortcut cleared");
                }
                else
                {
                    SaveHotkeyShortcut(HotkeySettings.DefaultModifiers, HotkeySettings.DefaultKey, "Hotkey shortcut reset");
                }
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
                _recordingHotkeyKey = settingKey;
                _recordingPhysicalKey = key;
                UpdateRecordingHotkeyDisplay();
                return;
            }

            ActiveHotkeyTextBox.Text = "Unsupported key. Use letters, digits, F1-F12 or Space.";
        }

        private void LaserHotkeyDisplayTextBox_OnPreviewKeyDown(object sender, Input.KeyEventArgs e)
        {
            HotkeyDisplayTextBox_OnPreviewKeyDown(sender, e);
        }

        private void HotkeyDisplayTextBox_OnPreviewKeyUp(object sender, Input.KeyEventArgs e)
        {
            if (!IsRecordingHotkey)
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

            if (HasRecordedHotkey() && AreAllRecordingKeysReleased())
            {
                FinalizeHotkeyRecording();
            }
        }

        private void LaserHotkeyDisplayTextBox_OnPreviewKeyUp(object sender, Input.KeyEventArgs e)
        {
            HotkeyDisplayTextBox_OnPreviewKeyUp(sender, e);
        }

        private bool AreAllRecordingKeysReleased()
        {
            return (_recordingPhysicalKey == Input.Key.None || !Input.Keyboard.IsKeyDown(_recordingPhysicalKey)) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.LeftCtrl) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.RightCtrl) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.LeftAlt) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.RightAlt) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.LeftShift) &&
                   !Input.Keyboard.IsKeyDown(Input.Key.RightShift);
        }

        private void UpdateRecordingHotkeyDisplay()
        {
            ActiveHotkeyTextBox.Text = HasRecordedHotkey()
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
            var laser = _recordingLaserHotkey;
            var modifiers = GetRecordingModifiers();
            var key = _recordingHotkeyKey;
            StopHotkeyRecording();
            if (laser)
            {
                SaveLaserHotkeyShortcut(modifiers, key, "Laser shortcut recorded");
            }
            else
            {
                SaveHotkeyShortcut(modifiers, key, "Hotkey shortcut recorded");
            }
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

        private void SaveLaserHotkeyShortcut(string modifiers, string key, string logMessage)
        {
            var normalizedModifiers = HotkeySettings.NormalizeModifiers(modifiers);
            var normalizedKey = HotkeySettings.NormalizeKey(key);
            Properties.Settings.Default.LaserHotkeyModifiers = normalizedModifiers;
            Properties.Settings.Default.LaserHotkeyKey = normalizedKey;
            SaveSettings();
            UpdateLaserHotkeyDisplay();

            DebugLog.Write(
                logMessage + ": " +
                (HotkeySettings.IsEmpty(normalizedModifiers, normalizedKey)
                    ? "Not assigned"
                    : HotkeySettings.FormatDisplay(normalizedModifiers, normalizedKey)));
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

        private void ResetShakeSettingsButton_OnClick(object sender, RoutedEventArgs e)
        {
            (Application.Current as App)?.SetLaserPointerActive(false);
            ResetSettingsToDefaults(TriggerSettingNames);
            ReloadControlsAfterReset();
        }
    }
}
