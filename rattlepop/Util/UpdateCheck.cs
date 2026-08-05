using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;

namespace rattlepop.Util
{
    internal sealed class UpdateInfo
    {
        public UpdateInfo(Version version, string notes)
        {
            Version = version;
            Notes = notes;
        }

        public Version Version { get; }

        public string Notes { get; }
    }

    internal static class UpdateCheck
    {
        public const string DownloadUrl = "https://rattlepop.click/download/rattlepop-setup.exe";

        private const string ManifestUrl = "https://rattlepop.click/version.json";
        private const int MaxManifestBytes = 64 * 1024;

        private static readonly HttpClient Client = CreateClient();

        public static async Task<UpdateInfo> GetAvailableAsync()
        {
            using (var response = await Client.GetAsync(ManifestUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > MaxManifestBytes)
                {
                    throw new InvalidDataException("Update manifest is too large.");
                }

                using (var stream = await response.Content.ReadAsStreamAsync())
                {
                    return ParseManifest(
                        await ReadLimitedStringAsync(stream),
                        typeof(App).Assembly.GetName().Version);
                }
            }
        }

        public static void OpenDownload()
        {
            Process.Start(new ProcessStartInfo(DownloadUrl) { UseShellExecute = true });
        }

        [Conditional("DEBUG")]
        public static void RunDebugSelfCheck()
        {
            var current = new Version(3, 0, 0);
            var newer = ParseManifest("{\"version\":\"3.0.1\",\"notes\":\"Fixes\"}", current);
            if (newer == null || newer.Version != new Version(3, 0, 1) || newer.Notes != "Fixes")
            {
                throw new InvalidOperationException("Update manifest self-check failed: newer version.");
            }

            if (ParseManifest("{\"version\":\"3.0.0\"}", current) != null ||
                ParseManifest("{\"version\":\"2.99.0\"}", current) != null)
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
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("rattlepop/" + App.DisplayVersion);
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

            if (version <= currentVersion)
            {
                return null;
            }

            var notes = (manifest.Notes ?? string.Empty).Trim();
            if (notes.Length > 200)
            {
                notes = notes.Substring(0, 197) + "...";
            }

            return new UpdateInfo(version, notes);
        }

        private static async Task<string> ReadLimitedStringAsync(Stream stream)
        {
            using (var output = new MemoryStream())
            {
                var buffer = new byte[4096];
                int read;
                while ((read = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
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
        }
    }
}
