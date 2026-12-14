// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Updates
{
    /// <summary>
    /// When to look for a new version: once a day, at 10:00 Athens time. If the PC was off or asleep then, or
    /// the app wasn't running, the check happens at the next start or wake-up that same day. Never twice a day.
    /// Athens time comes from the time zone, so summer time is handled (10:00 is 07:00 UTC in summer, 08:00 in winter).
    /// </summary>
    public static class UpdateSchedule
    {
        public static readonly TimeSpan CheckTime = TimeSpan.FromHours(10);

        /// <summary>Athens time, from Windows' or the system's time zone list; null if neither has it.</summary>
        public static TimeZoneInfo? Athens { get; } = FindAthens();

        /// <summary>Whether a check is due now, given when the last successful one was.</summary>
        public static bool IsDue(DateTimeOffset now, DateTimeOffset? lastCheck, TimeZoneInfo zone)
        {
            // A last check "in the future" means the clock was wrong then (or is now): count it as never, or the
            // daily check would stay silent until the real date caught up with it, maybe for months.
            if (lastCheck > now) lastCheck = null;
            DateTimeOffset todaysCheck = TodaysCheck(now, zone);
            if (now < todaysCheck) return false;           // before 10:00: wait for it
            return lastCheck == null || lastCheck < todaysCheck; // not yet checked since 10:00 today
        }

        /// <summary>When the next check is due: today's 10:00 if it is still ahead and not done, otherwise tomorrow's.</summary>
        public static DateTimeOffset NextCheck(DateTimeOffset now, DateTimeOffset? lastCheck, TimeZoneInfo zone)
        {
            if (IsDue(now, lastCheck, zone)) return now;
            DateTimeOffset todaysCheck = TodaysCheck(now, zone);
            if (now < todaysCheck) return todaysCheck;
            DateTime tomorrow = TimeZoneInfo.ConvertTime(now, zone).Date.AddDays(1);
            return At(tomorrow, zone);
        }

        /// <summary>10:00 Athens time on the Athens date of <paramref name="now"/>.</summary>
        private static DateTimeOffset TodaysCheck(DateTimeOffset now, TimeZoneInfo zone) =>
            At(TimeZoneInfo.ConvertTime(now, zone).Date, zone);

        private static DateTimeOffset At(DateTime date, TimeZoneInfo zone)
        {
            DateTime local = DateTime.SpecifyKind(date + CheckTime, DateTimeKind.Unspecified);
            // 10:00 is never inside a summer-time change in Athens (those happen at 03:00 and 04:00), but be safe.
            while (zone.IsInvalidTime(local)) local = local.AddMinutes(30);
            return new DateTimeOffset(local, zone.GetUtcOffset(local));
        }

        private static TimeZoneInfo? FindAthens()
        {
            foreach (string id in new[] { "Europe/Athens", "GTB Standard Time" })
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
            return null;
        }
    }
}
