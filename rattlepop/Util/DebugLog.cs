using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace rattlepop.Util
{
    internal static class DebugLog
    {
        private const long MaxLogBytes = 1024 * 1024;
        private const string LogFileName = "debug.log";
        private static readonly object SyncRoot = new object();
        private static StreamWriter _writer;

        public static string LogPath
        {
            get
            {
                return Path.Combine(AppPaths.RoamingRoot(), LogFileName);
            }
        }

        public static bool IsEnabled
        {
            get
            {
                try
                {
                    return Properties.Settings.Default.DebugEnabled;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static void Write(string message)
        {
            if (!IsEnabled)
            {
                return;
            }

            WriteEntry(message);
        }

        public static void WriteException(string context, Exception exception)
        {
            if (exception == null)
            {
                Write(context + ": unknown error");
                return;
            }

            Write(context + ": " + exception.GetType().Name + ": " + exception.Message);
        }

        public static void WriteCrashException(string context, Exception exception)
        {
            // Crashes are always logged, even with debug logging off, so users can report them.
            var message = exception == null
                ? context + ": unknown error"
                : context + ": " + exception.GetType().Name + ": " + exception.Message;
            WriteEntry(message);

            if (IsEnabled)
            {
                TryOpenInNotepad();
            }
        }

        public static void OpenInNotepad()
        {
            lock (SyncRoot)
            {
                EnsureDirectory();
                _writer?.Flush();
                if (!File.Exists(LogPath))
                {
                    File.WriteAllText(LogPath, string.Empty);
                }
            }

            Process.Start("notepad.exe", LogPath);
        }

        public static void Close()
        {
            lock (SyncRoot)
            {
                _writer?.Dispose();
                _writer = null;
            }
        }

        public static void TryOpenInNotepad()
        {
            try
            {
                OpenInNotepad();
            }
            catch
            {
            }
        }

        private static void WriteEntry(string message)
        {
            try
            {
                lock (SyncRoot)
                {
                    EnsureWriter();
                    var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture)
                               + " " + (message ?? string.Empty) + Environment.NewLine;
                    _writer.Write(line);
                }
            }
            catch
            {
            }
        }

        private static void EnsureDirectory()
        {
            var directory = Path.GetDirectoryName(LogPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        private static void RotateIfNeeded()
        {
            if (!File.Exists(LogPath) || new FileInfo(LogPath).Length < MaxLogBytes)
            {
                return;
            }

            var backupPath = LogPath + ".bak";
            if (File.Exists(backupPath))
            {
                File.Delete(backupPath);
            }

            File.Move(LogPath, backupPath);
        }

        private static void EnsureWriter()
        {
            if (_writer != null && _writer.BaseStream.Length < MaxLogBytes)
            {
                return;
            }

            _writer?.Dispose();
            _writer = null;
            EnsureDirectory();
            RotateIfNeeded();
            _writer = new StreamWriter(new FileStream(LogPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
            {
                AutoFlush = true
            };
        }
    }
}
