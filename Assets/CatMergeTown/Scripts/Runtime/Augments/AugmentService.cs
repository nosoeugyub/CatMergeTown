using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.Orders;
using CatMergeTown.Restore;

namespace CatMergeTown.Augments
{
    /// <summary>증강 선택 결과.</summary>
    public enum AugmentSelectResult
    {
        Selected,

        /// <summary>augments.csv 에 없는 aug_id.</summary>
        Unknown,

        /// <summary>이번 마을에서 이미 고른 증강 (M7 제외 규칙).</summary>
        AlreadySelected,

        /// <summary>다른 마을 전용 풀의 증강 (이 마을 풀 또는 대체 풀만 고를 수 있다).</summary>
        WrongPool,

        /// <summary>대기 중인 증강 선택 요청이 없다 (AugmentTriggerService.Choose).</summary>
        NoRequest,

        /// <summary>지금 화면의 후보가 아니다 (AugmentTriggerService.Choose).</summary>
        NotCandidate,
    }

    /// <summary>상한(cap_group)을 합산하는 범위 (메커닉 §3: 생산기별 / 합).</summary>
    public enum AugmentCapScope
    {
        /// <summary>상한 없음 또는 알 수 없는 effect_type.</summary>
        None,

        /// <summary>마을 전체 1개 합 (gold_up·stage_gold_up).</summary>
        Global,

        /// <summary>생산기별 합 (cooldown_down·capacity_up·bonus_output·extra_recipe).</summary>
        Generator,

        /// <summary>체인별 합 (merge_luck — target 이 체인 ID 또는 *).</summary>
        Chain,
    }

    /// <summary>
    /// 메커닉 M7 증강 — 마을 1개 범위의 선택 상태와 효과 합산.
    /// - 선택한 증강 목록·남은 리롤을 보관하고 바뀔 때마다 저장한다 (마을을 떠나면 ClearSaved).
    /// - 같은 효과 종류는 중첩된다. 합은 범위(생산기별·체인별·전체)마다 따로 세고, cap_group 상한(GameConfig §3)에서 자른다.
    /// - IsCapped / HasEffect: "상한에 걸려 효과가 더 생기지 않는 증강" 판정 (후보 제외용).
    /// - 속도·수익 효과 4종을 보정 인터페이스로 내준다: cooldown_down·capacity_up(생산기), gold_up(주문), stage_gold_up(마을 완료).
    /// - 증강은 에너지를 지급하지 않는다 — 에너지 보정 경로가 없다 (M7, 컨셉 §6).
    /// - 효율 효과 5종도 보정 인터페이스로 내준다: bonus_output·extra_recipe(생산기 출력), merge_luck(머지),
    ///   order_discount(주문 요구 수량), return_on_deliver(납품 반환). 확률 판정(난수)은 각 서비스가 한다.
    /// </summary>
    public sealed class AugmentService : IGeneratorModifiers, IOrderRewardModifiers, IStageRewardModifiers,
        IGeneratorOutputModifiers, IMergeModifiers, IOrderRequirementModifiers, IDeliverReturnModifiers
    {
        public const string GlobalScopeKey = "*";

        /// <summary>게임 전체 증강 보유·장착 저장 칸 키 (12-06: 증강은 영구 보유, 장착 칸에 낀 것만 효과).</summary>
        public const string CollectionKey = "*collection";

        /// <summary>장착 칸 기본 수 (GameConfig.augmentEquipSlots 가 없을 때).</summary>
        public const int DefaultEquipSlots = 3;
        private const string MostUsedTarget = "most_used";

        private readonly GameDatabase _db;
        private readonly IAugmentStateStore _store;
        private readonly VillageAugmentState _state;
        private readonly VillageAugmentState _collection;
        private readonly List<string> _villageGenerators;
        private readonly List<string> _villageChains;

        public string VillageId { get; }

        /// <summary>선택·리롤 상태가 바뀌었다.</summary>
        public event Action Changed;

        public AugmentService(GameDatabase db, string villageId, IAugmentStateStore store = null)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _store = store ?? new MemoryAugmentStateStore();
            VillageId = villageId;

            _villageGenerators = BuildVillageGenerators(db, villageId);
            _villageChains = _villageGenerators
                .Select(g => db.GetGenerator(g)?.ChainId)
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct()
                .ToList();

            if (_store.TryLoad(villageId, out var saved) && saved != null)
            {
                _state = saved.Clone();
                _state.villageId = villageId;
                _state.selectedIds = _state.selectedIds
                    .Where(id => id != null && _db.GetAugment(id) != null)
                    .Distinct()
                    .ToList();
                _state.rerollsLeft = Math.Max(0, _state.rerollsLeft);
                _state.pendingCandidateIds = (_state.pendingCandidateIds ?? new List<string>())
                    .Where(id => id != null && _db.GetAugment(id) != null)
                    .Distinct()
                    .ToList();
                _state.triggeredThresholds = (_state.triggeredThresholds ?? new List<int>())
                    .Where(i => i >= 0)
                    .Distinct()
                    .ToList();
                _state.resolvedRequests = Math.Max(0, Math.Min(_state.resolvedRequests, _state.triggeredThresholds.Count));
            }
            else
            {
                _state = new VillageAugmentState
                {
                    villageId = villageId,
                    rerollsLeft = db.Config != null ? Math.Max(0, db.Config.rerollPerVillage) : 0,
                };
            }

            // 12-06: 보유·장착은 게임 전체 칸. 옛 저장본(마을 칸 selectedIds)은 보유로 옮긴다.
            if (_store.TryLoad(CollectionKey, out var col) && col != null) _collection = col.Clone();
            else _collection = new VillageAugmentState();
            _collection.villageId = CollectionKey;
            _collection.selectedIds = (_collection.selectedIds ?? new List<string>()).Where(id => id != null && _db.GetAugment(id) != null).Distinct().ToList();
            _collection.equippedIds = (_collection.equippedIds ?? new List<string>()).Where(id => _collection.selectedIds.Contains(id)).Distinct().Take(EquipSlots).ToList();
            foreach (var id in _state.selectedIds)
                if (!_collection.selectedIds.Contains(id))
                {
                    _collection.selectedIds.Add(id);
                    if (_collection.equippedIds.Count < EquipSlots) _collection.equippedIds.Add(id);
                }
            _state.selectedIds.Clear();
            Persist();
        }

