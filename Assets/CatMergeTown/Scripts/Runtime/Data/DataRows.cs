using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;

namespace CatMergeTown.Data
{
    /// <summary>
    /// 아이템 참조. 표기 = "체인ID:단계" (예: A:2 = 밀가루).
    /// items.csv 에 item_id 열이 없어서 (chain_id, tier) 쌍을 ID 로 쓴다.
    /// </summary>
    public readonly struct ItemRef : IEquatable<ItemRef>
    {
        public readonly string ChainId;
        public readonly int Tier;

        public ItemRef(string chainId, int tier)
        {
            ChainId = chainId;
            Tier = tier;
        }

        public static bool TryParse(string text, out ItemRef value)
        {
            value = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            int colon = text.IndexOf(':');
            if (colon <= 0 || colon == text.Length - 1) return false;
            string chain = text.Substring(0, colon).Trim();
            if (!int.TryParse(text.Substring(colon + 1).Trim(), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out int tier)) return false;
            value = new ItemRef(chain, tier);
            return chain.Length > 0;
        }

        public bool Equals(ItemRef other) =>
            string.Equals(ChainId, other.ChainId, StringComparison.Ordinal) && Tier == other.Tier;

        public override bool Equals(object obj) => obj is ItemRef o && Equals(o);
        public override int GetHashCode() => ((ChainId ?? "").GetHashCode() * 397) ^ Tier;
        public override string ToString() => $"{ChainId}:{Tier}";
    }

