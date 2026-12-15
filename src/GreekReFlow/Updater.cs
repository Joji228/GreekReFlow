using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using GreekFlow.Core.Updates;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// Finds and installs new versions from the project's GitHub releases.
    /// The check is one plain request for public release information: nothing about the user is sent.
    /// An update is downloaded, checked against the release's SHA-256 checksums, and swapped in for
    /// this exe, wherever it is, so a portable copy stays portable. An exe named with its version
    /// ("GreekReFlow-1.3.3.exe") takes the new version's name; any other name is kept.
    /// </summary>
    internal static class Updater
    {
        public const string Repository = "Joji228/GreekReFlow";
        public const string ProjectUrl = "https://github.com/" + Repository;
        public const string ReleasesUrl = ProjectUrl + "/releases/latest";
        private const string ExeName = "GreekReFlow.exe";

        /// <summary>Passed to the new copy after an update: it waits for the old one to close.</summary>
        public const string UpdatedArgument = "--updated";

        public static Version Current { get; } = Normalize(typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0));

        private static string ExePath => Environment.ProcessPath ?? Application.ExecutablePath;
        private static string OldExePath => ExePath + ".old";

        /// <summary>Where the update was put: this exe's path, or the new version's name next to it.</summary>
        private static string _installedPath = "";

        /// <summary>Where GitHub describes the newest stable release (drafts and pre-releases are never "latest").</summary>
        private const string LatestApiUrl = $"https://api.github.com/repos/{Repository}/releases/latest";
        private const string DownloadPrefix = ProjectUrl + "/releases/download/";

        /// <returns>The newer release, or null if this is the latest one.</returns>
        /// <exception cref="Exception">GitHub couldn't be reached or gave an unexpected answer.</exception>
        public static async Task<ReleaseInfo?> CheckAsync()
        {
            (string url, string prefix) = Feed();
            using HttpClient client = NewClient(TimeSpan.FromSeconds(20));
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound) return null; // nothing released yet
            response.EnsureSuccessStatusCode();

            using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync().ConfigureAwait(false));
            return ReleaseFeed.Read(json.RootElement, Current, prefix);
        }

        /// <summary>
        /// GitHub's answer, and where the release files must be. A Debug build (never a released one) can be pointed
        /// at a test server with GREEKREFLOW_TEST_FEED=http://127.0.0.1:8124/latest.json, to try the update window
        /// and the whole update with a made-up release; the files must then come from that same server.
        /// </summary>
        /// <summary>A Debug build pointed at a test server: it looks for an update at once, whatever the time.</summary>
        public static bool UsesTestFeed =>
#if DEBUG
            Uri.TryCreate(Environment.GetEnvironmentVariable("GREEKREFLOW_TEST_FEED"), UriKind.Absolute, out Uri? feed) && feed.IsLoopback;
#else
            false;
