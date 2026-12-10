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

        /// <summary>특제품(이종머지 결과물, 체인 R)은 다시 머지하지 않는다 (12-09).</summary>
        Special,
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
            _recipes = () => db.Recipes;
        }

        private Func<RecipeTable> _recipes = () => null;

        /// <summary>이종머지 레시피 (12-09). null 이면 이종머지 없음. db 생성자는 db.Recipes 를 따라간다.</summary>
        public RecipeTable Recipes
        {
            get => _recipes();
            set => _recipes = () => value;
        }

        /// <summary>두 아이템이 이종머지 레시피 짝이다 (끄는 중 짝 표시용).</summary>
        public bool IsRecipePair(ItemRef a, ItemRef b) => Recipes?.Find(a, b) != null;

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
            if (RecipeTable.IsSpecial(next)) return next; // 이종머지 결과물에는 머지 행운을 쓰지 않는다 (기획 초안)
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
            if (BoardRewards.IsReward(dragged) || BoardRewards.IsReward(target)) // 12-10 탭해서 받는 조각 · 12-11 같은 조각끼리는 머지
                return BoardRewards.TryMerge(dragged.Item, target.Item, out result) ? MergeBlockReason.None : MergeBlockReason.Invalid;

            var a = dragged.Item;
            var b = target.Item;
            if (RecipeTable.IsSpecial(a) || RecipeTable.IsSpecial(b)) return MergeBlockReason.Special;
            if (!string.Equals(a.ChainId, b.ChainId, StringComparison.Ordinal))
            {
                // 이종머지 (12-09): 레시피 표에 있는 조합이면 특제품 1개
                var recipe = Recipes?.Find(a, b);
                if (recipe == null) return MergeBlockReason.DifferentChain;
                result = recipe.Out;
                return MergeBlockReason.None;
            }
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

        /// <summary>생산기 조각 2개 → 생산기 (12-10 가십하버식 조립). Result 는 생산기.</summary>
        public bool IsAssembly => Result != null && Result.IsGenerator;

        /// <summary>이종머지 (서로 다른 체인 2개 → 특제품, 12-09).</summary>
        public bool IsCross => Target != null && Target.IsItem && !string.Equals(Dragged.Item.ChainId, Target.Item.ChainId, StringComparison.Ordinal);

        /// <summary>머지 행운(M7 merge_luck)으로 한 단계 더 올라갔다.</summary>
        public bool Lucky => !IsCross && !IsAssembly && Result.Item.Tier > Source.Tier + 1;

        public override string ToString() => IsAssembly ? $"assemble {Result.GenId} @({Cell.x},{Cell.y})" : IsCross
            ? $"cross {Source}+{Target.Item} @({Cell.x},{Cell.y}) → {Result.Item}"
            : $"merge {Source}×2 @({Cell.x},{Cell.y}) → {Result.Item}";
    }
}
