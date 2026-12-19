using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Updates
{
    /// <summary>A newer release: its version, what changed, its page and its two files.</summary>
    public sealed record ReleaseInfo(Version Version, string Notes, string PageUrl, string ZipUrl, string ChecksumsUrl);

    /// <summary>
    /// Reads GitHub's description of a release and decides whether it is an update to offer. Only official,
    /// stable releases count: drafts, pre-releases and anything not tagged like v1.2.3 are ignored, and so is a
    /// release whose files are missing or are not the project's own.
    /// </summary>
    public static partial class ReleaseFeed
    {
        /// <summary>The zip with a fixed name, which 1.3.2 and earlier look for: every release keeps it for them.</summary>
        public const string ZipName = "GreekReFlow-win-x64.zip";
        public const string ChecksumsName = "SHA256SUMS.txt";

        /// <summary>The zip people download, named with its version: GreekReFlow-1.3.3-win-x64.zip.</summary>
        public static string VersionedZipName(Version version, string platform = "win-x64") => $"GreekReFlow-{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}-{platform}.zip";

        /// <summary>The exe in it, named with its version too: GreekReFlow-1.3.3.exe.</summary>
        public static string VersionedExeName(Version version) => $"GreekReFlow-{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}.exe";

        /// <summary>Whether a file name is a versioned exe ("GreekReFlow-1.3.3.exe"), as opposed to "GreekReFlow.exe" or a name of the user's own.</summary>
        public static bool IsVersionedExeName(string fileName) => VersionedExe().IsMatch(fileName);

        /// <param name="release">One release, as GitHub's API gives it (…/releases/latest).</param>
        /// <param name="current">The version running now.</param>
        /// <param name="downloadPrefix">Where the project's own release files are, e.g. https://github.com/owner/repo/releases/download/.</param>
        /// <param name="platform">Whose zip to look for: "win-x64" (also the unversioned GreekReFlow-win-x64.zip), or "mac-arm64" / "mac-x64".</param>
        /// <returns>The release, if it is a stable one newer than <paramref name="current"/> with both files; otherwise null.</returns>
        public static ReleaseInfo? Read(JsonElement release, Version current, string downloadPrefix, string platform = "win-x64")
        {
            if (release.ValueKind != JsonValueKind.Object) return null;
            if (Flag(release, "draft") || Flag(release, "prerelease")) return null;

            string tag = Text(release, "tag_name") ?? "";
            System.Text.RegularExpressions.Match match = StableTag().Match(tag);
            if (!match.Success) return null;
            Version version = new Version(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value));
            if (version <= Normalize(current)) return null;

            string? zip = null, versionedZip = null, checksums = null;
            string versionedName = VersionedZipName(version, platform);
            string? plainName = platform == "win-x64" ? ZipName : null;
            if (release.TryGetProperty("assets", out JsonElement assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement asset in assets.EnumerateArray())
                {
                    string? name = Text(asset, "name");
                    string? url = Text(asset, "browser_download_url");
                    // Only files attached to this project's own releases.
                    if (url == null || !url.StartsWith(downloadPrefix, StringComparison.Ordinal)) continue;
                    if (name == plainName) zip = url;
                    else if (name == versionedName) versionedZip = url;
                    else if (name == ChecksumsName) checksums = url;
                }
            }

            // Right after a release is published its files are still being built: offer it later.
            zip = versionedZip ?? zip;
            if (zip == null || checksums == null) return null;
            return new ReleaseInfo(version, CleanNotes(NewSince(Text(release, "body") ?? "", current)), Text(release, "html_url") ?? "", zip, checksums);
        }

        /// <summary>
        /// Only the "What's new in X" / "Τι νέο στην X" sections for versions newer than <paramref name="current"/>,
        /// newest first as written: someone on 1.2.4 sees what 1.3.0 brings, not the download steps or every
        /// older version. Notes with no such sections are kept whole.
        /// </summary>
        public static string NewSince(string markdown, Version current)
        {
            string[] lines = markdown.Replace("\r\n", "\n").Split('\n');
            StringBuilder kept = new StringBuilder();
            bool any = false, keeping = false;
            foreach (string line in lines)
            {
                bool heading = Heading().IsMatch(line);
                if (heading)
                {
                    System.Text.RegularExpressions.Match whatsNew = WhatsNew().Match(line);
                    any |= whatsNew.Success;
                    keeping = whatsNew.Success && Version.TryParse(whatsNew.Groups[1].Value, out Version? v)
                        && Normalize(v) > Normalize(current);
                }
                if (keeping) kept.Append(line).Append('\n');
            }
            return any ? kept.ToString() : markdown;
        }

        /// <summary>The release notes as plain text: no Markdown marks, and without the checksums at the end.</summary>
        public static string CleanNotes(string markdown)
        {
            StringBuilder text = new StringBuilder();
            foreach (string raw in markdown.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.TrimStart().StartsWith("### SHA-256", StringComparison.OrdinalIgnoreCase)) break; // the checksums follow
                if (line.StartsWith("```", StringComparison.Ordinal)) continue;
                line = Heading().Replace(line, "");
                line = Bullet().Replace(line, "• ");
                line = Link().Replace(line, "$1");
                line = line.Replace("**", "").Replace("__", "").Replace("`", "");
                if (line.Length == 0 && (text.Length == 0 || text.ToString().EndsWith("\n\n", StringComparison.Ordinal))) continue;
                text.Append(line).Append('\n');
            }
            return text.ToString().Trim();
        }

        // 1.2.4.0 and "v1.2.4" compare equal.
        private static Version Normalize(Version v) => new Version(v.Major, v.Minor, Math.Max(v.Build, 0));

        private static bool Flag(JsonElement element, string name) =>
            element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;

        private static string? Text(JsonElement element, string name) =>
            element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        [GeneratedRegex(@"^[vV]?(\d{1,4})\.(\d{1,4})\.(\d{1,4})$")]
        private static partial Regex StableTag();

        [GeneratedRegex(@"^GreekReFlow-\d{1,4}\.\d{1,4}\.\d{1,4}\.exe$", RegexOptions.IgnoreCase)]
        private static partial Regex VersionedExe();

        [GeneratedRegex(@"^\s{0,3}#{1,6}\s+")]
        private static partial Regex Heading();

        [GeneratedRegex(@"^\s{0,3}#{1,6}\s+(?:What's new in|Τι νέο στην?|Τι νέο στο)\s+v?(\d{1,4}\.\d{1,4}(?:\.\d{1,4})?)", RegexOptions.IgnoreCase)]
        private static partial Regex WhatsNew();

        [GeneratedRegex(@"^\s*[-*+]\s+")]
        private static partial Regex Bullet();

        [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")]
        private static partial Regex Link();
    }
}