        // ───────── 상태 ─────────

        /// <summary>가진 증강 전부 (12-06: 게임 전체·영구, 고른 순서). 같은 증강은 다시 나오지 않는다.</summary>
        public IReadOnlyList<string> SelectedIds => _collection.selectedIds;

        /// <summary>가진 증강 (SelectedIds 의 행).</summary>
        public List<AugmentRow> Selected => _collection.selectedIds.Select(_db.GetAugment).Where(a => a != null).ToList();

        /// <summary>장착한 증강 ID (최대 EquipSlots 개). 효과는 장착한 것만 적용된다.</summary>
        public IReadOnlyList<string> EquippedIds => _collection.equippedIds;

        /// <summary>장착한 증강 (효과 합산에 쓴다).</summary>
        /// <remarks>행운 카드가 꺼져 있으면(12-10) 빈 목록 — 옛 저장본에 장착 카드가 있어도 효과를 주지 않는다.</remarks>
        public List<AugmentRow> Equipped => !AugmentTriggerService.IsEnabled(_db)
            ? new List<AugmentRow>()
            : _collection.equippedIds.Select(_db.GetAugment).Where(a => a != null).ToList();

        /// <summary>장착 칸 수 (GameConfig.augmentEquipSlots, 기본 3).</summary>
        public int EquipSlots => _db.Config != null && _db.Config.augmentEquipSlots > 0 ? _db.Config.augmentEquipSlots : DefaultEquipSlots;

        public bool IsEquipped(string augId) => augId != null && _collection.equippedIds.Contains(augId);

        public bool HasFreeSlot => _collection.equippedIds.Count < EquipSlots;

