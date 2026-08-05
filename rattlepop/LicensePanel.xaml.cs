using rattlepop.Licensing;
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace rattlepop
{
    public partial class LicensePanel
    {
        private bool _licenseOperationActive;
        private bool _subscribed;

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
                await LicenseState.ActivateAsync(LicenseKeyTextBox.Text);
                if (LicenseState.IsLicensed)
                {
                    LicenseKeyTextBox.Clear();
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
            LicenseStatusTextBlock.Text = LicenseState.StatusText;
            LicenseDetailsTextBlock.Text = LicenseState.EntitlementDetailsText;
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
