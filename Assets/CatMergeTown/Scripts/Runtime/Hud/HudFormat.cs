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

        /// <summary>에너지 숫자 "현재/상한" (12-11). 아이템·보상으로 상한을 넘으면 현재 값을 초록으로 — 그동안 자연 회복은 멈춘다.</summary>
        public static string EnergyCount(EnergyService energy)
        {
            if (energy == null) return "-";
            int cur = Math.Max(0, energy.Current);
            string c = cur > energy.Max ? $"<color={EnergyOverMaxColor}>{cur}</color>" : cur.ToString();
            return $"{c}/{energy.Max}";
        }

        public const string EnergyOverMaxColor = "#2E9E3E";

        public static string Gold(int amount) => Math.Max(0, amount).ToString();

        /// <summary>요구 수량 표기 "보드 개수/요구 개수" (보드 개수는 요구 개수에서 자른다).</summary>
        /// <summary>
        /// 주문 카드 보상 표기 (T-087): 12-11 아트 A17 — 글자 대신 아이콘 + 숫자 "[코인]10  [번개]2" (UI 규칙 1).
        /// </summary>
        public static string OrderReward(int gold, int energy)
        {
            var text = CurrencyIcons.CoinAmount(Math.Max(0, gold));
            return energy > 0 ? $"{text}  {CurrencyIcons.EnergyAmount(energy)}" : text;
        }

        public static string ReqCount(int onBoard, int required) => $"{Math.Min(Math.Max(0, onBoard), required)}/{required}";
    }
}