        /// <summary>
        /// 가진 증강을 장착한다. 칸이 비었으면 그냥 끼고, 꽉 찼으면 replaceId(장착 중)를 빼고 그 자리에 낀다.
        /// 없는·안 가진 증강, 이미 장착, 칸이 꽉 찼는데 뺄 증강이 장착 중이 아니면 false.
        /// </summary>
        public bool Equip(string augId, string replaceId = null)
        {
            if (augId == null || !_collection.selectedIds.Contains(augId) || IsEquipped(augId)) return false;
            if (!HasFreeSlot)
            {
                int i = replaceId != null ? _collection.equippedIds.IndexOf(replaceId) : -1;
                if (i < 0) return false;
                _collection.equippedIds[i] = augId;
            }
            else _collection.equippedIds.Add(augId);
            Persist();
            Changed?.Invoke();
            return true;
        }

        /// <summary>장착을 푼다 (가진 것은 그대로).</summary>
        public bool Unequip(string augId)
        {
            if (!_collection.equippedIds.Remove(augId ?? "")) return false;
            Persist();
            Changed?.Invoke();
            return true;
        }

        public int RerollsLeft => _state.rerollsLeft;

        public bool IsSelected(string augId) => augId != null && _collection.selectedIds.Contains(augId);

        /// <summary>이 마을에서 생산기별 상한을 셀 생산기 (시작 배치 + 주문 해금).</summary>
        public IReadOnlyList<string> VillageGenerators => _villageGenerators;

        /// <summary>저장용 사본.</summary>
        public VillageAugmentState GetState() => _state.Clone();

        /// <summary>증강을 고른다. 상한에 걸린 증강도 고를 수는 있다 (효과는 상한에서 잘린다) — 후보에서 빼는 것은 HasEffect 로 한다.</summary>
        public AugmentSelectResult Select(string augId)
        {
            var aug = augId != null ? _db.GetAugment(augId) : null;
            if (aug == null) return AugmentSelectResult.Unknown;
            if (!aug.IsFallback && !string.Equals(aug.Pool, VillageId, StringComparison.Ordinal))
                return AugmentSelectResult.WrongPool;
            if (IsSelected(augId)) return AugmentSelectResult.AlreadySelected;

            _collection.selectedIds.Add(augId);
            if (HasFreeSlot) _collection.equippedIds.Add(augId); // 12-06: 칸이 비었으면 바로 장착, 꽉 찼으면 보관 (Equip 으로 교체)
            _state.pendingCandidateIds.Clear(); // 고르면 증강 화면이 닫힌다
            Persist();
            Changed?.Invoke();
            return AugmentSelectResult.Selected;
        }

        /// <summary>리롤 1회 사용 (마을당 rerollPerVillage 회). 남은 횟수가 없으면 false. 후보는 바꾸지 않는다 — 후보까지 새로 뽑으려면 TryReroll.</summary>
        public bool TryUseReroll()
        {
            if (_state.rerollsLeft <= 0) return false;
            _state.rerollsLeft--;
            Persist();
            Changed?.Invoke();
            return true;
        }

        // ───────── 후보 추첨·리롤 (T-014) ─────────

        /// <summary>대기 중 증강 화면 후보 (표시 순서). 비어 있으면 증강 화면이 없다.</summary>
        public IReadOnlyList<string> PendingCandidateIds => _state.pendingCandidateIds;

        public bool HasPendingCandidates => _state.pendingCandidateIds.Count > 0;

        public List<AugmentRow> PendingCandidates =>
            _state.pendingCandidateIds.Select(_db.GetAugment).Where(a => a != null).ToList();

        private int CandidateCount => _db.Config != null ? Math.Max(1, _db.Config.augmentCandidateCount) : 3;

        /// <summary>
        /// 증강 화면을 연다: 후보를 뽑아 저장한다 (AugmentDraw 규칙).
        /// 이미 대기 중 후보가 있으면 다시 뽑지 않고 그대로 돌려준다 (앱 재시작 복원 — 메커닉 §저장).
        /// 연속 선택: 앞 증강을 Select 하면 후보가 비워지므로, 다음 DrawCandidates 는 앞 증강을 적용한 상태로 뽑는다.
        /// </summary>
        public List<AugmentRow> DrawCandidates(IEnumerable<int> remainingOrderNos, IRandomSource random)
        {
            if (HasPendingCandidates) return PendingCandidates;
            return Redraw(remainingOrderNos, random);
        }

