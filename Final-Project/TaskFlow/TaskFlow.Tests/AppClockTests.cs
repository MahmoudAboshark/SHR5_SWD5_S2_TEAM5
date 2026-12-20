using Xunit;

namespace TaskFlow.Tests
{
    public class AppClockTests
    {
        [Fact]
        public void Now_IsCairoTime_NotServerLocalTime()
        {
            AppClock.Configure("Africa/Cairo");
            var cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
            var expected = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, cairo);
            Assert.True(Math.Abs((AppClock.Now - expected).TotalSeconds) < 5);
            Assert.Equal(AppClock.Now.Date, AppClock.Today);
        }
    }
}
