using System;
using CatMergeTown.Common;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>머지할 수 없는 이유 (로그·테스트용).</summary>
    public enum MergeBlockReason
    {
        None,

        /// <summary>둘 중 하나가 없다 / 같은 조각이다.</summary>
        Invalid,

        /// <summary>생산기끼리, 또는 생산기와 아이템 (M2 "생산기끼리는 머지하지 않는다").</summary>
        Generator,

        /// <summary>체인이 다르다.</summary>
        DifferentChain,

        /// <summary>단계가 다르다.</summary>
        DifferentTier,

        /// <summary>체인 최고 단계 (M2 "최고 단계 아이템은 머지할 수 없다").</summary>
        MaxTier,

        /// <summary>버블에 담긴 아이템 — 터뜨려야 쓸 수 있다 (12-03).</summary>
        Bubble,
    }

    /// <summary>머지 결과 보정 (M7 효율 증강 merge_luck). 증강 서비스가 구현한다.</summary>
    public interface IMergeModifiers
    {
        /// <summary>이 체인 머지가 한 단계 더 올라갈 확률(%) — 상한 적용 후.</summary>
        float GetMergeLuckPct(string chainId);
    }

    /// <summary>
    /// 머지 판정 (M2). 같은 체인·같은 단계 아이템 2개 → 다음 단계 1개 (2 → 1).
    /// 체인 최고 단계는 items.csv 에서 읽는다 (GameDatabase.GetMaxTier) — 하드코딩하지 않는다.
    /// </summary>
    public sealed class MergeRules
    {
        private readonly Func<string, int> _maxTier;

        /// <param name="maxTierOfChain">체인 ID → 최고 단계. 0 이하면 그 체인은 머지 불가.</param>
        public MergeRules(Func<string, int> maxTierOfChain)
        {
            _maxTier = maxTierOfChain ?? throw new ArgumentNullException(nameof(maxTierOfChain));
        }

        public MergeRules(GameDatabase db)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            _maxTier = db.GetMaxTier;
        }

        public int MaxTier(string chainId) => _maxTier(chainId);

        /// <summary>머지 행운 보정 (M7 merge_luck). null 이면 항상 다음 단계.</summary>
        public IMergeModifiers Modifiers { get; set; }

        /// <summary>확률 판정 난수. 테스트에서는 시드를 고정한 SeededRandom 을 넣는다.</summary>
        public IRandomSource Random { get; set; } = new SeededRandom();

        /// <summary>
        /// 실제 머지 결과를 정한다 (BoardModel.Drop 이 머지할 때 1번 부른다).
        /// merge_luck 확률로 한 단계 더 올라간다 (next+1). 체인 최고 단계는 넘지 않는다.
        /// 행운 확률이 0 이면 난수를 쓰지 않는다.
        /// </summary>
        public ItemRef RollResult(ItemRef next)
        {
            if (Modifiers == null || next.Tier >= _maxTier(next.ChainId)) return next;
            float pct = Modifiers.GetMergeLuckPct(next.ChainId);
            return Random.RollPercent(pct) ? new ItemRef(next.ChainId, next.Tier + 1) : next;
        }

        /// <summary>dragged 를 target 위에 놓았을 때 머지되는지. 되면 result = 다음 단계 아이템.</summary>
        public bool CanMerge(BoardPiece dragged, BoardPiece target, out ItemRef result) =>
            Check(dragged, target, out result) == MergeBlockReason.None;

        public MergeBlockReason Check(BoardPiece dragged, BoardPiece target, out ItemRef result)
        {
            result = default;
            if (dragged == null || target == null || ReferenceEquals(dragged, target)) return MergeBlockReason.Invalid;
            if (!dragged.IsItem || !target.IsItem) return MergeBlockReason.Generator;
            if (dragged.IsBubble || target.IsBubble) return MergeBlockReason.Bubble;

            var a = dragged.Item;
            var b = target.Item;
            if (!string.Equals(a.ChainId, b.ChainId, StringComparison.Ordinal)) return MergeBlockReason.DifferentChain;
            if (a.Tier != b.Tier) return MergeBlockReason.DifferentTier;
            if (a.Tier >= _maxTier(a.ChainId)) return MergeBlockReason.MaxTier;

            result = new ItemRef(a.ChainId, a.Tier + 1);
            return MergeBlockReason.None;
        }
    }

    /// <summary>
    /// 머지 성공 정보. BoardModel.Merged 로 전달된다 (연출·로그·증강 효과 연결용).
    /// </summary>
    public readonly struct MergeEvent
    {
        /// <summary>끌어 온 조각이 있던 칸 (머지 후 빈칸).</summary>
        public readonly Vector2Int FromCell;

        /// <summary>놓은 칸 = 결과 아이템이 생긴 칸.</summary>
        public readonly Vector2Int Cell;

        /// <summary>끌어 온 조각 (보드에서 사라짐).</summary>
        public readonly BoardPiece Dragged;

        /// <summary>놓은 칸에 있던 조각 (보드에서 사라짐).</summary>
        public readonly BoardPiece Target;

        /// <summary>새로 생긴 다음 단계 아이템.</summary>
        public readonly BoardPiece Result;

        public MergeEvent(Vector2Int fromCell, Vector2Int cell, BoardPiece dragged, BoardPiece target, BoardPiece result)
        {
            FromCell = fromCell;
            Cell = cell;
            Dragged = dragged;
            Target = target;
            Result = result;
        }

        /// <summary>머지 재료 아이템 (체인:단계).</summary>
        public ItemRef Source => Dragged.Item;

        /// <summary>머지 행운(M7 merge_luck)으로 한 단계 더 올라갔다.</summary>
        public bool Lucky => Result.Item.Tier > Source.Tier + 1;

        public override string ToString() => $"merge {Source}×2 @({Cell.x},{Cell.y}) → {Result.Item}";
    }
}
