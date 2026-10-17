using System;
using UnityEngine;

namespace IdleRpg
{
    public readonly struct OfflineRewardResult
    {
        public readonly int seconds;
        public readonly int gold;
        public readonly int wood;

        public OfflineRewardResult(int seconds, int gold, int wood)
        {
            this.seconds = seconds;
            this.gold = gold;
            this.wood = wood;
        }

        public bool IsEmpty => gold <= 0 && wood <= 0;
    }

    /// <summary>마지막 접속 시각으로 방치 보상을 계산한다. 상태 변경은 하지 않는다.</summary>
    public static class OfflineReward
    {
        public static OfflineRewardResult Calculate(IdleSaveData save, IdleBalanceConfig balance)
        {
            if (save.lastSeenUtcTicks <= 0) return default;

            double away = (DateTime.UtcNow.Ticks - save.lastSeenUtcTicks) / (double)TimeSpan.TicksPerSecond;
            int seconds = Mathf.Clamp((int)away, 0, balance.offlineCapSeconds);
            int minutes = seconds / 60;
            // 스테이지가 오를수록 방치 보상도 조금씩 증가
            float stageScale = 1f + (save.stage - 1) * 0.1f;
            int gold = Mathf.RoundToInt(minutes * balance.offlineGoldPerMinute * stageScale);
            int wood = minutes * balance.offlineWoodPerMinute;
            return new OfflineRewardResult(seconds, gold, wood);
        }
    }
}