#endif

        private static (string Url, string DownloadPrefix) Feed()
        {
#if DEBUG
            string? test = Environment.GetEnvironmentVariable("GREEKREFLOW_TEST_FEED");
            if (Uri.TryCreate(test, UriKind.Absolute, out Uri? feed) && feed.IsLoopback)
                return (feed.ToString(), feed.GetLeftPart(UriPartial.Authority) + "/");
#endif
            return (LatestApiUrl, DownloadPrefix);
        }

        /// <summary>Downloads the update, checks it, and puts it in place of this exe. Then call <see cref="StartNewVersion"/>.</summary>
        /// <exception cref="Exception">Nothing was changed; the message says why.</exception>
        public static async Task InstallAsync(ReleaseInfo update)
        {
            // The exe's folder must take the new exe (not so in Program Files without admin): find out before
            // downloading 46 MB, and say so plainly; the caller then offers the download page.
            if (!CanWriteNextToExe()) throw new UnauthorizedAccessException(L.UpdateErrorReadOnly(Path.GetDirectoryName(ExePath) ?? ""));

            // One limit for the whole download, reading included: HttpClient's own timeout stops at the headers,
            // so a connection that stalls halfway would otherwise hang (and block updating) until restart.
            using CancellationTokenSource limit = new CancellationTokenSource(TimeSpan.FromMinutes(10));
            try
            {
                await DownloadAndSwapAsync(update, limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (limit.IsCancellationRequested)
            {
                TryDelete(TargetPath(update) + ".new");
                throw new TimeoutException(L.UpdateErrorTimeout);
            }
        }

        private static async Task DownloadAndSwapAsync(ReleaseInfo update, CancellationToken cancel)
        {
            using HttpClient client = NewClient(TimeSpan.FromMinutes(10));
            string checksums = await client.GetStringAsync(update.ChecksumsUrl, cancel).ConfigureAwait(false);
            string zipName = Path.GetFileName(new Uri(update.ZipUrl).AbsolutePath);
            string zipHash = ExpectedHash(checksums, zipName);
            string exeHash = "";
            string target = TargetPath(update);
            string newExePath = target + ".new";

            string folder = Path.Combine(Path.GetTempPath(), "GreekReFlow-update");
            Directory.CreateDirectory(folder);
            string zipPath = Path.Combine(folder, zipName);
            try
            {
                using (Stream download = await client.GetStreamAsync(update.ZipUrl, cancel).ConfigureAwait(false))
                using (FileStream file = File.Create(zipPath))
                    await download.CopyToAsync(file, cancel).ConfigureAwait(false);
                if (Hash(zipPath) != zipHash)
                    throw new InvalidDataException(L.UpdateErrorDamaged);

                // Unpack next to this exe, so swapping them is a rename on the same drive.
                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    // "GreekReFlow-1.3.3.exe" in the versioned zip, "GreekReFlow.exe" in the other.
                    ZipArchiveEntry entry = archive.Entries.FirstOrDefault(e =>
                            e.Name.Equals(ExeName, StringComparison.OrdinalIgnoreCase) || ReleaseFeed.IsVersionedExeName(e.Name))
                        ?? throw new InvalidDataException(L.UpdateErrorNoExe);
                    exeHash = ExpectedHash(checksums, entry.Name);
                    entry.ExtractToFile(newExePath, overwrite: true);
                }
            }
            finally
            {
                TryDelete(zipPath);
                try { Directory.Delete(folder); } catch { /* not empty or in use: Windows cleans its temp folder */ }
            }

            if (Hash(newExePath) != exeHash)
            {
                TryDelete(newExePath);
                throw new InvalidDataException(L.UpdateErrorDamaged);
            }

            // Windows lets a running exe be renamed but not overwritten. The old one goes to "<new name>.old",
            // where the new version looks for it to delete it (see CleanUp).
            string old = target + ".old";
            File.Move(ExePath, old, overwrite: true);
            try
            {
                File.Move(newExePath, target);
            }
            catch
            {
                File.Move(old, ExePath);
                throw;
            }
            _installedPath = target;
        }

        /// <summary>"GreekReFlow-1.3.3.exe" becomes "GreekReFlow-1.3.4.exe"; "GreekReFlow.exe" or a name of the user's own stays.</summary>
        private static string TargetPath(ReleaseInfo update)
        {
            if (!ReleaseFeed.IsVersionedExeName(Path.GetFileName(ExePath))) return ExePath;
            string renamed = Path.Combine(Path.GetDirectoryName(ExePath) ?? ".", ReleaseFeed.VersionedExeName(update.Version));
            // Someone already has a file of that name there: keep this exe's name rather than overwrite it.
            return File.Exists(renamed) && !renamed.Equals(ExePath, StringComparison.OrdinalIgnoreCase) ? ExePath : renamed;
        }

        /// <summary>Starts the updated exe. The caller then exits, and the new copy takes over.</summary>
        public static void StartNewVersion(bool startedByWindows)
        {
            ProcessStartInfo start = new ProcessStartInfo(_installedPath.Length > 0 ? _installedPath : ExePath) { UseShellExecute = false };
            start.ArgumentList.Add(UpdatedArgument);
            if (startedByWindows) start.ArgumentList.Add(TrayManager.StartupArgument);
            Process.Start(start)?.Dispose();
        }

        /// <summary>After an update, removes the previous exe once its process has closed.</summary>
        public static void CleanUp()
        {
            if (!File.Exists(OldExePath) && !File.Exists(ExePath + ".new")) return;
            Task.Run(async () =>
            {
                for (int attempt = 0; attempt < 20 && File.Exists(OldExePath); attempt++)
                {
                    if (!TryDelete(OldExePath)) await Task.Delay(1000);
                }
                TryDelete(ExePath + ".new");
            });
        }

        /// <summary>Whether a file can be made next to this exe (where the new one goes).</summary>
        private static bool CanWriteNextToExe()
        {
            string probe = Path.Combine(Path.GetDirectoryName(ExePath) ?? ".", ".greekreflow-write-test");
            try
            {
                using (File.Create(probe, 1, FileOptions.DeleteOnClose)) { }
                return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                return false;
            }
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
            throw new InvalidDataException(L.UpdateErrorNoChecksum(fileName));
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
