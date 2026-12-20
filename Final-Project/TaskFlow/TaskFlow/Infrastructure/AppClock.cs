namespace TaskFlow
{
    /// <summary>
    /// The app's "local" time. Hosting servers often run on a different time zone (or UTC), which made
    /// every displayed time and the attendance windows wrong by an hour or more. Everything that used
    /// DateTime.Now / DateTime.Today now goes through here. Zone comes from App:TimeZone (default Africa/Cairo).
    /// </summary>
    public static class AppClock
    {
        private static TimeZoneInfo _zone = Resolve("Africa/Cairo");

        public static void Configure(string? zoneId)
        {
            if (!string.IsNullOrWhiteSpace(zoneId)) _zone = Resolve(zoneId);
        }

        public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _zone);
        public static DateTime Today => Now.Date;

        private static TimeZoneInfo Resolve(string id)
        {
            foreach (var candidate in new[] { id, "Egypt Standard Time" })
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(candidate); } catch { }
            }
            return TimeZoneInfo.Local;
        }
    }
}
