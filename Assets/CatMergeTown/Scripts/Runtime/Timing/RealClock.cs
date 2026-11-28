using System;

namespace CatMergeTown.Timing
{
    /// <summary>기기 시계 (실제 시간). 앱이 꺼져 있던 시간도 포함해야 하므로 UTC 벽시계를 쓴다 (메커닉 M4).</summary>
    public interface IRealClock
    {
        /// <summary>Unix epoch 기준 초 (UTC).</summary>
        double UtcNowSeconds { get; }
    }

    public sealed class SystemRealClock : IRealClock
    {
        public double UtcNowSeconds => TimeUnits.ToUnixSeconds(DateTime.UtcNow);
    }

    public static class TimeUnits
    {
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static double ToUnixSeconds(DateTime utc)
        {
            return (utc.ToUniversalTime() - Epoch).TotalSeconds;
        }

        public static DateTime FromUnixSeconds(double seconds)
        {
            return Epoch.AddSeconds(seconds);
        }
    }
}
