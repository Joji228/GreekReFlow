using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>A newer release on GitHub.</summary>
    internal sealed record UpdateInfo(Version Version, string PageUrl, string ZipUrl, string ChecksumsUrl);

    /// <summary>
    /// Finds and installs new versions from the project's GitHub releases.
    /// The check is one plain request for public release information: nothing about the user is sent.
    /// An update is downloaded, checked against the release's SHA-256 checksums, and swapped in for
    /// this exe, wherever it is, so a portable copy stays portable.
    /// </summary>
    internal static class Updater
    {
        public const string Repository = "Joji228/GreekReFlow";
        public const string ProjectUrl = "https://github.com/" + Repository;
        public const string ReleasesUrl = ProjectUrl + "/releases/latest";
        private const string ZipName = "GreekReFlow-win-x64.zip";
        private const string ChecksumsName = "SHA256SUMS.txt";
        private const string ExeName = "GreekReFlow.exe";

        /// <summary>Passed to the new copy after an update: it waits for the old one to close.</summary>
        public const string UpdatedArgument = "--updated";

        public static Version Current { get; } = Normalize(typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0));

        private static string ExePath => Environment.ProcessPath ?? Application.ExecutablePath;
        private static string OldExePath => ExePath + ".old";
        private static string NewExePath => ExePath + ".new";

        /// <returns>The newer release, or null if this is the latest one.</returns>
        /// <exception cref="Exception">GitHub couldn't be reached or gave an unexpected answer.</exception>
        public static async Task<UpdateInfo?> CheckAsync()
        {
            using HttpClient client = NewClient(TimeSpan.FromSeconds(20));
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repository}/releases/latest");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound) return null; // nothing released yet
            response.EnsureSuccessStatusCode();

            using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync().ConfigureAwait(false));
            return FromRelease(json.RootElement);
        }

        /// <summary>Reads GitHub's description of a release; null if it isn't newer or its files aren't there yet.</summary>
        internal static UpdateInfo? FromRelease(JsonElement release)
        {
            string tag = release.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out Version? latest) || Normalize(latest) <= Current) return null;

            string? zip = null, checksums = null;
            foreach (JsonElement asset in release.GetProperty("assets").EnumerateArray())
            {
                string? name = asset.GetProperty("name").GetString();
                string? url = asset.GetProperty("browser_download_url").GetString();
                // Only files attached to this project's own releases.
                if (url == null || !url.StartsWith(ProjectUrl + "/releases/download/", StringComparison.Ordinal)) continue;
                if (name == ZipName) zip = url;
                else if (name == ChecksumsName) checksums = url;
            }

            // Right after a release is published its files are still being built: offer it later.
            if (zip == null || checksums == null) return null;
            return new UpdateInfo(Normalize(latest), release.GetProperty("html_url").GetString() ?? ReleasesUrl, zip, checksums);
        }

        /// <summary>Downloads the update, checks it, and puts it in place of this exe. Then call <see cref="StartNewVersion"/>.</summary>
        /// <exception cref="Exception">Nothing was changed; the message says why.</exception>
        public static async Task InstallAsync(UpdateInfo update)
        {
            using HttpClient client = NewClient(TimeSpan.FromMinutes(10));
            string checksums = await client.GetStringAsync(update.ChecksumsUrl).ConfigureAwait(false);
            string zipHash = ExpectedHash(checksums, ZipName);
            string exeHash = ExpectedHash(checksums, ExeName);

            string folder = Path.Combine(Path.GetTempPath(), "GreekReFlow-update");
            Directory.CreateDirectory(folder);
            string zipPath = Path.Combine(folder, ZipName);
            try
            {
                using (Stream download = await client.GetStreamAsync(update.ZipUrl).ConfigureAwait(false))
                using (FileStream file = File.Create(zipPath))
                    await download.CopyToAsync(file).ConfigureAwait(false);
                if (Hash(zipPath) != zipHash)
                    throw new InvalidDataException("The download is damaged: its checksum doesn't match.");

                // Unpack next to this exe, so swapping them is a rename on the same drive.
                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    ZipArchiveEntry entry = archive.Entries.FirstOrDefault(e => e.Name.Equals(ExeName, StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidDataException("The download has no GreekReFlow.exe in it.");
                    entry.ExtractToFile(NewExePath, overwrite: true);
                }
            }
            finally
            {
                TryDelete(zipPath);
                try { Directory.Delete(folder); } catch { /* not empty or in use: Windows cleans its temp folder */ }
            }

            if (Hash(NewExePath) != exeHash)
            {
                TryDelete(NewExePath);
                throw new InvalidDataException("The new GreekReFlow.exe doesn't match its checksum.");
            }

            // Windows lets a running exe be renamed but not overwritten.
            File.Move(ExePath, OldExePath, overwrite: true);
            try
            {
                File.Move(NewExePath, ExePath);
            }
            catch
            {
                File.Move(OldExePath, ExePath);
                throw;
            }
        }

        /// <summary>Starts the updated exe. The caller then exits, and the new copy takes over.</summary>
        public static void StartNewVersion(bool startedByWindows)
        {
            ProcessStartInfo start = new ProcessStartInfo(ExePath) { UseShellExecute = false };
            start.ArgumentList.Add(UpdatedArgument);
            if (startedByWindows) start.ArgumentList.Add(TrayManager.StartupArgument);
            Process.Start(start)?.Dispose();
        }

        /// <summary>After an update, removes the previous exe once its process has closed.</summary>
        public static void CleanUp()
        {
            if (!File.Exists(OldExePath) && !File.Exists(NewExePath)) return;
            Task.Run(async () =>
            {
                for (int attempt = 0; attempt < 20 && File.Exists(OldExePath); attempt++)
                {
                    if (!TryDelete(OldExePath)) await Task.Delay(1000);
                }
                TryDelete(NewExePath);
            });
        }

        public static void OpenInBrowser(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
            catch { /* no browser */ }
        }

        private static HttpClient NewClient(TimeSpan timeout)
        {
            HttpClient client = new HttpClient { Timeout = timeout };
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"GreekReFlow/{Current}");
            return client;
        }

        /// <summary>Reads a line of SHA256SUMS.txt: "&lt;hash&gt;  &lt;file name&gt;".</summary>
        private static string ExpectedHash(string checksums, string fileName)
        {
            foreach (string line in checksums.Split('\n'))
            {
                string[] parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && parts[1].TrimStart('*') == fileName && parts[0].Length == 64)
                    return parts[0].ToLowerInvariant();
            }
            throw new InvalidDataException($"The release has no checksum for {fileName}.");
        }

        private static string Hash(string path)
        {
            using FileStream stream = File.OpenRead(path);
            return System.Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }

        private static bool TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            catch
            {
                return false;
            }
        }

        // 1.1.0.0 and "v1.1.0" compare equal.
        private static Version Normalize(Version v) => new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
    }
}
