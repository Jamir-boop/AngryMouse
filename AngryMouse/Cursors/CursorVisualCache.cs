using AngryMouse.Util;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AngryMouse.Cursors
{
    internal static class CursorVisualCache
    {
        private const int RuntimeTargetHeight = (int)CursorVisualLoader.BuiltInCursorHeight;
        private const int PreviewTargetHeight = 32;
        private const string CacheVersion = "v3";
        private const int MaxRuntimeCacheSize = 100;
        private const int MaxPreviewCacheSize = 100;
        private const int DiskCacheCleanupDays = 30;
        private const long MaxBitmapPixels = 16L * 1024 * 1024;

        private static readonly object LockObject = new object();
        private static readonly object RuntimeLock = new object();
        private static readonly object PreviewLock = new object();
        private static readonly LinkedList<string> RuntimeCacheOrder = new LinkedList<string>();
        private static readonly Dictionary<string, CursorVisualInfo> RuntimeCache =
            new Dictionary<string, CursorVisualInfo>(StringComparer.OrdinalIgnoreCase);
        private static readonly LinkedList<string> PreviewCacheOrder = new LinkedList<string>();
        private static readonly Dictionary<string, BitmapSource> PreviewCache =
            new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

        static CursorVisualCache()
        {
            // Off the startup path: recursive EnumerateFiles must not block launch.
            Task.Run(() => CleanupDiskCache());
        }

        private static void CleanupDiskCache()
        {
            try
            {
                var cacheRoot = GetDiskCacheRoot();
                if (Directory.Exists(cacheRoot))
                {
                    var cutoffDate = DateTime.UtcNow.AddDays(-DiskCacheCleanupDays);
                    var files = Directory.EnumerateFiles(cacheRoot, "*.png", SearchOption.AllDirectories);

                    foreach (var file in files)
                    {
                        try
                        {
                            var lastWriteTime = File.GetLastWriteTimeUtc(file);
                            if (lastWriteTime < cutoffDate)
                            {
                                File.Delete(file);
                                // Also delete associated metadata file
                                var metadataFile = file + ".txt";
                                if (File.Exists(metadataFile))
                                {
                                    File.Delete(metadataFile);
                                }
                            }
                        }
                        catch (IOException)
                        {
                            // File might be in use, skip it
                        }
                        catch (UnauthorizedAccessException)
                        {
                            // Skip files we can't access
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteException("Cursor disk cache cleanup failed", ex);
                // If cleanup fails, continue without it
            }
        }

        public static CursorVisualInfo GetRuntimeVisual(string roleKey)
        {
            return GetRuntimeVisual(Properties.Settings.Default.CursorCollectionName, roleKey);
        }

        public static CursorVisualInfo GetRuntimeVisual(string collectionName, string roleKey)
        {
            var role = CursorCollectionManager.GetRole(roleKey);
            var path = CursorCollectionManager.ResolveRoleFilePath(collectionName, role.Key);
            var roleSettings = CursorCollectionManager.GetRoleSettings(collectionName, role.Key);

            return GetRuntimeVisual(collectionName, roleKey, path, roleSettings);
        }

        public static CursorVisualInfo GetRuntimeVisual(
            string collectionName,
            string roleKey,
            string path,
            CursorRoleRenderSettings roleSettings)
        {
            var role = CursorCollectionManager.GetRole(roleKey);

            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return CursorVisualLoader.BuiltIn("Cursor collection file unavailable. Using built-in cursor.");
            }

            var settings = roleSettings ?? new CursorRoleRenderSettings();
            var key = "runtime|" + collectionName + "|" + role.Key + "|" +
                      CreateVisualCacheKey(path, RuntimeTargetHeight, role.Key, settings);

            lock (RuntimeLock)
            {
                CursorVisualInfo cached;
                if (RuntimeCache.TryGetValue(key, out cached))
                {
                    // Move to end of LRU list
                    RuntimeCacheOrder.Remove(key);
                    RuntimeCacheOrder.AddLast(key);
                    return cached;
                }
            }

            try
            {
                var cachedBitmap = GetCachedSvgBitmap(path, RuntimeTargetHeight);
                if (cachedBitmap == null || cachedBitmap.Bitmap == null)
                {
                    return CursorVisualLoader.BuiltIn("Cursor PNG failed to load. Using built-in cursor.");
                }

                var hotspot = ScaleHotspot(path, role.Hotspot, settings, cachedBitmap);
                var visual = new CursorVisualInfo(
                    cachedBitmap.Bitmap,
                    hotspot,
                    "Using cursor collection: " + Path.GetFileName(path));

                lock (RuntimeLock)
                {
                    // Evict if cache is full
                    if (RuntimeCache.Count >= MaxRuntimeCacheSize)
                    {
                        var oldestKey = RuntimeCacheOrder.First.Value;
                        RuntimeCache.Remove(oldestKey);
                        RuntimeCacheOrder.RemoveFirst();
                    }

                    RuntimeCache[key] = visual;
                    RuntimeCacheOrder.AddLast(key);
                }

                return visual;
            }
            catch (Exception ex)
            {
                DebugLog.WriteException("Cursor runtime visual failed: " + path, ex);
                return CursorVisualLoader.BuiltIn("Cursor PNG failed to load. Using built-in cursor.");
            }
        }

        public static void ClearMemory()
        {
            // Use the same locks the readers use, and clear the LRU order lists too, otherwise
            // eviction removes keys that are no longer in the dictionary and the cache can grow
            // past its cap. Called from NotifyCollectionChanged, possibly off the UI thread.
            lock (RuntimeLock)
            {
                RuntimeCache.Clear();
                RuntimeCacheOrder.Clear();
            }

            lock (PreviewLock)
            {
                PreviewCache.Clear();
                PreviewCacheOrder.Clear();
            }
        }

        public static BitmapSource GetPreview(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            var key = "preview|" + CreateBitmapCacheKey(path, PreviewTargetHeight);

            lock (PreviewLock)
            {
                BitmapSource cached;
                if (PreviewCache.TryGetValue(key, out cached))
                {
                    // Move to end of LRU list
                    PreviewCacheOrder.Remove(key);
                    PreviewCacheOrder.AddLast(key);
                    return cached;
                }
            }

            try
            {
                var bitmap = GetCachedSvgBitmap(path, PreviewTargetHeight)?.Bitmap;
                if (bitmap == null) return null;

                lock (PreviewLock)
                {
                    // Evict if cache is full
                    if (PreviewCache.Count >= MaxPreviewCacheSize)
                    {
                        var oldestKey = PreviewCacheOrder.First.Value;
                        PreviewCache.Remove(oldestKey);
                        PreviewCacheOrder.RemoveFirst();
                    }

                    PreviewCache[key] = bitmap;
                    PreviewCacheOrder.AddLast(key);
                }

                return bitmap;
            }
            catch (Exception ex)
            {
                DebugLog.WriteException("Cursor preview failed: " + path, ex);
                return null;
            }
        }

        private static CursorCachedBitmap GetCachedSvgBitmap(
            string path,
            int targetHeight)
        {
            var cachePath = GetDiskCachePath(path, targetHeight);
            var metadataPath = cachePath + ".txt";
            lock (LockObject)
            {
                if (File.Exists(cachePath) && File.Exists(metadataPath))
                {
                    CursorCachedBitmap cachedBitmap;
                    if (TryLoadCachedPng(cachePath, metadataPath, out cachedBitmap))
                    {
                        TouchCacheFile(cachePath);
                        return cachedBitmap;
                    }
                }
            }

            BitmapSource bitmap;

            try
            {
                bitmap = LoadPng(path, targetHeight);
            }
            catch (Exception ex)
            {
                DebugLog.WriteException("Cursor bitmap load failed: " + path, ex);
                return null;
            }

            if (bitmap == null)
            {
                return null;
            }

            lock (LockObject)
            {
                if (File.Exists(cachePath) && File.Exists(metadataPath))
                {
                    CursorCachedBitmap cachedBitmap;
                    if (TryLoadCachedPng(cachePath, metadataPath, out cachedBitmap))
                    {
                        return cachedBitmap;
                    }
                }

                try
                {
                    SavePng(cachePath, bitmap);
                    SaveMetadata(metadataPath, bitmap.PixelWidth, bitmap.PixelHeight);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    DebugLog.WriteException("Cursor disk cache write failed", ex);
                }
            }

            return new CursorCachedBitmap(
                bitmap,
                bitmap.PixelWidth,
                bitmap.PixelHeight);
        }

        private static Point ScaleHotspot(
            string path,
            Point hotspot,
            CursorRoleRenderSettings roleSettings,
            CursorCachedBitmap cachedBitmap)
        {
            // Role hotspots are normalized (0-1) fractions of the image. Scale them to the runtime
            // bitmap's pixel size, then apply the user offset which is stored in bitmap pixels.
            if (cachedBitmap == null || cachedBitmap.UncroppedWidth <= 0 || cachedBitmap.UncroppedHeight <= 0)
            {
                return hotspot;
            }

            var settings = roleSettings ?? new CursorRoleRenderSettings();
            return new Point(
                hotspot.X * cachedBitmap.UncroppedWidth + settings.HotspotOffsetX,
                hotspot.Y * cachedBitmap.UncroppedHeight + settings.HotspotOffsetY);
        }

        private static void TouchCacheFile(string cachePath)
        {
            // The disk-cache cleanup evicts by last-write time. Touch on every hit so cursors in
            // active use are not deleted after DiskCacheCleanupDays.
            try
            {
                File.SetLastWriteTimeUtc(cachePath, DateTime.UtcNow);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static CursorCachedBitmap LoadCachedPng(string cachePath, string metadataPath)
        {
            var bitmap = LoadPng(cachePath);
            var metadata = LoadMetadata(metadataPath, bitmap.PixelWidth, bitmap.PixelHeight);
            return new CursorCachedBitmap(
                bitmap,
                metadata.UncroppedWidth,
                metadata.UncroppedHeight);
        }

        private static bool TryLoadCachedPng(
            string cachePath,
            string metadataPath,
            out CursorCachedBitmap cachedBitmap)
        {
            try
            {
                cachedBitmap = LoadCachedPng(cachePath, metadataPath);
                return true;
            }
            catch (Exception ex) when (
                ex is IOException ||
                ex is UnauthorizedAccessException ||
                ex is InvalidOperationException ||
                ex is ArgumentException ||
                ex is FormatException ||
                ex is NotSupportedException)
            {
                DebugLog.WriteException("Corrupt cursor disk cache removed: " + cachePath, ex);
                cachedBitmap = null;
                try
                {
                    File.Delete(cachePath);
                    File.Delete(metadataPath);
                }
                catch (Exception deleteException) when (
                    deleteException is IOException ||
                    deleteException is UnauthorizedAccessException)
                {
                    DebugLog.WriteException("Cursor disk cache removal failed: " + cachePath, deleteException);
                }

                return false;
            }
        }

        private static BitmapSource LoadPng(string path, int targetHeight = 0)
        {
            using (var stream = File.OpenRead(path))
            {
                var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                ValidateBitmapDimensions(frame.PixelWidth, frame.PixelHeight);
                var height = targetHeight > 0 ? targetHeight : frame.PixelHeight;
                var width = Math.Max(1, checked((int)Math.Round(frame.PixelWidth * (double)height / frame.PixelHeight)));
                ValidateBitmapDimensions(width, height);
                stream.Position = 0;
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = width;
                bitmap.DecodePixelHeight = height;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
        }

        private static void ValidateBitmapDimensions(int width, int height)
        {
            if (width <= 0 || height <= 0 || (long)width * height > MaxBitmapPixels)
            {
                throw new InvalidDataException("Cursor image exceeds the 16-megapixel limit.");
            }
        }

        [System.Diagnostics.Conditional("DEBUG")]
        internal static void RunDebugSelfCheck()
        {
            ValidateBitmapDimensions(4096, 4096);
            foreach (var size in new[] { new Size(16384, 16384), new Size(0, 254), new Size(16777217, 1) })
            {
                try
                {
                    ValidateBitmapDimensions((int)size.Width, (int)size.Height);
                }
                catch (InvalidDataException)
                {
                    continue;
                }
                throw new InvalidOperationException("Cursor image size self-check failed.");
            }
        }

        private static void SavePng(string cachePath, BitmapSource bitmap)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath));

            var tempPath = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));

                using (var stream = File.Create(tempPath))
                {
                    encoder.Save(stream);
                }

                if (File.Exists(cachePath))
                {
                    File.Delete(cachePath);
                }

                File.Move(tempPath, cachePath);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }

        private static void SaveMetadata(
            string metadataPath,
            int uncroppedWidth,
            int uncroppedHeight)
        {
            var lines = new[]
            {
                "uncroppedWidth=" + uncroppedWidth.ToString(CultureInfo.InvariantCulture),
                "uncroppedHeight=" + uncroppedHeight.ToString(CultureInfo.InvariantCulture)
            };

            File.WriteAllLines(metadataPath, lines);
        }

        private static CacheMetadata LoadMetadata(string metadataPath, int fallbackWidth, int fallbackHeight)
        {
            var metadata = new CacheMetadata
            {
                UncroppedWidth = fallbackWidth,
                UncroppedHeight = fallbackHeight
            };

            foreach (var line in File.ReadAllLines(metadataPath))
            {
                var separatorIndex = line.IndexOf('=');
                if (separatorIndex <= 0)
                {
                    continue;
                }

                var key = line.Substring(0, separatorIndex).Trim();
                var value = line.Substring(separatorIndex + 1).Trim();
                int intValue;
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue))
                {
                    continue;
                }

                if (string.Equals(key, "uncroppedWidth", StringComparison.OrdinalIgnoreCase))
                {
                    metadata.UncroppedWidth = intValue;
                }
                else if (string.Equals(key, "uncroppedHeight", StringComparison.OrdinalIgnoreCase))
                {
                    metadata.UncroppedHeight = intValue;
                }
            }

            return metadata;
        }

        private static string GetDiskCachePath(
            string path,
            int targetHeight)
        {
            return Path.Combine(GetDiskCacheRoot(), CreateBitmapCacheKey(path, targetHeight) + ".png");
        }

        private static string GetDiskCacheRoot()
        {
            return Path.Combine(
                AppPaths.LocalRoot(),
                "CursorBitmapCache",
                CacheVersion);
        }

        private static string CreateBitmapCacheKey(
            string path,
            int targetHeight)
        {
            var info = new FileInfo(path);
            var rawKey = string.Join(
                "|",
                Path.GetFullPath(path).ToLowerInvariant(),
                info.Length.ToString(CultureInfo.InvariantCulture),
                info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture),
                targetHeight.ToString(CultureInfo.InvariantCulture));

            return ComputeHash(rawKey);
        }

        private static string CreateVisualCacheKey(
            string path,
            int targetHeight,
            string roleKey,
            CursorRoleRenderSettings roleSettings)
        {
            var info = new FileInfo(path);
            var settings = roleSettings ?? new CursorRoleRenderSettings();
            var rawKey = string.Join(
                "|",
                Path.GetFullPath(path).ToLowerInvariant(),
                info.Length.ToString(CultureInfo.InvariantCulture),
                info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture),
                targetHeight.ToString(CultureInfo.InvariantCulture),
                roleKey ?? string.Empty,
                settings.HotspotOffsetX.ToString("R", CultureInfo.InvariantCulture),
                settings.HotspotOffsetY.ToString("R", CultureInfo.InvariantCulture));

            // In-memory key: use the composed string directly. No SHA256 on every lookup
            // (cleared on collection change via NotifyCollectionChanged), unlike the disk key.
            return rawKey;
        }

        private static string ComputeHash(string rawKey)
        {
            using (var sha256 = SHA256.Create())
            {
                var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(rawKey));
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        private struct CacheMetadata
        {
            public int UncroppedWidth;
            public int UncroppedHeight;
        }
    }
}