        /// <summary>
        /// 리롤: 남은 리롤을 1 줄이고 후보 전체를 새로 뽑는다 (직전 후보도 다시 나올 수 있다).
        /// 남은 리롤이 없거나 대기 중 후보가 없으면 false 이고 아무것도 바꾸지 않는다.
        /// </summary>
        public bool TryReroll(IEnumerable<int> remainingOrderNos, IRandomSource random, out List<AugmentRow> candidates, bool paid = false)
        {
            // paid = 무료 리롤을 다 쓴 뒤 다이아로 하는 리롤 (12-08). 남은 횟수를 줄이지 않는다 (다이아는 부르는 쪽이 쓴다).
            candidates = PendingCandidates;
            if (!HasPendingCandidates || (!paid && _state.rerollsLeft <= 0)) return false;
            if (!paid) _state.rerollsLeft--;
            candidates = Redraw(remainingOrderNos, random);
            return true;
        }

        /// <summary>대기 중 후보를 지운다 (증강 화면 취소·마을 이동 등).</summary>
        public void ClearPendingCandidates()
        {
            if (!HasPendingCandidates) return;
            _state.pendingCandidateIds.Clear();
            Persist();
            Changed?.Invoke();
        }

        private List<AugmentRow> Redraw(IEnumerable<int> remainingOrderNos, IRandomSource random)
        {
            var drawn = AugmentDraw.Draw(_db, this, remainingOrderNos, random, CandidateCount);
            _state.pendingCandidateIds = drawn.Select(a => a.AugId).ToList();
            Persist();
            Changed?.Invoke();
            return drawn;
        }

        // ───────── 등장 기준·선택 요청 큐 (T-015, AugmentTriggerService 가 쓴다) ─────────

        /// <summary>충족해 선택 요청을 만든 등장 기준 인덱스 (villages.csv augment_thresholds 순서 번호, 충족 순서).</summary>
        public IReadOnlyList<int> TriggeredThresholds => _state.triggeredThresholds;

        /// <summary>선택을 마친 요청 수. TriggeredThresholds 의 앞에서부터 센다.</summary>
        public int ResolvedRequestCount => _state.resolvedRequests;

        public bool IsThresholdTriggered(int index) => _state.triggeredThresholds.Contains(index);

        /// <summary>등장 기준을 충족으로 기록해 선택 요청 큐 끝에 넣는다. 이미 기록된 기준이면 false.</summary>
        public bool MarkThresholdTriggered(int index)
        {
            if (index < 0 || IsThresholdTriggered(index)) return false;
            _state.triggeredThresholds.Add(index);
            Persist();
            Changed?.Invoke();
            return true;
        }

        /// <summary>큐 맨 앞 선택 요청을 처리 완료로 표시한다. 대기 중 요청이 없으면 false.</summary>
        public bool MarkRequestResolved()
        {
            if (_state.resolvedRequests >= _state.triggeredThresholds.Count) return false;
            _state.resolvedRequests++;
            Persist();
            Changed?.Invoke();
            return true;
        }

        /// <summary>저장 상태를 지운다 (마을을 떠날 때 — M6 마을 데이터 삭제).</summary>
        public void ClearSaved() => _store.Clear(VillageId);

        // ───────── 합산·상한 ─────────

        public static AugmentCapScope ScopeOf(string effectType)
        {
            switch (effectType)
            {
                case EffectTypes.CooldownDown:
                case EffectTypes.CapacityUp:
                case EffectTypes.BonusOutput:
                case EffectTypes.ExtraRecipe:
                    return AugmentCapScope.Generator;
                case EffectTypes.MergeLuck:
                    return AugmentCapScope.Chain;
                case EffectTypes.GoldUp:
                case EffectTypes.StageGoldUp:
                    return AugmentCapScope.Global;
                default:
                    return AugmentCapScope.None;
            }
        }

