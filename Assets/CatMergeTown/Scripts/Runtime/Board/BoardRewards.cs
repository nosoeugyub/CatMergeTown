using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 보드 보상 조각 (12-10 가십하버식 시작 보드: 상자 속 코인·에너지 수집 아이템).
    /// items.csv 에 없는 예약 체인으로 표기한다 — "$E:1" = 에너지 1단계, "$G:2" = 코인 2단계.
    /// 12-11: 가십하버처럼 같은 조각끼리 머지된다. 합치면 더 커진다 (에너지 2 + 2 → 6, 가십하버 2601~2605 비율).
    /// 탭하면 보드에서 사라지고 그 단계 값만큼 받는다. 주문에는 쓰이지 않는다. 그림은 상단 HUD 의 코인·에너지 아이콘을 쓴다.
    /// </summary>
    public static class BoardRewards
    {
        public const string EnergyChain = "$E";
        public const string GoldChain = "$G";

        /// <summary>단계별 받는 양 (12-11, 가십하버 에너지 2·6·15·40·100 / 코인 2·6·14·30·62).</summary>
        public static readonly int[] EnergyValues = { 2, 6, 15, 40, 100 };
        public static readonly int[] GoldValues = { 2, 6, 14, 30, 62 };

        public static int MaxTier(string chainId) => chainId == EnergyChain ? EnergyValues.Length : chainId == GoldChain ? GoldValues.Length : 0;

        public static bool IsReward(ItemRef item) => item.Tier > 0 && item.Tier <= MaxTier(item.ChainId);

        /// <summary>이 조각을 탭하면 받는 양.</summary>
        public static int Value(ItemRef item) =>
            !IsReward(item) ? 0 : (IsEnergy(item) ? EnergyValues : GoldValues)[item.Tier - 1];

        /// <summary>두 보상 조각을 머지할 수 있으면 다음 단계 (같은 종류·같은 단계·마지막 단계 아님).</summary>
        public static bool TryMerge(ItemRef a, ItemRef b, out ItemRef result)
        {
            result = default;
            if (!IsReward(a) || !IsReward(b) || a.ChainId != b.ChainId || a.Tier != b.Tier || a.Tier >= MaxTier(a.ChainId)) return false;
            result = new ItemRef(a.ChainId, a.Tier + 1);
            return true;
        }

        public static ItemRef Energy(int tier) => new ItemRef(EnergyChain, tier);

        public static bool IsReward(BoardPiece piece) => piece != null && piece.IsItem && !piece.IsBubble && IsReward(piece.Item);

        public static bool IsEnergy(ItemRef item) => item.ChainId == EnergyChain;

        public static string Label(ItemRef item) => "+" + Value(item);

        public static string Name(ItemRef item) => (IsEnergy(item) ? "에너지" : "코인") + " +" + Value(item);

        /// <summary>칸의 보상 조각을 받는다. 보상 조각이 아니면 false.</summary>
        public static bool Collect(BoardModel board, Vector2Int cell, EnergyService energy, GoldWallet gold, out ItemRef reward)
        {
            reward = default;
            var piece = board?.Get(cell);
            if (!IsReward(piece)) return false;
            reward = piece.Item;
            board.Remove(cell);
            if (IsEnergy(reward)) energy?.Grant(Value(reward));
            else gold?.Add(Value(reward));
            return true;
        }
    }
}
