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

        /// <summary>보드에 놓을 에너지 조각 단계들 (12-11, 가십하버 에너지 상자). 빈칸이 없으면 바로 에너지로 받는다.</summary>
        public readonly int[] EnergyPieces;

        public ChestReward(ChestGrade grade, string source, int pieces, int diamonds, int[] energyPieces = null)
        {
            Grade = grade;
            Source = source;
            Pieces = pieces;
            Diamonds = diamonds;
            EnergyPieces = energyPieces ?? Array.Empty<int>();
        }

        /// <summary>에너지 조각을 다 받았을 때의 에너지 합.</summary>
        public int EnergyTotal
        {
            get
            {
                int sum = 0;
                foreach (int t in EnergyPieces) sum += CatMergeTown.Board.BoardRewards.Value(CatMergeTown.Board.BoardRewards.Energy(t));
                return sum;
            }
        }

        public string GradeName => Grade == ChestGrade.Gold ? "금 상자" : Grade == ChestGrade.Silver ? "은 상자" : "나무 상자";

        /// <summary>안내 문구 (예: "은 상자: 생산기 조각 +3 · 다이아 +1").</summary>
        public string Message =>
            $"{GradeName}: 생산기 조각 +{Pieces}" + (Diamonds > 0 ? $" · 다이아 +{Diamonds}" : "") + (EnergyPieces.Length > 0 ? $" · 에너지 조각 {EnergyPieces.Length}개" : "");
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
                case ChestGrade.Gold: return new ChestReward(grade, source, 4 + rng.Next(3), 2, GoldEnergy);
                case ChestGrade.Silver: return new ChestReward(grade, source, 2 + rng.Next(2), 1, SilverEnergy);
                default: return new ChestReward(grade, source, 1, 0, WoodEnergy);
            }
        }

        /// <summary>
        /// 등급별 에너지 조각 단계 (12-11, 가십하버 레벨업 에너지 상자 2901 구조 — 우리 에너지 상한 30 에 맞춰 작게).
        /// 정해진 값이라 난수를 쓰지 않는다 (봇 측정의 상자 난수 순서가 바뀌지 않게). 은 2+2+6=10 · 금 6+6+15=27.
        /// 가십하버도 작은 상자(2701·2801)엔 에너지가 없고 레벨업 상자(2901)에만 있다 → 나무 상자는 에너지 없음, 마을 완료(은)에만.
        /// (12-11 봇: 나무 상자에도 2씩 주면 깊어지는 마을 V08 26 → 14분으로 너무 빨라짐)
        /// </summary>
        public static readonly int[] WoodEnergy = { };
        public static readonly int[] SilverEnergy = { 1, 1, 2 };
        public static readonly int[] GoldEnergy = { 2, 2, 3 };

        /// <summary>
        /// 에너지 조각을 보드에 놓는 곳 (보드 화면이 연결한다). 못 놓으면(빈칸 없음·연결 없음) false → <see cref="GrantEnergy"/> 로 바로 받는다.
        /// </summary>
        public static Func<CatMergeTown.Data.ItemRef, bool> PlaceOnBoard;

        /// <summary>보드에 못 놓은 에너지 조각 값을 바로 주는 곳 (보드 화면이 연결한다).</summary>
        public static Action<int> GrantEnergy;

        /// <summary>상자를 바로 열어 지급한다: 조각 → 재료 보관함, 다이아 → 다이아, 에너지 조각 → 보드 빈칸 (없으면 바로 에너지).</summary>
        public static ChestReward Grant(ChestGrade grade, string source)
        {
            var r = Roll(grade, source);
            Materials.Add(GeneratorLevels.PieceMaterialId, r.Pieces);
            Diamonds.Add(r.Diamonds);
            foreach (int t in r.EnergyPieces)
            {
                var piece = CatMergeTown.Board.BoardRewards.Energy(t);
                if (PlaceOnBoard == null || !PlaceOnBoard(piece)) GrantEnergy?.Invoke(CatMergeTown.Board.BoardRewards.Value(piece));
            }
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
