using AngryMouse.Util;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace AngryMouse
{
    public partial class UpdateWindow : Window
    {
        private readonly UpdateInfo _update;
        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();
        private string _installerPath;
        private bool _downloadActive;
        private bool _installerRunning;
        private bool _closing;

        internal UpdateWindow(UpdateInfo update)
        {
            _update = update ?? throw new ArgumentNullException(nameof(update));
            InitializeComponent();
            VersionText.Text = "AngryMouse " + update.Version.ToString(3) + " is ready";
            NotesText.Text = string.IsNullOrWhiteSpace(update.Notes)
                ? "A new version of AngryMouse is available."
                : update.Notes;
            ContentRendered += async (sender, args) => await DownloadAsync();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            _closing = true;
            _cancellation.Cancel();
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            if (!_installerRunning)
            {
                UpdateCheck.DeleteDownloadedInstaller(_installerPath);
            }

            _cancellation.Dispose();
            base.OnClosed(e);
        }

        private async Task DownloadAsync()
        {
            if (_downloadActive || _installerRunning || _closing)
            {
                return;
            }

            _downloadActive = true;
            InstallButton.IsEnabled = false;
            InstallButton.Content = "Downloading...";
            DownloadStatusText.Text = "Downloading the verified installer...";
            DownloadProgress.IsIndeterminate = false;
            DownloadProgress.Value = 0;
            var progress = new Progress<int>(value =>
            {
                DownloadProgress.IsIndeterminate = value < 0;
                if (value >= 0)
                {
                    DownloadProgress.Value = value;
                }
            });

            try
            {
                _installerPath = await UpdateCheck.DownloadInstallerAsync(
                    _update,
                    progress,
                    _cancellation.Token);
                if (_closing)
                {
                    return;
                }

                DownloadProgress.IsIndeterminate = false;
                DownloadProgress.Value = 100;
                DownloadStatusText.Text = "Ready to install. AngryMouse will restart with your settings preserved.";
                InstallButton.Content = "Install update";
                InstallButton.IsEnabled = true;
                InstallButton.Focus();
            }
            catch (OperationCanceledException) when (_closing)
            {
            }
            catch (Exception ex)
            {
                DebugLog.WriteException("Update download failed", ex);
                if (!_closing)
                {
                    DownloadProgress.IsIndeterminate = false;
                    DownloadStatusText.Text = "The update could not be downloaded. Check your connection and try again.";
                    InstallButton.Content = "Try again";
                    InstallButton.IsEnabled = true;
                }
            }
            finally
            {
                _downloadActive = false;
            }
        }

        private async void InstallButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_installerPath))
            {
                await DownloadAsync();
                return;
            }

            InstallButton.IsEnabled = false;
            LaterButton.IsEnabled = false;
            try
            {
                var process = UpdateCheck.StartInstaller(_installerPath, _update.Sha256);
                if (process == null)
                {
                    throw new InvalidOperationException("Windows did not start the update installer.");
                }

                _installerRunning = true;
                DownloadStatusText.Text = "Installer opened. AngryMouse will close when installation begins.";
                InstallButton.Content = "Installer open";
                using (process)
                {
                    await Task.Run(() => process.WaitForExit());
                }

                _installerRunning = false;
                UpdateCheck.DeleteDownloadedInstaller(_installerPath);
                _installerPath = null;
                if (!_closing)
                {
                    DownloadStatusText.Text = "Installation was canceled. You can download the update again.";
                    InstallButton.Content = "Try again";
                    InstallButton.IsEnabled = true;
                    LaterButton.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                _installerRunning = false;
                DebugLog.WriteException("Starting update installer failed", ex);
                if (!_closing)
                {
                    DownloadStatusText.Text = "Windows could not start the installer. Try again.";
                    InstallButton.Content = "Try again";
                    InstallButton.IsEnabled = true;
                    LaterButton.IsEnabled = true;
                }
            }
        }

        private void LaterButton_OnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