        /// <summary>
        /// 증강이 효과를 주는 범위 키 (생산기 ID / 체인 ID / "*").
        /// target "*" 는 이 마을의 모든 생산기(또는 그 체인). 범위가 없는 효과(order_discount 등)는 빈 목록.
        /// </summary>
        public List<string> TargetScopes(AugmentRow aug)
        {
            var result = new List<string>();
            if (aug == null) return result;
            string target = (aug.Target ?? "").Trim();
            switch (ScopeOf(aug.EffectType))
            {
                case AugmentCapScope.Global:
                    result.Add(GlobalScopeKey);
                    break;
                case AugmentCapScope.Generator:
                {
                    if (aug.EffectType == EffectTypes.ExtraRecipe)
                    {
                        int gt = target.IndexOf('>');
                        if (gt > 0) target = target.Substring(0, gt).Trim();
                    }
                    if (target == AugmentRow.Wildcard) result.AddRange(_villageGenerators);
                    else if (target.Length > 0) result.Add(target);
                    break;
                }
                case AugmentCapScope.Chain:
                    if (target == AugmentRow.Wildcard || target == MostUsedTarget) result.AddRange(_villageChains);
                    else if (target.Length > 0) result.Add(target);
                    break;
            }
            return result;
        }

        /// <summary>cap_group 의 상한 (GameConfig §3). cap_group 이 비었거나 모르면 false = 상한 없음.</summary>
        public bool TryGetCap(AugmentRow aug, out float cap)
        {
            cap = 0f;
            return aug != null && !string.IsNullOrEmpty(aug.CapGroup) && _db.Config != null &&
                   _db.Config.TryGetCap(aug.CapGroup, out cap);
        }

        /// <summary>선택한 증강 중 effect_type 이 같고 scopeKey 에 효과가 있는 value 합 (상한 적용 전).</summary>
        public float GetRawSum(string effectType, string scopeKey)
        {
            float sum = 0f;
            foreach (var a in Equipped)
            {
                if (a.EffectType != effectType || a.Value <= 0f) continue;
                if (TargetScopes(a).Contains(scopeKey)) sum += a.Value;
            }
            return sum;
        }

        /// <summary>
        /// 실제 적용되는 합 = min(합, 상한). 상한은 그 효과를 주는 선택 증강의 cap_group 에서 읽는다
        /// (같은 effect_type 이면 cap_group 도 같다 — GameConfig.TryGetCap). cap_group 이 없으면 자르지 않는다.
        /// </summary>
        public float GetEffectiveSum(string effectType, string scopeKey)
        {
            float raw = GetRawSum(effectType, scopeKey);
            foreach (var a in Equipped)
            {
                if (a.EffectType != effectType || !TargetScopes(a).Contains(scopeKey)) continue;
                if (TryGetCap(a, out float cap)) return Math.Min(raw, cap);
            }
            return raw;
        }

        /// <summary>
        /// 상한에 걸려 이 증강을 골라도 효과가 더 생기지 않는가 (M7 후보 제외 규칙).
        /// 효과 범위가 여러 개(target "*")면 모든 범위가 상한에 닿았을 때만 true. 상한이 없는 증강은 항상 false.
        /// </summary>
        public bool IsCapped(AugmentRow aug)
        {
            if (!TryGetCap(aug, out float cap)) return false;
            var scopes = TargetScopes(aug);
            if (scopes.Count == 0) return false;
            foreach (var key in scopes)
            {
                // 같은 cap_group 의 선택 합
                float sum = 0f;
                foreach (var a in Equipped)
                    if (a.CapGroup == aug.CapGroup && a.Value > 0f && TargetScopes(a).Contains(key)) sum += a.Value;
                if (sum < cap) return false;
            }
            return true;
        }

        public bool IsCapped(string augId) => IsCapped(_db.GetAugment(augId));

        /// <summary>
        /// 판정 함수: 이 증강을 지금 고르면 효과가 생기는가. 상한에 걸렸거나(IsCapped) 값이 0 이하면 false = "효과 없음".
        /// 이미 고른 증강인지는 따로 IsSelected 로 본다.
        /// </summary>
        public bool HasEffect(AugmentRow aug) => aug != null && aug.Value > 0f && !IsCapped(aug);

        public bool HasEffect(string augId) => HasEffect(_db.GetAugment(augId));

