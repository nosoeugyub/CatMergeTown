using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 보드 보상 조각 (12-10 가십하버식 시작 보드: 상자 속 코인·에너지 수집 아이템).
    /// items.csv 에 없는 예약 체인으로 표기한다 — "$E:3" = 에너지 3, "$G:5" = 코인 5 (단계 칸 = 받는 양).
    /// 탭하면 보드에서 사라지고 바로 받는다. 머지·주문에는 쓰이지 않는다. 그림은 상단 HUD 의 코인·에너지 아이콘을 쓴다.
    /// </summary>
    public static class BoardRewards
    {
        public const string EnergyChain = "$E";
        public const string GoldChain = "$G";

        public static bool IsReward(ItemRef item) => item.Tier > 0 && (item.ChainId == EnergyChain || item.ChainId == GoldChain);

        public static bool IsReward(BoardPiece piece) => piece != null && piece.IsItem && !piece.IsBubble && IsReward(piece.Item);

        public static bool IsEnergy(ItemRef item) => item.ChainId == EnergyChain;

        public static string Label(ItemRef item) => "+" + item.Tier;

        public static string Name(ItemRef item) => (IsEnergy(item) ? "에너지" : "코인") + " +" + item.Tier;

        /// <summary>칸의 보상 조각을 받는다. 보상 조각이 아니면 false.</summary>
        public static bool Collect(BoardModel board, Vector2Int cell, EnergyService energy, GoldWallet gold, out ItemRef reward)
        {
            reward = default;
            var piece = board?.Get(cell);
            if (!IsReward(piece)) return false;
            reward = piece.Item;
            board.Remove(cell);
            if (IsEnergy(reward)) energy?.Grant(reward.Tier);
            else gold?.Add(reward.Tier);
            return true;
        }
    }
}
