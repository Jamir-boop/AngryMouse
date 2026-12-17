using Microsoft.Win32;
using System;

namespace AngryMouse.Startup
{
    /// <summary>
    /// This class defines if app would run on Windows startup.
    /// </summary>
    public class RunOnStartup
    {
        private const string AppName = "AngryMouse";
        private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string AutostartArgument = "--autostart";

        /// <summary>
        /// Returns whether app would be run on Windows startup.
        /// </summary>
        public static bool isRunOnStartup()
        {
            return IsRegistryRunEnabled();
        }

        /// <summary>
        /// Set app to run or not on Windows startup.
        /// </summary>
        public static void setRunOnStartup(bool enable)
        {
            if (enable)
            {
                SetRegistryRunValue(System.Windows.Forms.Application.ExecutablePath);
            }
            else
            {
                DeleteRegistryRunValue();
            }
        }

        private static bool IsRegistryRunEnabled()
        {
            using (var registryKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
            {
                return registryKey?.GetValue(AppName) != null;
            }
        }

        private static void SetRegistryRunValue(string launchPath)
        {
            using (var registryKey = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                registryKey?.SetValue(AppName, QuotePath(launchPath) + " " + AutostartArgument);
            }
        }

        private static void DeleteRegistryRunValue()
        {
            using (var registryKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                registryKey?.DeleteValue(AppName, false);
            }
        }

        private static string QuotePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return path;
            }

            if (path.StartsWith("\"", StringComparison.Ordinal) && path.EndsWith("\"", StringComparison.Ordinal))
            {
                return path;
            }

            return "\"" + path + "\"";
        }
    }
}