        // ───────── 속도 효과 (생산기) ─────────

        /// <summary>쿨타임 감소율(%) — 생산기별 합, cap_cooldown_down 에서 자름.</summary>
        public float GetCooldownDownPct(string genId) =>
            Clamp(GetEffectiveSum(EffectTypes.CooldownDown, genId), 0f, 100f);

        /// <summary>충전량 증가(회) — 생산기별 합, cap_capacity_up 에서 자름.</summary>
        public int GetCapacityUp(string genId) =>
            (int)Math.Round(Math.Max(0f, GetEffectiveSum(EffectTypes.CapacityUp, genId)), MidpointRounding.AwayFromZero);

        public double ModifyCooldownSec(string genId, double baseSec) =>
            Math.Max(0d, baseSec * (100d - GetCooldownDownPct(genId)) / 100d);

        public int ModifyCapacity(string genId, int baseCapacity) => baseCapacity + GetCapacityUp(genId);

        // ───────── 수익 효과 (골드) ─────────

        /// <summary>주문 골드 증가율(%) — 합, cap_gold_up 에서 자름.</summary>
        public float GetGoldUpPct() => Math.Max(0f, GetEffectiveSum(EffectTypes.GoldUp, GlobalScopeKey));

        /// <summary>마을 완료 골드 증가율(%) — 합. augments.csv 에 cap_group 이 없어 상한 없음.</summary>
        public float GetStageGoldUpPct() => Math.Max(0f, GetEffectiveSum(EffectTypes.StageGoldUp, GlobalScopeKey));

        /// <summary>주문별로 골드를 올리고 반올림한다 (ApplyPercentUp).</summary>
        public int ModifyOrderGold(OrderRow order, int baseGold) => ApplyPercentUp(baseGold, GetGoldUpPct());

        public int ModifyStageGold(string villageId, int baseGold) => ApplyPercentUp(baseGold, GetStageGoldUpPct());

        /// <summary>
        /// 골드 반올림 규칙 (주문 골드·완료 골드 공통): base × (100 + pct) / 100 을 소수 첫째 자리에서 반올림(0.5 는 올림).
        /// 예: 15 골드 +30% = 19.5 → 20.
        /// </summary>
        public static int ApplyPercentUp(int baseValue, float pct)
        {
            if (baseValue <= 0) return Math.Max(0, baseValue);
            double v = baseValue * (100d + Math.Max(0f, pct)) / 100d;
            return (int)Math.Round(v, MidpointRounding.AwayFromZero);
        }

        // ───────── 효율 효과: 생산기 출력 (bonus_output·extra_recipe) ─────────

        /// <summary>한 단계 높은 아이템이 나올 확률(%) — 생산기별 합, cap_bonus_output 에서 자름.</summary>
        public float GetBonusOutputPct(string genId) =>
            Clamp(GetEffectiveSum(EffectTypes.BonusOutput, genId), 0f, 100f);

        /// <summary>
        /// 보조 레시피 체인 (고른 순서). target = "gen_id&gt;chain_id" (gen_id 가 "*" 면 모든 생산기).
        /// 자기 체인·중복은 빼고, 생산기 1개당 cap_extra_recipe 개까지만.
        /// 잠긴 생산기에도 값을 돌려준다 — 생산기가 해금되어 생산할 때부터 실제로 쓰인다.
        /// </summary>
        public IReadOnlyList<string> GetExtraRecipeChains(string genId)
        {
            var result = new List<string>();
            string own = _db.GetGenerator(genId)?.ChainId;
            foreach (var a in Equipped)
            {
                if (a.EffectType != EffectTypes.ExtraRecipe || a.Value <= 0f) continue;
                if (!TargetScopes(a).Contains(genId)) continue;
                string target = a.Target ?? "";
                int gt = target.IndexOf('>');
                if (gt < 0) continue;
                string chain = target.Substring(gt + 1).Trim();
                if (chain.Length == 0 || chain == own || result.Contains(chain)) continue;
                if (TryGetCap(a, out float cap) && result.Count >= (int)cap) break;
                result.Add(chain);
            }
            return result;
        }

        // ───────── 효율 효과: 머지 (merge_luck) ─────────

