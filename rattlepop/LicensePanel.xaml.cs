using rattlepop.Licensing;
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Animation;

namespace rattlepop
{
    public partial class LicensePanel
    {
        private bool _licenseOperationActive;
        private bool _subscribed;
        private bool _activationCelebrationVisible;

        internal event EventHandler ActivationCelebrationChanged;

        internal bool IsActivationCelebrationVisible => _activationCelebrationVisible;

        public LicensePanel()
        {
            InitializeComponent();
        }

        internal void FocusLicenseKey()
        {
            UpdateLicenseUi();
            if (LicenseKeyTextBox.IsEnabled)
            {
                LicenseKeyTextBox.Focus();
            }
        }

        private void LicensePanel_OnLoaded(object sender, RoutedEventArgs e)
        {
            if (!_subscribed)
            {
                LicenseState.Changed += LicenseStateOnChanged;
                _subscribed = true;
            }

            UpdateLicenseUi();
        }

        private void LicensePanel_OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (_subscribed)
            {
                LicenseState.Changed -= LicenseStateOnChanged;
                _subscribed = false;
            }
        }

        private async void ActivateLicenseButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_licenseOperationActive)
            {
                return;
            }

            _licenseOperationActive = true;
            UpdateLicenseUi();
            try
            {
                var result = await LicenseState.ActivateAsync(LicenseKeyTextBox.Text);
                if (result != null && result.IsSuccess && LicenseState.IsLicensed)
                {
                    LicenseKeyTextBox.Clear();
                    ShowActivationCelebration();
                }
            }
            finally
            {
                _licenseOperationActive = false;
                UpdateLicenseUi();
            }
        }

        private async void DeactivateLicenseButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_licenseOperationActive)
            {
                return;
            }

            _licenseOperationActive = true;
            UpdateLicenseUi();
            try
            {
                await LicenseState.DeactivateAsync();
            }
            finally
            {
                _licenseOperationActive = false;
                UpdateLicenseUi();
            }
        }

        private async void RefreshLicenseButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_licenseOperationActive)
            {
                return;
            }

            _licenseOperationActive = true;
            UpdateLicenseUi();
            try
            {
                await LicenseState.RefreshLicenseAsync(true);
            }
            finally
            {
                _licenseOperationActive = false;
                UpdateLicenseUi();
            }
        }

        private void LicenseStateOnChanged(object sender, EventArgs e)
        {
            if (Dispatcher.CheckAccess())
            {
                UpdateLicenseUi();
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(UpdateLicenseUi));
            }
        }

        private void UpdateLicenseUi()
        {
            if (_activationCelebrationVisible && !LicenseState.IsLicensed)
            {
                SetActivationCelebrationVisible(false);
            }

            LicenseStatusTextBlock.Text = LicenseState.StatusText;
            LicenseDetailsTextBlock.Text = LicenseState.EntitlementDetailsText;
            ActivationPlanTextBlock.Text = LicenseState.StatusText;
            LicenseMessageTextBlock.Text = LicenseState.Message;
            LicenseProviderNoticeTextBlock.Visibility = LicenseState.ProviderConfigured
                ? Visibility.Collapsed
                : Visibility.Visible;

            var canActivate = !_licenseOperationActive &&
                              LicenseState.ProviderConfigured &&
                              !LicenseState.HasActivatedLicense &&
                              LicenseState.Status != LicenseStatus.StorageError;
            LicenseKeyTextBox.IsEnabled = canActivate;
            ActivateLicenseButton.IsEnabled = canActivate;
            DeactivateLicenseButton.IsEnabled = !_licenseOperationActive &&
                                                LicenseState.ProviderConfigured &&
                                                LicenseState.HasActivatedLicense;
            RefreshLicenseButton.IsEnabled = !_licenseOperationActive &&
                                             LicenseState.ProviderConfigured &&
                                             LicenseState.HasActivatedLicense;
            ActivationRefreshLicenseButton.IsEnabled = RefreshLicenseButton.IsEnabled;
        }

        private void ShowActivationCelebration()
        {
            ActivationPlanTextBlock.Text = LicenseState.StatusText;
            SetActivationCelebrationVisible(true);
            ((Storyboard)Resources["ActivationCelebrationStoryboard"]).Begin(this, true);
            ContinueActivationButton.Focus();
        }

        private void ContinueActivationButton_OnClick(object sender, RoutedEventArgs e)
        {
            SetActivationCelebrationVisible(false);
            UpdateLicenseUi();
        }

        private void SetActivationCelebrationVisible(bool visible)
        {
            if (_activationCelebrationVisible == visible)
            {
                return;
            }

            _activationCelebrationVisible = visible;
            LicenseManagementPanel.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
            LicenseThankYouPanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            ActivationCelebrationChanged?.Invoke(this, EventArgs.Empty);
        }

        private void BuyLicenseButton_OnClick(object sender, RoutedEventArgs e)
        {
            OpenDestination("https://rattlepop.click/#pricing", "Open purchase page");
        }

        private void PrivacyButton_OnClick(object sender, RoutedEventArgs e)
        {
            OpenDestination("https://rattlepop.click/privacy", "Open privacy policy");
        }

        private void SupportButton_OnClick(object sender, RoutedEventArgs e)
        {
            OpenDestination("https://rattlepop.click/support", "Open support page");
        }

        private void EulaButton_OnClick(object sender, RoutedEventArgs e)
        {
            OpenDestination(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LICENSE.txt"), "Open EULA");
        }

        private void OpenDestination(string destination, string action)
        {
            try
            {
                Process.Start(new ProcessStartInfo(destination) { UseShellExecute = true });
            }
            catch (Exception ex) when (
                ex is InvalidOperationException ||
                ex is System.ComponentModel.Win32Exception ||
                ex is FileNotFoundException)
            {
                SettingsWindow.ShowOperationError(Window.GetWindow(this), action, action, ex);
            }
        }
    }
}
