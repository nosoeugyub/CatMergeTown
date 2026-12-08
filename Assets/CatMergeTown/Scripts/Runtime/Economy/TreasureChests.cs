using System;
using CatMergeTown.Common;
using CatMergeTown.Generators;
using UnityEngine;

namespace CatMergeTown.Economy
{
    /// <summary>보물상자 등급 (4차, 12-08).</summary>
    public enum ChestGrade
    {
        Wood,
        Silver,
        Gold,
    }

    /// <summary>상자를 연 결과 (생산기 조각 · 다이아).</summary>
    public readonly struct ChestReward
    {
        public readonly ChestGrade Grade;
        public readonly string Source;
        public readonly int Pieces;
        public readonly int Diamonds;

        public ChestReward(ChestGrade grade, string source, int pieces, int diamonds)
        {
            Grade = grade;
            Source = source;
            Pieces = pieces;
            Diamonds = diamonds;
        }

        public string GradeName => Grade == ChestGrade.Gold ? "금 상자" : Grade == ChestGrade.Silver ? "은 상자" : "나무 상자";

        /// <summary>안내 문구 (예: "은 상자: 생산기 조각 +3 · 다이아 +1").</summary>
        public string Message => Diamonds > 0 ? $"{GradeName}: 생산기 조각 +{Pieces} · 다이아 +{Diamonds}" : $"{GradeName}: 생산기 조각 +{Pieces}";
    }

    /// <summary>
    /// 보물상자 (4차, 12-08 확정 기획). 받으면 바로 열리고 보드에 놓지 않는다. 생산기 조각은 재료 보관함(Materials)에 쌓인다.
    /// 등급: 나무(조각 1) · 은(조각 2~3, 다이아 1) · 금(조각 4~6, 다이아 2).
    /// 받는 곳: 이야기 주문 마지막(나무), 증강 건물 수리(나무), 마을 완료(은), 랜덤 주문 5번마다(나무) — 마을당 조각 5~6개.
    /// 12-08 봇 측정: 마지막 주문 은·마을 완료 금이면 마을당 조각 10개라 마을 1에서 Lv4 가 되고 마을 3 이 15.3 → 11.5분으로 빨라져 한 단계씩 낮췄다.
    /// 금 상자는 출석 7일째·이벤트용으로 아낀다. 일일 보상·광고 상자는 다음 단계.
    /// </summary>
    public static class TreasureChests
    {
        public const string RandomOrderCountKey = "cmt.chest.random_orders";

        /// <summary>랜덤 주문 몇 번마다 나무 상자를 주는가.</summary>
        public const int RandomOrdersPerChest = 5;

        public const string SourceStoryEnd = "story_end";
        public const string SourceAugmentHome = "augment_home";
        public const string SourceVillageComplete = "village_complete";
        public const string SourceRandomOrders = "random_orders";

        /// <summary>상자 판정 난수. 테스트에서는 시드를 고정한다.</summary>
        public static IRandomSource Random = new SeededRandom();

        /// <summary>상자가 열렸다 (화면 안내용).</summary>
        public static event Action<ChestReward> Opened;

        private static int? _memoryRandomCount;

        /// <summary>등급별 내용물을 정한다 (지급하지 않는다).</summary>
        public static ChestReward Roll(ChestGrade grade, string source) => Roll(grade, source, Random);

        /// <summary>난수를 지정해 내용물을 정한다 (자동 플레이 봇용).</summary>
        public static ChestReward Roll(ChestGrade grade, string source, IRandomSource rng)
        {
            rng = rng ?? Random;
            switch (grade)
            {
                case ChestGrade.Gold: return new ChestReward(grade, source, 4 + rng.Next(3), 2);
                case ChestGrade.Silver: return new ChestReward(grade, source, 2 + rng.Next(2), 1);
                default: return new ChestReward(grade, source, 1, 0);
            }
        }

        /// <summary>상자를 바로 열어 지급한다: 조각 → 재료 보관함, 다이아 → 다이아.</summary>
        public static ChestReward Grant(ChestGrade grade, string source)
        {
            var r = Roll(grade, source);
            Materials.Add(GeneratorLevels.PieceMaterialId, r.Pieces);
            Diamonds.Add(r.Diamonds);
            Opened?.Invoke(r);
            return r;
        }

        /// <summary>랜덤 주문 완료를 센다. 5번째마다 나무 상자를 열고 true.</summary>
        public static bool OnRandomOrderCompleted()
        {
            int n = RandomOrderCount + 1;
            bool chest = n >= RandomOrdersPerChest;
            RandomOrderCount = chest ? 0 : n;
            if (chest) Grant(ChestGrade.Wood, SourceRandomOrders);
            return chest;
        }

        /// <summary>다음 상자까지 센 랜덤 주문 수 (기기 저장, 에디터 테스트는 메모리).</summary>
        public static int RandomOrderCount
        {
            get => Application.isPlaying ? PlayerPrefs.GetInt(RandomOrderCountKey, 0) : _memoryRandomCount ?? 0;
            set
            {
                if (Application.isPlaying)
                {
                    PlayerPrefs.SetInt(RandomOrderCountKey, Math.Max(0, value));
                    PlayerPrefs.Save();
                }
                else _memoryRandomCount = Math.Max(0, value);
            }
        }

        /// <summary>테스트용: 카운터를 비우고 난수를 고정한다.</summary>
        public static void ResetForTests(int seed = 1)
        {
            _memoryRandomCount = null;
            Random = new SeededRandom(seed);
        }
    }
}
