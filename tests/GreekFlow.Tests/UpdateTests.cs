using System.Text.Json;
using GreekFlow.Core.Updates;

namespace GreekFlow.Tests;

/// <summary>Which releases are offered as updates. No network: GitHub's answers are made up here.</summary>
public class ReleaseFeedTests
{
    [Fact]
    public void OnlyTheVersionsSinceYoursAreShown()
    {
        string notes = "**Greek typing.** Intro.\n\n### Λήψη\n1. Download it.\n\n### Τι νέο στην 1.3.0\n- Ελληνικά παντού.\n\n"
            + "### What's new in 1.2.5\n- A fix.\n\n### What's new in 1.2.4\n- Old news.\n\n### Safe to run\nPrivate.\n\n### SHA-256\n```\nabc\n```";
        string shown = ReleaseFeed.CleanNotes(ReleaseFeed.NewSince(notes, new Version(1, 2, 4, 0)));
        Assert.Equal("Τι νέο στην 1.3.0\n• Ελληνικά παντού.\n\nWhat's new in 1.2.5\n• A fix.", shown);
    }

    [Fact]
    public void NotesWithoutVersionSectionsAreKeptWhole()
    {
        Assert.Equal("Just a fix.", ReleaseFeed.CleanNotes(ReleaseFeed.NewSince("Just a fix.", new Version(1, 2, 4))));
    }

    private const string Prefix = "https://github.com/Joji228/GreekReFlow/releases/download/";
    private static readonly Version Current = new Version(1, 2, 4, 0);

    private static string Release(string tag = "v1.3.0", bool draft = false, bool prerelease = false, bool zip = true, bool sums = true,
        string prefix = Prefix, string body = "### What's new in 1.3.0\\n\\n- **Greek** menus\\n\\n### SHA-256\\n```\\nabc  GreekReFlow-win-x64.zip\\n```")
    {
        List<string> assets = new List<string>();
        if (zip) assets.Add($"{{\"name\":\"GreekReFlow-win-x64.zip\",\"browser_download_url\":\"{prefix}{tag}/GreekReFlow-win-x64.zip\"}}");
        if (sums) assets.Add($"{{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\"{prefix}{tag}/SHA256SUMS.txt\"}}");
        return $"{{\"tag_name\":\"{tag}\",\"draft\":{(draft ? "true" : "false")},\"prerelease\":{(prerelease ? "true" : "false")}," +
               $"\"html_url\":\"https://github.com/Joji228/GreekReFlow/releases/tag/{tag}\",\"body\":\"{body}\",\"assets\":[{string.Join(",", assets)}]}}";
    }

    private static ReleaseInfo? Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return ReleaseFeed.Read(document.RootElement, Current, Prefix);
    }

    [Fact]
    public void ANewerStableReleaseIsOffered()
    {
        ReleaseInfo? release = Read(Release());
        Assert.NotNull(release);
        Assert.Equal(new Version(1, 3, 0), release!.Version);
        Assert.EndsWith("/v1.3.0/GreekReFlow-win-x64.zip", release.ZipUrl);
        Assert.EndsWith("/v1.3.0/SHA256SUMS.txt", release.ChecksumsUrl);
        Assert.Equal("What's new in 1.3.0\n\n• Greek menus", release.Notes); // no Markdown, no checksums
    }

    [Fact]
    public void MacsGetTheirOwnZip()
    {
        string json = Release("v1.4.0").Replace("\"assets\":[",
            $"\"assets\":[{{\"name\":\"GreekReFlow-1.4.0-mac-arm64.zip\",\"browser_download_url\":\"{Prefix}v1.4.0/GreekReFlow-1.4.0-mac-arm64.zip\"}},");
        using JsonDocument document = JsonDocument.Parse(json);
        Assert.EndsWith("/v1.4.0/GreekReFlow-1.4.0-mac-arm64.zip", ReleaseFeed.Read(document.RootElement, Current, Prefix, "mac-arm64")!.ZipUrl);
        // An Intel Mac finds no zip of its own, so nothing is offered (never the Windows one).
        Assert.Null(ReleaseFeed.Read(document.RootElement, Current, Prefix, "mac-x64"));
    }

    [Theory]
    [InlineData("v1.2.4")]          // the same version
    [InlineData("v1.2.3")]          // older
    [InlineData("v1.3.0-beta")]     // a test build
    [InlineData("test-branch")]
    [InlineData("v1.3")]
    public void OnlyNewerStableVersionsCount(string tag) => Assert.Null(Read(Release(tag)));

    [Fact]
    public void DraftsAndPreReleasesAreIgnored()
    {
        Assert.Null(Read(Release(draft: true)));
        Assert.Null(Read(Release(prerelease: true)));
    }

    [Fact]
    public void FilesMustBeThereAndBeTheProjectsOwn()
    {
        Assert.Null(Read(Release(zip: false)));   // still being built
        Assert.Null(Read(Release(sums: false)));
        Assert.Null(Read(Release(prefix: "https://example.com/releases/download/")));
        Assert.Null(Read("{\"message\":\"Not Found\"}"));
    }

    [Fact]
    public void TheZipNamedWithItsVersionIsPreferred()
    {
        // From 1.3.3 a release has both: GreekReFlow-1.3.3-win-x64.zip for people, GreekReFlow-win-x64.zip for 1.3.2 and earlier.
        string json = Release("v1.3.3").Replace("\"assets\":[",
            $"\"assets\":[{{\"name\":\"GreekReFlow-1.3.3-win-x64.zip\",\"browser_download_url\":\"{Prefix}v1.3.3/GreekReFlow-1.3.3-win-x64.zip\"}},");
        Assert.EndsWith("/v1.3.3/GreekReFlow-1.3.3-win-x64.zip", Read(json)!.ZipUrl);
        Assert.EndsWith("/v1.3.3/GreekReFlow-win-x64.zip", Read(Release("v1.3.3"))!.ZipUrl); // only the old name: still found
    }

    [Theory]
    [InlineData("GreekReFlow-1.3.3.exe", true)]
    [InlineData("greekreflow-10.0.12.EXE", true)]
    [InlineData("GreekReFlow.exe", false)]
    [InlineData("GreekReFlow-1.3.3 (1).exe", false)]
    [InlineData("MyTyping.exe", false)]
    [InlineData("GreekReFlow-1.3.exe", false)]
    public void OnlyAnExeNamedWithItsVersionIsRenamedOnUpdate(string name, bool versioned) =>
        Assert.Equal(versioned, ReleaseFeed.IsVersionedExeName(name));

    [Fact]
    public void VersionedNames()
    {
        Assert.Equal("GreekReFlow-1.3.3-win-x64.zip", ReleaseFeed.VersionedZipName(new Version(1, 3, 3, 0)));
        Assert.Equal("GreekReFlow-1.4.0.exe", ReleaseFeed.VersionedExeName(new Version(1, 4)));
    }
}

