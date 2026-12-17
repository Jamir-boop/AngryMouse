using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace AngryMouse.Util
{
    internal static class DebugLog
    {
        private const long MaxLogBytes = 1024 * 1024;
        private const int MaxMessageCharacters = 16 * 1024;
        private const int MaxPendingEntries = 2048;
        private const int MaxBatchEntries = 256;
        private const long DrainRetryDelayTicks = 5 * TimeSpan.TicksPerSecond;
        private const string LogFileName = "debug.log";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private static readonly object QueueLock = new object();
        private static readonly object IoLock = new object();
        private static readonly Queue<string> PendingEntries = new Queue<string>();
        private static StreamWriter _writer;
        private static long _writerBytes;
        private static int _droppedEntries;
        private static long _nextDrainAttemptUtcTicks;
        private static bool _drainScheduled;
        private static bool _closed;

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
            if (IsEnabled)
            {
                Enqueue(message);
            }
        }

        public static void WriteException(string context, Exception exception)
        {
            if (IsEnabled)
            {
                Enqueue(FormatException(context, exception));
            }
        }

        public static void WriteCrashException(string context, Exception exception)
        {
            // Crash entries bypass both the debug setting and the bounded normal-entry queue.
            var entry = FormatLine(FormatException(context, exception));
            lock (IoLock)
            {
                var written = TryWriteEntry(entry) || TryWriteEntry(entry);
                if (!written || !FlushWriter())
                {
                    Trace.WriteLine(entry);
                }
            }

            FlushPending();

            if (IsEnabled)
            {
                TryOpenInNotepad();
            }
        }

        public static void OpenInNotepad()
        {
            FlushPending();
            lock (IoLock)
            {
                EnsureDirectory();
                _writer?.Flush();
                if (!File.Exists(LogPath))
                {
                    File.WriteAllText(LogPath, string.Empty, Utf8);
                }
            }

            Process.Start("notepad.exe", LogPath);
        }

        public static void Close()
        {
            lock (QueueLock)
            {
                _closed = true;
            }

            FlushPending();
            lock (IoLock)
            {
                DisposeWriter();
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

        [Conditional("DEBUG")]
        internal static void RunDebugSelfCheck()
        {
            var longLine = FormatLine(new string('x', MaxMessageCharacters + 1));
            if (!longLine.Contains("[truncated]") || longLine.Length > MaxMessageCharacters + 128)
            {
                throw new InvalidOperationException("Debug log entry bound self-check failed.");
            }

            var exceptionText = FormatException("self-check", new InvalidOperationException("expected"));
            if (!exceptionText.Contains("self-check") ||
                !exceptionText.Contains("InvalidOperationException") ||
                !exceptionText.Contains("expected"))
            {
                throw new InvalidOperationException("Debug log exception self-check failed.");
            }

            if (GetUnwrittenMessageCount(4, 0, hasDropMarker: true) != 3 ||
                GetUnwrittenMessageCount(4, 1, hasDropMarker: true) != 3 ||
                GetUnwrittenMessageCount(4, 3, hasDropMarker: true) != 1 ||
                GetUnwrittenMessageCount(3, 1, hasDropMarker: false) != 2)
            {
                throw new InvalidOperationException("Debug log partial batch accounting self-check failed.");
            }
        }

        private static void Enqueue(string message)
        {
            var scheduleDrain = false;
            lock (QueueLock)
            {
                if (_closed)
                {
                    return;
                }

                if (PendingEntries.Count >= MaxPendingEntries)
                {
                    _droppedEntries++;
                }
                else
                {
                    PendingEntries.Enqueue(FormatLine(message));
                }

                if (!_drainScheduled && DateTime.UtcNow.Ticks >= _nextDrainAttemptUtcTicks)
                {
                    _drainScheduled = true;
                    scheduleDrain = true;
                }
            }

            if (scheduleDrain)
            {
                ScheduleBackgroundDrain();
            }
        }

        private static void ScheduleBackgroundDrain()
        {
            try
            {
                if (ThreadPool.QueueUserWorkItem(_ => DrainPendingInBackground()))
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine(FormatException("AngryMouse debug log scheduling failed", ex));
            }

            lock (QueueLock)
            {
                _drainScheduled = false;
            }
        }

        private static void DrainPendingInBackground()
        {
            var flushSucceeded = false;
            try
            {
                flushSucceeded = FlushPending();
            }
            finally
            {
                var scheduleAgain = false;
                lock (QueueLock)
                {
                    _drainScheduled = false;
                    if (flushSucceeded && !_closed && (PendingEntries.Count > 0 || _droppedEntries > 0))
                    {
                        _drainScheduled = true;
                        scheduleAgain = true;
                    }
                }

                if (scheduleAgain)
                {
                    ScheduleBackgroundDrain();
                }
            }
        }

        private static bool FlushPending()
        {
            try
            {
                lock (IoLock)
                {
                    while (true)
                    {
                        List<string> batch;
                        int dropped;
                        lock (QueueLock)
                        {
                            var count = Math.Min(PendingEntries.Count, MaxBatchEntries);
                            batch = new List<string>(count);
                            for (var index = 0; index < count; index++)
                            {
                                batch.Add(PendingEntries.Dequeue());
                            }

                            dropped = _droppedEntries;
                            _droppedEntries = 0;
                        }

                        if (dropped > 0)
                        {
                            batch.Insert(0, FormatLine("Debug log backlog dropped " + dropped.ToString(CultureInfo.InvariantCulture) + " entries."));
                        }

                        if (batch.Count == 0)
                        {
                            break;
                        }

                        var written = WriteBatch(batch);
                        if (written < batch.Count)
                        {
                            lock (QueueLock)
                            {
                                if (dropped > 0 && written == 0)
                                {
                                    _droppedEntries += dropped;
                                }

                                _droppedEntries += GetUnwrittenMessageCount(batch.Count, written, dropped > 0);
                                _nextDrainAttemptUtcTicks = DateTime.UtcNow.Ticks + DrainRetryDelayTicks;
                            }

                            return false;
                        }
                    }

                    lock (QueueLock)
                    {
                        _nextDrainAttemptUtcTicks = 0;
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                Trace.WriteLine(FormatException("AngryMouse debug log flush failed", ex));
                lock (QueueLock)
                {
                    _nextDrainAttemptUtcTicks = DateTime.UtcNow.Ticks + DrainRetryDelayTicks;
                }

                return false;
            }
        }

        private static int WriteBatch(IList<string> entries)
        {
            var written = 0;
            foreach (var entry in entries)
            {
                if (!TryWriteEntry(entry))
                {
                    // ResetWriter is part of the first failure path. Retry the failed entry once.
                    if (!TryWriteEntry(entry))
                    {
                        break;
                    }
                }

                written++;
            }

            return FlushWriter() ? written : 0;
        }

        private static int GetUnwrittenMessageCount(int batchCount, int written, bool hasDropMarker)
        {
            var messageCount = Math.Max(0, batchCount - (hasDropMarker ? 1 : 0));
            var writtenMessages = Math.Max(0, written - (hasDropMarker ? 1 : 0));
            return Math.Max(0, messageCount - writtenMessages);
        }

        private static bool FlushWriter()
        {
            try
            {
                _writer?.Flush();
                return true;
            }
            catch (Exception ex)
            {
                Trace.WriteLine(FormatException("AngryMouse debug log flush failed", ex));
                DisposeWriter();
                return false;
            }
        }

        private static bool TryWriteEntry(string entry)
        {
            try
            {
                EnsureWriter();
                var entryBytes = Utf8.GetByteCount(entry);
                if (_writerBytes > 0 && _writerBytes + entryBytes > MaxLogBytes)
                {
                    Rotate();
                    EnsureWriter();
                }

                _writer.Write(entry);
                _writerBytes += entryBytes;
                return true;
            }
            catch (Exception ex)
            {
                Trace.WriteLine(FormatException("AngryMouse debug log write failed", ex));
                DisposeWriter();
                return false;
            }
        }

        private static string FormatException(string context, Exception exception)
        {
            if (exception == null)
            {
                return (context ?? string.Empty) + ": unknown error";
            }

            try
            {
                return (context ?? string.Empty) + ": " + exception;
            }
            catch
            {
                return (context ?? string.Empty) + ": " + exception.GetType().FullName;
            }
        }

        private static string FormatLine(string message)
        {
            var normalized = (message ?? string.Empty)
                .Replace("\r\n", "\n")
                .Replace('\r', '\n');
            if (normalized.Length > MaxMessageCharacters)
            {
                normalized = normalized.Substring(0, MaxMessageCharacters) + " [truncated]";
            }

            normalized = normalized.Replace("\n", Environment.NewLine + "    ");
            return DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture) +
                   " [T" + Thread.CurrentThread.ManagedThreadId.ToString(CultureInfo.InvariantCulture) + "] " +
                   normalized +
                   Environment.NewLine;
        }

        private static void EnsureDirectory()
        {
            var directory = Path.GetDirectoryName(LogPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        private static void EnsureWriter()
        {
            if (_writer != null)
            {
                return;
            }

            EnsureDirectory();
            RotateIfNeeded();
            var stream = new FileStream(
                LogPath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete,
                64 * 1024,
                FileOptions.SequentialScan);
            _writerBytes = stream.Length;
            _writer = new StreamWriter(stream, Utf8, 64 * 1024)
            {
                AutoFlush = false
            };
        }

        private static void RotateIfNeeded()
        {
            if (File.Exists(LogPath) && new FileInfo(LogPath).Length >= MaxLogBytes)
            {
                RotateFile();
            }
        }

        private static void Rotate()
        {
            DisposeWriter();
            RotateFile();
        }

        private static void RotateFile()
        {
            var backupPath = LogPath + ".bak";
            try
            {
                if (File.Exists(backupPath))
                {
                    File.Delete(backupPath);
                }

                if (File.Exists(LogPath))
                {
                    File.Move(LogPath, backupPath);
                }
            }
            catch
            {
                // A backup is optional. Truncation still preserves the hard size bound.
                using (new FileStream(LogPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                {
                }
            }
        }

        private static void DisposeWriter()
        {
            try
            {
                _writer?.Dispose();
            }
            catch
            {
            }
            finally
            {
                _writer = null;
                _writerBytes = 0;
            }
        }
    }
}