        /// <summary>머지가 한 단계 더 올라갈 확률(%) — 체인별 합, cap_merge_luck 에서 자름.</summary>
        public float GetMergeLuckPct(string chainId) =>
            Clamp(GetEffectiveSum(EffectTypes.MergeLuck, chainId), 0f, 100f);

        // ───────── 효율 효과: 주문 (order_discount·return_on_deliver) ─────────

        /// <summary>
        /// order_discount: target 아이템(체인:단계)이고 valid_orders 에 든 이 마을 주문이면 수량 -value.
        /// 최소 1 은 OrderService.GetRequirements 가 보장하지만 여기서도 1 아래로 내리지 않는다.
        /// </summary>
        public int ModifyRequiredCount(OrderRow order, ItemRef item, int baseCount)
        {
            if (order == null || baseCount <= 1) return baseCount;
            float off = 0f;
            foreach (var a in Equipped)
            {
                if (a.EffectType != EffectTypes.OrderDiscount || a.Value <= 0f) continue;
                if (!ItemRef.TryParse(a.Target, out var target) || !target.Equals(item)) continue;
                if (!a.AllOrdersValid && !a.ValidOrders.Contains(order.OrderNo)) continue;
                off += a.Value;
            }
            int n = baseCount - (int)Math.Round(off, MidpointRounding.AwayFromZero);
            return Math.Max(1, n);
        }

        /// <summary>
        /// return_on_deliver: 납품한 아이템에 target 체인이 들어 있으면 그 체인 1단계 value 개.
        /// target "*" = 납품한 체인마다, "most_used" = 이 주문에서 필요 생산 횟수가 가장 많은 체인 (같으면 req 앞쪽).
        /// </summary>
        public List<ItemCount> GetDeliverReturns(OrderRow order, IReadOnlyList<ItemCount> delivered)
        {
            var result = new List<ItemCount>();
            if (delivered == null || delivered.Count == 0) return result;
            var chains = delivered.Select(d => d.Item.ChainId).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();

            foreach (var a in Equipped)
            {
                if (a.EffectType != EffectTypes.ReturnOnDeliver || a.Value <= 0f) continue;
                int count = (int)Math.Round(a.Value, MidpointRounding.AwayFromZero);
                if (count <= 0) continue;
                string target = (a.Target ?? "").Trim();

                var hit = new List<string>();
                if (target == AugmentRow.Wildcard) hit.AddRange(chains);
                else if (target == MostUsedTarget) { string m = MostUsedChain(delivered); if (m != null) hit.Add(m); }
                else if (chains.Contains(target)) hit.Add(target);

                foreach (var chain in hit)
                {
                    var item = new ItemRef(chain, GeneratorService.OutputTier);
                    if (!_db.HasItem(item)) continue;
                    int i = result.FindIndex(r => r.Item.Equals(item));
                    if (i >= 0) result[i] = new ItemCount(item, result[i].Count + count);
                    else result.Add(new ItemCount(item, count));
                }
            }
            return result;
        }

        private static string MostUsedChain(IReadOnlyList<ItemCount> delivered)
        {
            string best = null;
            int bestN = 0;
            var totals = new Dictionary<string, int>();
            var order = new List<string>();
            foreach (var d in delivered)
            {
                if (string.IsNullOrEmpty(d.Item.ChainId)) continue;
                if (!totals.ContainsKey(d.Item.ChainId)) { totals[d.Item.ChainId] = 0; order.Add(d.Item.ChainId); }
                totals[d.Item.ChainId] += GameDatabase.RequiredProductions(d);
            }
            foreach (var c in order)
            {
                if (totals[c] > bestN) { bestN = totals[c]; best = c; }
            }
            return best;
        }

        // ───────── 내부 ─────────

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        /// <summary>12-06: 보드는 게임 전체 1개 — "*" 증강은 모든 생산기에 적용된다.</summary>
        private static List<string> BuildVillageGenerators(GameDatabase db, string villageId) =>
            db.Generators.Select(g => g.GenId).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();

        private void Persist()
        {
            _store.Save(_state);
            if (_collection != null) _store.Save(_collection);
        }
    }
}
