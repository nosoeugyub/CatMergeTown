using System;
using CatMergeTown.Energy;

namespace CatMergeTown.Hud
{
    /// <summary>HUD·주문 패널·생산기 표시 글자 (순수 함수 → 테스트).</summary>
    public static class HudFormat
    {
        /// <summary>남은 시간 m:ss (게임 초, 올림). 생산기·에너지 공통.</summary>
        public static string Time(double seconds)
        {
            int total = (int)Math.Ceiling(Math.Max(0d, seconds));
            return $"{total / 60}:{total % 60:00}";
        }

        /// <summary>
        /// 다음 에너지 회복까지 남은 시간. 상한 이상이면 자연 회복이 멈춰 있으므로 빈 문자열 (M4 "상한 이상일 때 일시정지").
        /// </summary>
        public static string EnergyTimer(EnergyService energy)
        {
            if (energy == null || energy.IsRegenPaused) return "";
            return Time(energy.SecondsUntilNextRegen);
        }

        public static string Gold(int amount) => Math.Max(0, amount).ToString();

        /// <summary>복구율 표기 (0~100 로 자른다).</summary>
        public static string RestorePct(int pct) => $"{ClampPct(pct)}%";

        /// <summary>복구율 바 채움 (0~1).</summary>
        public static float RestoreFill(int pct) => ClampPct(pct) / 100f;

        /// <summary>요구 수량 표기 "보드 개수/요구 개수" (보드 개수는 요구 개수에서 자른다).</summary>
        /// <summary>주문 카드 보상 표기 (T-087): "골드 +10" / 에너지도 있으면 "골드 +10 에너지 +2".</summary>
        public static string OrderReward(int gold, int energy)
        {
            var text = $"골드 +{Math.Max(0, gold)}";
            return energy > 0 ? $"{text} 에너지 +{energy}" : text;
        }

        public static string ReqCount(int onBoard, int required) => $"{Math.Min(Math.Max(0, onBoard), required)}/{required}";

        private static int ClampPct(int pct) => Math.Max(0, Math.Min(100, pct));
    }
}
