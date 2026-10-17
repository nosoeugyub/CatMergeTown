using System;
using UnityEngine;

namespace IdleRpg
{
    public readonly struct OfflineRewardResult
    {
        public readonly int seconds;
        public readonly long gold;

        public OfflineRewardResult(int seconds, long gold)
        {
            this.seconds = seconds;
            this.gold = gold;
        }

        public bool IsEmpty => gold <= 0;
    }

    /// <summary>마지막 접속 시각으로 방치 보상을 계산한다. 상태 변경은 하지 않는다.</summary>
    public static class OfflineReward
    {
        public static OfflineRewardResult Calculate(IdleSaveData save, IdleBalanceConfig balance)
        {
            if (save.lastSeenUtcTicks <= 0) return default;

            double away = (DateTime.UtcNow.Ticks - save.lastSeenUtcTicks) / (double)TimeSpan.TicksPerSecond;
            int seconds = Mathf.Clamp((int)away, 0, balance.offlineCapSeconds);
            if (seconds < 60) return default;
            // 현재 스테이지에서 분당 N마리 처치했다고 가정
            float kills = seconds / 60f * balance.offlineKillsPerMinute;
            long gold = (long)(kills * balance.GoldPerKill(save.stage));
            return new OfflineRewardResult(seconds, gold);
        }
    }
}