    /// <summary>아이템 × 수량. 표기 = "A:2x2" (판자 2개). 여러 개는 ';' 로 구분.</summary>
    public readonly struct ItemCount
    {
        public readonly ItemRef Item;
        public readonly int Count;

        public ItemCount(ItemRef item, int count)
        {
            Item = item;
            Count = count;
        }

        public static bool TryParse(string text, out ItemCount value)
        {
            value = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            int x = text.LastIndexOfAny(new[] { 'x', 'X', '×' });
            int count = 1;
            string itemPart = text;
            if (x > 0)
            {
                if (!int.TryParse(text.Substring(x + 1).Trim(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out count)) return false;
                itemPart = text.Substring(0, x);
            }
            if (!ItemRef.TryParse(itemPart, out var item)) return false;
            value = new ItemCount(item, count);
            return true;
        }

        public override string ToString() => $"{Item}x{Count}";
    }

    public sealed class ItemRow
    {
        public int Line;
        public string ChainId;
        public int Tier;
        public string Name;
        public string Sprite;

        public ItemRef Ref => new ItemRef(ChainId, Tier);
    }

    public sealed class GeneratorRow
    {
        public int Line;
        public string GenId;
        public string ChainId;
        public string Name;

        /// <summary>CSV sprite 칸 값 = 아이콘 키 (Addressables 주소 = Sprite 이름, T-054). IconService 가 Sprite 로 바꾼다.</summary>
        public string Sprite;

        /// <summary>CSV capacity 칸 값. 비어 있으면 null → GameConfig.genCapacity 사용.</summary>
        public int? Capacity;

        /// <summary>CSV cooldown_sec 칸 값. 비어 있으면 null → GameConfig.genCooldownSec 사용.</summary>
        public int? CooldownSec;
    }

    /// <summary>보드 시작 배치의 생산기 1개. 표기 = "gen_id" 또는 "gen_id@x,y".</summary>
    public struct GeneratorPlacement
    {
        public string GenId;
        public bool HasPosition;
        public int X;
        public int Y;
    }

    public enum AugmentTriggerKind
    {
        /// <summary>옛 "마을 입장 직후" 기준 (12-06 삭제 — villages.csv 에 쓸 수 없다. 옛 로그 호환용 값).</summary>
        Entry,

        /// <summary>특정 주문 완료 직후 (첫 마을 튜토리얼 후).</summary>
        AfterOrder,

        /// <summary>
        /// 이 마을의 스페셜 가구·특이 건물(난이도 매우 어려움)을 n개째 수리 완료 (12-03 결정).
        /// 수리할 때마다 랜덤 증강 3택1 이 뜬다.
        /// </summary>
        SpecialRepair,
    }

    /// <summary>증강 등장 기준 1개. 표기 = "after_order:1" | "special:1" (12-06: 입장 증강 "entry" 삭제).</summary>
    public struct AugmentThreshold
    {
        public AugmentTriggerKind Kind;
        public int Value;

        public static bool TryParse(string text, out AugmentThreshold value)
        {
            value = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            const string after = "after_order:";
            if (text.StartsWith(after, StringComparison.OrdinalIgnoreCase))
            {
                if (!int.TryParse(text.Substring(after.Length), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out int no)) return false;
                value = new AugmentThreshold { Kind = AugmentTriggerKind.AfterOrder, Value = no };
                return true;
            }
            const string special = "special:";
            if (text.StartsWith(special, StringComparison.OrdinalIgnoreCase))
            {
                if (!int.TryParse(text.Substring(special.Length), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out int k)) return false;
                value = new AugmentThreshold { Kind = AugmentTriggerKind.SpecialRepair, Value = k };
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 마을 1개 (villages.csv). 12-06: 보드는 게임 전체에 1개라 마을마다 보드 배치·시작 아이템·잠긴 칸을 두지 않는다
    /// (처음 시작 보드 = start_board.csv). 마을은 이름·보상·증강 기준·보드 칸 색·열림 효과(테마)만 정한다.
    /// </summary>
    public sealed class VillageRow
    {
        public int Line;
        public string VillageId;
        public string Name;
        public List<AugmentThreshold> AugmentThresholds = new List<AugmentThreshold>();
        public int StageGold;
        public int StageEnergy;

        /// <summary>
        /// 보드 칸 2색 (12-05 레벨 시트, villages.csv cell_colors "#RRGGBB;#RRGGBB"). 비면 BoardView 기본 베이지.
        /// </summary>
        public List<string> CellColors = new List<string>();

        /// <summary>잠긴 칸이 열릴 때 효과 (12-05, villages.csv unlock_fx: dust = 먼지, leaves = 낙엽). 비면 dust.</summary>
        public string UnlockFx = UnlockFxDust;

        /// <summary>랜덤 주문 단계 범위 (12-06, villages.csv random_tiers "2-4"). 비면 2~4.</summary>
        public int RandomTierMin = 2;
        public int RandomTierMax = 4;

        /// <summary>
        /// 이 마을 보드에 두는 생산기 (12-08 A안, villages.csv board_gens "gen_id;gen_id"). 여기 없는 생산기는
        /// 마을에 들어갈 때 하우징으로 이사하고, 하우징에 있던 생산기가 여기 있으면 보드로 돌아온다. 비면 보드 그대로.
        /// </summary>
        public List<string> BoardGens = new List<string>();

        /// <summary>
        /// 마을에 처음 들어갈 때 까는 짙은 안개 칸 (12-09 마을 10 기믹, villages.csv thick_fog "x,y;x,y", y=0 맨 위).
        /// 옆 칸 머지 두 번에 열린다. 칸이 차 있으면 가장 가까운 빈칸에 깐다 (VillageFog).
        /// </summary>
        public List<UnityEngine.Vector2Int> ThickFog = new List<UnityEngine.Vector2Int>();

        /// <summary>
        /// 12-10 남은작업 4-8: 마을에 처음 들어갈 때 안개 칸 속에 숨겨 두는 다음 마을 체인 예고 (villages.csv preview_fog "x,y=체인:단계;…").
        /// 가십하버 시작 보드 끝 행처럼 "다음에 뭐가 나올지" 미리 보여 준다. 칸이 차 있으면 가장 가까운 빈칸 (VillageFog).
        /// 아직 불러오지 않은 체인(다음 마을 표가 없음)이면 건너뛴다.
        /// </summary>
        public List<LockKey> PreviewFog = new List<LockKey>();

        /// <summary>
        /// 마을 회색 칸 (12-11 남은 작업 5-6, villages.csv seal_keys "x,y=체인:단계;…"). 처음 들어갈 때 빈칸에 회색 아이템 칸을 깐다.
        /// 같은 아이템을 머지하면 한 단계 위 아이템으로 열린다 (고수용 보너스). 다음 마을에 들어가면 아직 남은 칸은 그 아이템 그대로 풀린다.
        /// </summary>
        public List<LockKey> SealKeys = new List<LockKey>();

        public const string UnlockFxDust = "dust";
        public const string UnlockFxLeaves = "leaves";
    }

    /// <summary>
    /// 게임 처음 시작 보드 (12-06 start_board.csv, 행 1개). 보드는 게임 전체에 1개이고 마을이 바뀌어도 이어진다.
    /// 여기 적은 생산기·아이템·잠긴 칸은 맨 처음 한 번만 놓인다.
    /// </summary>
    public sealed class StartBoardRow
    {
        public int Line;

        /// <summary>처음부터 풀린 생산기 자리 (board_layout "gen_id@x,y").</summary>
        public List<GeneratorPlacement> BoardLayout = new List<GeneratorPlacement>();

        /// <summary>
        /// 처음부터 잠긴 채 놓이는 생산기 자리 (locked_gen_layout "gen_id@x,y"). 섬 홈 건물을 고치면 그 자리에서 풀린다.
        /// </summary>
        public List<GeneratorPlacement> LockedGenLayout = new List<GeneratorPlacement>();

        /// <summary>
        /// 나중에 생기는 생산기 자리 (gen_spots "gen_id@x,y"). 처음엔 보드에 없고, 건물을 고치면 이 칸(차 있으면 가장 가까운 빈칸)에 놓인다.
        /// </summary>
        public List<GeneratorPlacement> GenSpots = new List<GeneratorPlacement>();

        public List<ItemCount> StartItems = new List<ItemCount>();

        /// <summary>
        /// 생산기 조각 자리 (12-10 가십하버식 첫 생산기 조립, gen_pieces "gen_id@x,y;gen_id@x,y"). board_layout 생산기 대신
        /// 조각 2개가 놓이고, 둘을 머지하면 그 생산기가 된다.
        /// </summary>
        public List<GeneratorPlacement> GenPieces = new List<GeneratorPlacement>();

        /// <summary>조각으로 시작하는 생산기인가.</summary>
        public bool StartsAsPieces(string genId) => GenPieces.Any(p => p.GenId == genId);

        /// <summary>시작할 때 잠긴 안개 칸 좌표 (locked_cells "x,y;x,y", y=0 맨 위). 옆 칸에서 머지하면 열린다.</summary>
        public List<UnityEngine.Vector2Int> LockedCells = new List<UnityEngine.Vector2Int>();

        /// <summary>봉인 아이템 칸 (lock_keys "x,y=체인:단계;…"). 같은 아이템을 머지해야 열린다.</summary>
        public List<LockKey> LockKeys = new List<LockKey>();

        /// <summary>
        /// 안개 칸 속 아이템 (12-10 가십하버식, fog_items "x,y=체인:단계;…"). locked_cells 칸 안에 숨겨 두고,
        /// 칸이 열리면 그 아이템이 나온다. V01 은 다음 마을(V02) 주문 체인 사과·실 — V01 시간은 그대로, 열 때 보상감.
        /// </summary>
        public List<LockKey> FogItems = new List<LockKey>();

        /// <summary>
        /// 12-10 가십하버식: fog_items 에서 "c#" 을 붙인 칸 ("x,y=c#A:1"). 안개가 열려도 아이템이 묶인 채(회색 아이템 칸) 남아,
        /// 같은 아이템을 머지해야 풀린다 — 열린 칸이 그냥 사라지지 않고 다음 목표가 된다.
        /// </summary>
        public HashSet<UnityEngine.Vector2Int> FogBound = new HashSet<UnityEngine.Vector2Int>();

        /// <summary>
        /// 구역 잠금 (12-10 보드 공간 성장, zone_cells "Z1=x,y;x,y|Z2=…"). 옆 머지로는 안 열리고,
        /// homes.csv zone 열에 적은 섬 홈 건물을 고치면 구역째 열린다.
        /// </summary>
        public List<BoardZone> Zones = new List<BoardZone>();

        /// <summary>
        /// 구역 칸 속 아이템 (12-11 남은 작업 5-5, zone_items "x,y=체인:단계;…"). 구역 덮개 위에 반투명하게 비쳐 보이고,
        /// 건물을 고쳐 구역이 열리면 그 아이템이 나온다 — "저 건물을 고치면 저게 나온다"는 다음 목표.
        /// </summary>
        public List<LockKey> ZoneItems = new List<LockKey>();

        /// <summary>구역 ID 로 찾기 (없으면 null).</summary>
        public BoardZone GetZone(string zoneId) => Zones.FirstOrDefault(z => z.Id == zoneId);

        /// <summary>정한 생산기 자리 (board_layout → locked_gen_layout → gen_spots 순서). 없으면 null.</summary>
        public UnityEngine.Vector2Int? CellOf(string genId)
        {
            foreach (var list in new[] { BoardLayout, LockedGenLayout, GenSpots })
                foreach (var p in list)
                    if (p.GenId == genId && p.HasPosition) return new UnityEngine.Vector2Int(p.X, p.Y);
            return null;
        }

        /// <summary>처음부터 풀린 생산기 ID.</summary>
        public IEnumerable<string> StartGenerators => BoardLayout.Select(p => p.GenId);
    }

    /// <summary>보드 구역 잠금 1개 (12-10): 구역 ID 와 칸들.</summary>
    public sealed class BoardZone
    {
        public string Id;
        public List<UnityEngine.Vector2Int> Cells = new List<UnityEngine.Vector2Int>();
    }

    public sealed class OrderRow
    {
        public int Line;
        public string VillageId;
        public int OrderNo;
        public string NpcId;
        public List<ItemCount> Req = new List<ItemCount>();
        public int Gold;
        public int Energy;

        /// <summary>완료 시 해금되는 생산기 ID. 없으면 빈 문자열 (12-04 부터 생산기는 섬 홈 집 건물이 준다 = homes.csv gen_id).</summary>
        public string UnlockGen;

        /// <summary>12-06: 이야기 주문(orders.csv)이 아니라 주민 풀(npc_pool.csv)로 만든 랜덤 주문. 납품하면 사라진다.</summary>
        public bool IsRandom;

        /// <summary>랜덤 주문의 요청·감사 대사 (조사까지 채운 것). 이야기 주문은 order_dialogues.csv 를 쓴다.</summary>
        public string RequestText;
        public string ThanksText;
    }

    public enum AugmentBranch
    {
        Efficiency, // 효율 (초록)
        Speed,      // 속도 (파랑)
        Profit,     // 수익 (노랑)
    }

    /// <summary>메커닉 M7 effect_type 9종과 갈래.</summary>
    public static class EffectTypes
    {
        public const string BonusOutput = "bonus_output";
        public const string ExtraRecipe = "extra_recipe";
        public const string MergeLuck = "merge_luck";
        public const string OrderDiscount = "order_discount";
        public const string ReturnOnDeliver = "return_on_deliver";
        public const string CooldownDown = "cooldown_down";
        public const string CapacityUp = "capacity_up";
        public const string GoldUp = "gold_up";
        public const string StageGoldUp = "stage_gold_up";

        private static readonly Dictionary<string, AugmentBranch> Branches =
            new Dictionary<string, AugmentBranch>(StringComparer.Ordinal)
            {
                { BonusOutput, AugmentBranch.Efficiency },
                { ExtraRecipe, AugmentBranch.Efficiency },
                { MergeLuck, AugmentBranch.Efficiency },
                { OrderDiscount, AugmentBranch.Efficiency },
                { ReturnOnDeliver, AugmentBranch.Efficiency },
                { CooldownDown, AugmentBranch.Speed },
                { CapacityUp, AugmentBranch.Speed },
                { GoldUp, AugmentBranch.Profit },
                { StageGoldUp, AugmentBranch.Profit },
            };

        public static IEnumerable<string> All => Branches.Keys;
        public static bool IsKnown(string effectType) => effectType != null && Branches.ContainsKey(effectType);

        public static bool TryGetBranch(string effectType, out AugmentBranch branch)
        {
            branch = default;
            return effectType != null && Branches.TryGetValue(effectType, out branch);
        }
    }

    public sealed class AugmentRow
    {
        public const string FallbackPool = "fallback";
        public const string Wildcard = "*";

        public int Line;
        public string AugId;

        /// <summary>village_id 또는 "fallback".</summary>
        public string Pool;

        public string EffectType;

        /// <summary>
        /// 대상 원문. effect_type 별 표기:
        /// bonus_output·cooldown_down·capacity_up = gen_id | *,
        /// extra_recipe = gen_id&gt;chain_id,
        /// merge_luck = chain_id | *, return_on_deliver = chain_id | * | most_used,
        /// order_discount = 체인:단계, gold_up·stage_gold_up = * (또는 빈칸).
        /// </summary>
        public string Target;

        public float Value;
        public string CapGroup;

        /// <summary>valid_orders 가 "*" (전부) 이면 true.</summary>
        public bool AllOrdersValid;

        /// <summary>효과가 있는 주문 번호 (pool 마을의 order_no).</summary>
        public List<int> ValidOrders = new List<int>();

        public string Name;
        public string Desc;

        /// <summary>
        /// 이 생산기가 해금되어야 효과가 실제로 쓰인다 (선택 열 requires_gen). 증강 화면에서 그 생산기가 아직 잠겨 있으면
        /// "{생산기 이름} 해금 후 적용" 을 표시한다 (레벨 §2: A2·A4 = 공구 상자). 비어 있으면 표시 없음.
        /// </summary>
        public string RequiresGen;

        public bool IsFallback => string.Equals(Pool, FallbackPool, StringComparison.OrdinalIgnoreCase);

        public AugmentBranch Branch =>
            EffectTypes.TryGetBranch(EffectType, out var b) ? b : AugmentBranch.Efficiency;
    }

    /// <summary>봉인 아이템 칸 하나 (12-05). 좌표는 BoardModel 기준 (y=0 이 맨 위 줄).</summary>
    public readonly struct LockKey
    {
        public readonly int X;
        public readonly int Y;
        public readonly ItemRef Item;

        public LockKey(int x, int y, ItemRef item)
        {
            X = x;
            Y = y;
            Item = item;
        }

        /// <summary>"x,y=A:1"</summary>
        public static bool TryParse(string token, out LockKey key)
        {
            key = default;
            if (string.IsNullOrEmpty(token)) return false;
            int eq = token.IndexOf('=');
            if (eq <= 0) return false;
            var xy = token.Substring(0, eq).Split(',');
            if (xy.Length != 2 || !int.TryParse(xy[0].Trim(), out int x) || !int.TryParse(xy[1].Trim(), out int y)) return false;
            if (!ItemRef.TryParse(token.Substring(eq + 1).Trim(), out var item)) return false;
            key = new LockKey(x, y, item);
            return true;
        }
    }
}
