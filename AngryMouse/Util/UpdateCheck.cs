using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AngryMouse.Util
{
    internal sealed class UpdateInfo
    {
        public UpdateInfo(Version version, string notes, string sha256)
        {
            Version = version;
            Notes = notes;
            Sha256 = sha256;
        }

        public Version Version { get; }

        public string Notes { get; }

        public string Sha256 { get; }
    }

    internal static class UpdateCheck
    {
        private const string DownloadRootUrl = "https://github.com/Jamir-boop/AngryMouse/releases/download/v";

        private const string ManifestUrl = "https://github.com/Jamir-boop/AngryMouse/releases/latest/download/version.json";
        private const int MaxManifestBytes = 64 * 1024;
        private const long MaxInstallerBytes = 64L * 1024 * 1024;

        private static readonly HttpClient Client = CreateClient();

        public static async Task<UpdateInfo> GetAvailableAsync()
        {
            using (var timeout = new CancellationTokenSource(Client.Timeout))
            using (var response = await Client.GetAsync(ManifestUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token))
            using (timeout.Token.Register(response.Dispose))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > MaxManifestBytes)
                {
                    throw new InvalidDataException("Update manifest is too large.");
                }

                using (var stream = await response.Content.ReadAsStreamAsync())
                {
                    return ParseManifest(
                        await ReadLimitedStringAsync(stream, timeout.Token),
                        typeof(App).Assembly.GetName().Version);
                }
            }
        }

        public static async Task<string> DownloadInstallerAsync(
            UpdateInfo update,
            IProgress<int> progress,
            CancellationToken cancellationToken)
        {
            if (update == null)
            {
                throw new ArgumentNullException(nameof(update));
            }

            var downloadRoot = DownloadRoot();
            Directory.CreateDirectory(downloadRoot);
            var installerPath = Path.Combine(
                downloadRoot,
                "AngryMouse-setup.exe");
            if (File.Exists(installerPath) && HashMatches(installerPath, update.Sha256))
            {
                progress?.Report(100);
                return installerPath;
            }

            DeleteDownloadedInstaller(installerPath);
            var temporaryPath = installerPath + ".download";
            DeleteDownloadedInstaller(temporaryPath);
            try
            {
                var versionedDownloadUrl = GetInstallerUrl(update.Version);
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    timeout.CancelAfter(Client.Timeout);
                    using (var response = await Client.GetAsync(
                        versionedDownloadUrl,
                        HttpCompletionOption.ResponseHeadersRead,
                        timeout.Token))
                    using (timeout.Token.Register(response.Dispose))
                    {
                        timeout.CancelAfter(Client.Timeout);
                        response.EnsureSuccessStatusCode();
                        var contentLength = response.Content.Headers.ContentLength;
                        if (contentLength > MaxInstallerBytes)
                        {
                            throw new InvalidDataException("Update installer is too large.");
                        }

                        using (var source = await response.Content.ReadAsStreamAsync())
                        using (var target = new FileStream(
                            temporaryPath,
                            FileMode.CreateNew,
                            FileAccess.Write,
                            FileShare.None,
                            81920,
                            FileOptions.Asynchronous | FileOptions.SequentialScan))
                        {
                            var buffer = new byte[81920];
                            long received = 0;
                            int read;
                            while ((read = await source.ReadAsync(buffer, 0, buffer.Length, timeout.Token)) > 0)
                            {
                                timeout.CancelAfter(Client.Timeout);
                                received += read;
                                if (received > MaxInstallerBytes)
                                {
                                    throw new InvalidDataException("Update installer is too large.");
                                }

                                await target.WriteAsync(buffer, 0, read, timeout.Token);
                                progress?.Report(contentLength > 0
                                    ? (int)Math.Min(99, received * 100 / contentLength.Value)
                                    : -1);
                            }
                        }
                    }
                }

                if (!HashMatches(temporaryPath, update.Sha256))
                {
                    throw new InvalidDataException("Update installer checksum does not match.");
                }

                File.Move(temporaryPath, installerPath);
                progress?.Report(100);
                return installerPath;
            }
            finally
            {
                DeleteDownloadedInstaller(temporaryPath);
            }
        }

        public static Process StartInstaller(string installerPath, string expectedSha256)
        {
            if (!IsDownloadedInstallerPath(installerPath) || !HashMatches(installerPath, expectedSha256))
            {
                throw new InvalidDataException("The downloaded update could not be verified.");
            }

            return Process.Start(new ProcessStartInfo(installerPath) { UseShellExecute = true });
        }

        public static void DeleteDownloadedInstaller(string path)
        {
            if (!IsDownloadedInstallerPath(path) || !File.Exists(path))
            {
                return;
            }

            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public static async Task CleanupDownloadsAsync()
        {
            var root = DownloadRoot();
            if (!Directory.Exists(root))
            {
                return;
            }

            for (var attempt = 0; attempt < 12; attempt++)
            {
                try
                {
                    Directory.Delete(root, true);
                    return;
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }

                await Task.Delay(TimeSpan.FromSeconds(2));
            }

            DebugLog.Write("Downloaded update cleanup will retry on the next launch.");
        }

        [Conditional("DEBUG")]
        public static void RunDebugSelfCheck()
        {
            var current = new Version(3, 0, 0);
            if (GetInstallerUrl(current) != "https://github.com/Jamir-boop/AngryMouse/releases/download/v3.0.0/AngryMouse-setup.exe")
            {
                throw new InvalidOperationException("Update filename self-check failed.");
            }
            var hash = new string('a', 64);
            var newer = ParseManifest(
                "{\"version\":\"3.0.1\",\"notes\":\"Fixes\",\"sha256\":\"" + hash + "\"}",
                current);
            if (newer == null || newer.Version != new Version(3, 0, 1) ||
                newer.Notes != "Fixes" || newer.Sha256 != hash)
            {
                throw new InvalidOperationException("Update manifest self-check failed: newer version.");
            }

            if (ParseManifest("{\"version\":\"3.0.0\",\"sha256\":\"" + hash + "\"}", current) != null ||
                ParseManifest("{\"version\":\"2.99.0\",\"sha256\":\"" + hash + "\"}", current) != null)
            {
                throw new InvalidOperationException("Update manifest self-check failed: current or older version.");
            }

            try
            {
                ParseManifest("{\"version\":\"invalid\"}", current);
                throw new InvalidOperationException("Update manifest self-check failed: invalid version accepted.");
            }
            catch (InvalidDataException)
            {
            }

            try
            {
                ParseManifest("{\"version\":\"3.0.1\",\"sha256\":\"bad\"}", current);
                throw new InvalidOperationException("Update manifest self-check failed: invalid checksum accepted.");
            }
            catch (InvalidDataException)
            {
            }
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AngryMouse/" + App.DisplayVersion);
            return client;
        }

        private static UpdateInfo ParseManifest(string json, Version currentVersion)
        {
            UpdateManifest manifest;
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(UpdateManifest));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json ?? string.Empty)))
                {
                    manifest = serializer.ReadObject(stream) as UpdateManifest;
                }
            }
            catch (SerializationException ex)
            {
                throw new InvalidDataException("Update manifest is invalid.", ex);
            }

            Version version;
            if (manifest == null || !Version.TryParse(manifest.Version, out version))
            {
                throw new InvalidDataException("Update manifest version is invalid.");
            }

            var sha256 = (manifest.Sha256 ?? string.Empty).Trim().ToLowerInvariant();
            if (!IsValidSha256(sha256))
            {
                throw new InvalidDataException("Update manifest checksum is invalid.");
            }

            if (version <= currentVersion)
            {
                return null;
            }

            var notes = (manifest.Notes ?? string.Empty).Trim();
            if (notes.Length > 200)
            {
                notes = notes.Substring(0, 197) + "...";
            }

            return new UpdateInfo(version, notes, sha256);
        }

        private static bool IsValidSha256(string value)
        {
            if (value == null || value.Length != 64)
            {
                return false;
            }

            for (var i = 0; i < value.Length; i++)
            {
                var character = value[i];
                if (!((character >= '0' && character <= '9') ||
                      (character >= 'a' && character <= 'f') ||
                      (character >= 'A' && character <= 'F')))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HashMatches(string path, string expectedSha256)
        {
            if (!File.Exists(path) || !IsValidSha256(expectedSha256))
            {
                return false;
            }

            using (var stream = File.OpenRead(path))
            using (var sha256 = SHA256.Create())
            {
                var actual = BitConverter.ToString(sha256.ComputeHash(stream)).Replace("-", string.Empty);
                return string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static string DownloadRoot()
        {
            return Path.Combine(AppPaths.LocalRoot(), "Updates");
        }

        private static bool IsDownloadedInstallerPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var root = Path.GetFullPath(DownloadRoot()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        private static string GetInstallerUrl(Version version)
        {
            return DownloadRootUrl + version.ToString(3) + "/AngryMouse-setup.exe";
        }

        private static async Task<string> ReadLimitedStringAsync(Stream stream, CancellationToken cancellationToken)
        {
            using (var output = new MemoryStream())
            {
                var buffer = new byte[4096];
                int read;
                while ((read = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken)) > 0)
                {
                    if (output.Length + read > MaxManifestBytes)
                    {
                        throw new InvalidDataException("Update manifest is too large.");
                    }

                    output.Write(buffer, 0, read);
                }

                return Encoding.UTF8.GetString(output.ToArray());
            }
        }

        [DataContract]
        private sealed class UpdateManifest
        {
            [DataMember(Name = "version")]
            public string Version { get; set; }

            [DataMember(Name = "notes")]
            public string Notes { get; set; }

            [DataMember(Name = "sha256")]
            public string Sha256 { get; set; }
        }
    }
}
