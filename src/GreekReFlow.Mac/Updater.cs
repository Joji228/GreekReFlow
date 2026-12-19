using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using GreekFlow.Core.Updates;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    /// <summary>
    /// Updates from the project's GitHub releases, as on Windows: the release's GreekReFlow-X.Y.Z-mac-arm64.zip (or
    /// -mac-x64), checked against its SHA256SUMS.txt, replaces GreekReFlow.app, and the new version opens.
    /// </summary>
    internal static class Updater
    {
        public const string Repository = "Joji228/GreekReFlow";
        public const string ProjectUrl = "https://github.com/" + Repository;
        public const string ReleasesUrl = ProjectUrl + "/releases/latest";
        private const string LatestApiUrl = $"https://api.github.com/repos/{Repository}/releases/latest";
        private const string DownloadPrefix = ProjectUrl + "/releases/download/";

        /// <summary>Started by the previous version after an update.</summary>
        public const string UpdatedArgument = "--updated";

        public static Version Current { get; } = Normalize(typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0));

        public static string Platform => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "mac-arm64" : "mac-x64";

        /// <summary>The GreekReFlow.app this runs from, or null when run outside a bundle (e.g. dotnet run).</summary>
        public static string? AppBundle
        {
            get
            {
                string? exe = Environment.ProcessPath;
                if (exe == null) return null;
                string? macOS = Path.GetDirectoryName(exe), contents = Path.GetDirectoryName(macOS), app = Path.GetDirectoryName(contents);
                return app != null && app.EndsWith(".app", StringComparison.OrdinalIgnoreCase) ? app : null;
            }
        }

        /// <summary>The newest release, if it is newer than this one and has a zip for this Mac; null otherwise.</summary>
        public static async Task<ReleaseInfo?> CheckAsync()
        {
            using HttpClient client = NewClient(TimeSpan.FromSeconds(20));
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, LatestApiUrl);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound) return null; // nothing released yet
            response.EnsureSuccessStatusCode();
            using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync().ConfigureAwait(false));
            return ReleaseFeed.Read(json.RootElement, Current, DownloadPrefix, Platform);
        }

        /// <summary>Downloads, checks and puts the new GreekReFlow.app in place of this one. Throws with a message for the user.</summary>
        public static async Task InstallAsync(ReleaseInfo update)
        {
            string app = AppBundle ?? throw new InvalidOperationException(L.UpdateErrorNotBundle);
            string folder = Path.GetDirectoryName(app)!;
            if (!CanWrite(folder)) throw new UnauthorizedAccessException(L.UpdateErrorReadOnly(folder));

            using CancellationTokenSource limit = new CancellationTokenSource(TimeSpan.FromMinutes(10));
            string work = Path.Combine(Path.GetTempPath(), "GreekReFlow-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try
            {
                using HttpClient client = NewClient(TimeSpan.FromMinutes(10));
                string checksums = await client.GetStringAsync(update.ChecksumsUrl, limit.Token).ConfigureAwait(false);
                string zipName = Path.GetFileName(new Uri(update.ZipUrl).AbsolutePath);
                string expected = ExpectedHash(checksums, zipName);
                string zipPath = Path.Combine(work, zipName);
                using (Stream download = await client.GetStreamAsync(update.ZipUrl, limit.Token).ConfigureAwait(false))
                using (FileStream file = File.Create(zipPath))
                    await download.CopyToAsync(file, limit.Token).ConfigureAwait(false);
                if (Hash(zipPath) != expected) throw new InvalidDataException(L.UpdateErrorDamaged);

                // ditto keeps the bundle's permissions, links and signature, as Finder would.
                string unzipped = Path.Combine(work, "app");
                await Run("/usr/bin/ditto", "-x", "-k", zipPath, unzipped).ConfigureAwait(false);
                string newApp = Path.Combine(unzipped, "GreekReFlow.app");
                if (!Directory.Exists(newApp)) throw new InvalidDataException(L.UpdateErrorNoApp);

                // Swap: the old app aside, the new one in its place; back again if that fails.
                string old = Path.Combine(work, "GreekReFlow-old.app");
                await Run("/bin/mv", app, old).ConfigureAwait(false);
                try
                {
                    await Run("/usr/bin/ditto", newApp, app).ConfigureAwait(false);
                }
                catch
                {
                    if (Directory.Exists(app)) Directory.Delete(app, true);
                    await Run("/bin/mv", old, app).ConfigureAwait(false);
                    throw;
                }
            }
            catch (OperationCanceledException) when (limit.IsCancellationRequested)
            {
                throw new TimeoutException(L.UpdateErrorTimeout);
            }
            finally
            {
                // The old app is only deleted here, after the new one is in place.
                try { Directory.Delete(work, true); } catch { /* the system cleans its temp folder */ }
            }
        }

        /// <summary>Opens the (new) app a moment after this one quits.</summary>
        public static void StartNewVersion()
        {
            string? app = AppBundle;
            if (app == null) return;
            ProcessStartInfo start = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add("sleep 1; /usr/bin/open -n \"$0\" --args " + UpdatedArgument);
            start.ArgumentList.Add(app);
            Process.Start(start)?.Dispose();
        }

        private static async Task Run(string program, params string[] arguments)
        {
            ProcessStartInfo start = new ProcessStartInfo(program) { UseShellExecute = false, RedirectStandardError = true };
            foreach (string argument in arguments) start.ArgumentList.Add(argument);
            using Process process = Process.Start(start) ?? throw new IOException(program);
            string error = await process.StandardError.ReadToEndAsync().ConfigureAwait(false);
            await process.WaitForExitAsync().ConfigureAwait(false);
            if (process.ExitCode != 0) throw new IOException($"{Path.GetFileName(program)}: {error.Trim()}");
        }

        private static bool CanWrite(string folder)
        {
            string probe = Path.Combine(folder, ".greekreflow-write-test");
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

        private static HttpClient NewClient(TimeSpan timeout)
        {
            HttpClient client = new HttpClient { Timeout = timeout };
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"GreekReFlow/{Current}");
            return client;
        }

        private static string ExpectedHash(string checksums, string fileName)
        {
            foreach (string line in checksums.Split('\n'))
            {
                string[] parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && parts[1].TrimStart('*') == fileName && parts[0].Length == 64)
                    return parts[0].ToLowerInvariant();
            }
            throw new InvalidDataException(L.UpdateErrorDamaged);
        }

        private static string Hash(string path)
        {
            using FileStream file = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
        }

        private static Version Normalize(Version v) => new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
    }
}