public class UpdateScheduleTests
{
    [Fact]
    public void ALastCheckInTheFutureCountsAsNever()
    {
        TimeZoneInfo athens = UpdateSchedule.Athens!;
        DateTimeOffset now = new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);  // 11:00 in Athens
        DateTimeOffset wrongClock = now.AddYears(1);                                     // saved when the clock was a year ahead
        Assert.True(UpdateSchedule.IsDue(now, wrongClock, athens));
        Assert.Equal(now, UpdateSchedule.NextCheck(now, wrongClock, athens));
    }

    private static readonly TimeZoneInfo Athens = UpdateSchedule.Athens ?? throw new InvalidOperationException("No Athens time zone");

    private static DateTimeOffset Utc(int month, int day, int hour, int minute = 0) => new DateTimeOffset(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public void TenInAthensIsSevenUtcInSummerAndEightInWinter()
    {
        // Summer (UTC+3): due from 07:00 UTC.
        Assert.False(UpdateSchedule.IsDue(Utc(7, 1, 6, 59), null, Athens));
        Assert.True(UpdateSchedule.IsDue(Utc(7, 1, 7, 0), null, Athens));
        // Winter (UTC+2): due from 08:00 UTC.
        Assert.False(UpdateSchedule.IsDue(Utc(12, 14, 7, 59), null, Athens));
        Assert.True(UpdateSchedule.IsDue(Utc(12, 14, 8, 0), null, Athens));
    }

    [Fact]
    public void OnceADay()
    {
        DateTimeOffset checkedAt = Utc(12, 14, 8, 5);
        Assert.False(UpdateSchedule.IsDue(Utc(12, 14, 20, 0), checkedAt, Athens)); // later that day
        Assert.False(UpdateSchedule.IsDue(Utc(12, 15, 7, 0), checkedAt, Athens));  // next morning, before 10:00
        Assert.True(UpdateSchedule.IsDue(Utc(12, 15, 8, 0), checkedAt, Athens));    // next day at 10:00
    }

    [Fact]
    public void MissedTenOClockIsMadeUpLaterThatDayOnly()
    {
        DateTimeOffset checkedYesterday = Utc(12, 13, 8, 1);
        // The PC was off at 10:00 on the 14th: started at 15:00, the check happens then.
        Assert.True(UpdateSchedule.IsDue(Utc(12, 14, 13, 0), checkedYesterday, Athens));
        // Off all day on the 14th, started at 09:00 on the 15th: wait for 10:00, not a catch-up check.
        Assert.False(UpdateSchedule.IsDue(Utc(12, 15, 7, 0), checkedYesterday, Athens));
    }

    [Fact]
    public void NextCheckIsTodayOrTomorrowAtTen()
    {
        Assert.Equal(Utc(12, 14, 8, 0), UpdateSchedule.NextCheck(Utc(12, 14, 6, 0), null, Athens));
        Assert.Equal(Utc(12, 15, 8, 0), UpdateSchedule.NextCheck(Utc(12, 14, 9, 0), Utc(12, 14, 8, 30), Athens));
        // Across the change to summer time (29 March 2026): 10:00 the next day is 07:00 UTC.
        Assert.Equal(Utc(3, 29, 7, 0), UpdateSchedule.NextCheck(Utc(3, 28, 12, 0), Utc(3, 28, 8, 0), Athens));
    }
}
