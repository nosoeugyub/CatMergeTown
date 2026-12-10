using System;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.Orders;

namespace CatMergeTown.Tutorial
{
    /// <summary>튜토리얼 단계 (레벨 §5 순서). 값은 저장 파일에 그대로 기록된다 — 순서를 바꾸지 말 것.</summary>
    public enum TutorialStep
    {
        /// <summary>시작 전 (저장 기본값).</summary>
        NotStarted = 0,

        /// <summary>1. 주문 1이 뜬다 → "밀가루를 만들어 주세요". 안내 상자를 누르면 다음.</summary>
        OrderIntro = 1,

        /// <summary>2. 손가락이 밀 바구니를 가리킨다 → 탭 (에너지 1 사용 안내). 밀 바구니가 생산하면 다음.</summary>
        TapGenerator = 2,

        /// <summary>3. 밀 2개를 겹친다 → 밀가루. 머지 뒤 주문을 납품할 수 있게 되면 다음.</summary>
        Merge = 3,

        /// <summary>4. 주문 패널의 "납품" 버튼 강조. 주문 1을 납품하면 다음.</summary>
        Deliver = 4,

        /// <summary>4-1. 복구율 10% 짧은 연출. 안내 상자를 누르면 다음 (T-098: 시간으로는 넘어가지 않는다).</summary>
        RestoreFx = 5,

        /// <summary>5. 첫 증강 화면 안내 문구 + 리롤 설명. 증강을 고르면 끝.</summary>
        AugmentIntro = 6,

        /// <summary>6. 이후 안내 없음.</summary>
        Done = 100,
    }

    /// <summary>
    /// 마을 1 튜토리얼 진행 (T-025, 레벨 §5). 화면과 분리된 순수 로직 — 테스트는 서비스만으로 돌린다.
    /// - 각 단계는 그 단계에서 안내한 조작(이벤트)으로만 넘어간다.
    /// - 1~4-1단계 동안은 첫 증강 화면을 잡아 둔다(AugmentHold true) → 납품 → 복구율 연출 → 증강 화면 순서를 지킨다.
    /// - 단계가 바뀔 때마다 저장소에 기록한다. 다시 켜면 저장 단계와 주문 진행을 맞춘다 (주문 1을 이미 냈으면 증강 안내 또는 끝).
    /// - 튜토리얼 마을이 아니거나 이미 끝났으면 아무 안내도 하지 않는다 (주문 2부터 안내 없음).
    /// </summary>
    public sealed class TutorialFlow : IDisposable
    {
        private readonly TutorialScript _script;
        private readonly ITutorialProgressStore _store;

        private BoardModel _board;
        private OrderService _orders;
        private AugmentTriggerService _triggers;
        private GeneratorService _generators;
        private bool _holding;

        public TutorialFlow(TutorialScript script, ITutorialProgressStore store)
        {
            _script = script != null ? script : TutorialScript.DefaultInstance;
            _store = store ?? new MemoryTutorialProgressStore();
            Step = Normalize(_store.LoadStep());
        }

        public TutorialScript Script => _script;

        /// <summary>현재 단계 (튜토리얼 마을이 아니어도 저장된 단계를 그대로 보여 준다).</summary>
        public TutorialStep Step { get; private set; }

        public bool IsFinished => Step == TutorialStep.Done;

        /// <summary>지금 이 마을에서 안내 중이다.</summary>
        public bool IsActive => _orders != null && !IsFinished;

        /// <summary>복구율 연출에 보여 줄 복구율 (납품 직후 값).</summary>
        /// <summary>튜토리얼 주문으로 받은 골드 (RestoreFx 단계 문구: "골드 +N! [홈]에서 마을을 고쳐요").</summary>
        public int LastOrderGold { get; private set; }

        /// <summary>납품 단계 전에는 주문 패널(납품 버튼)을 막는다.</summary>
        public bool BlocksDelivery => IsActive && Step < TutorialStep.Deliver;

        /// <summary>첫 증강 화면을 잡아 두는 중이다 (AugmentHold 로 알린 마지막 값).</summary>
        public bool IsHoldingAugment => _holding;

        /// <summary>
        /// 증강 화면 잡기/놓기 (BoardScreenController.SetAugmentScreenHold). 놓을 때 대기 중인 증강 요청이 있으면 받는 쪽이 화면을 연다.
        /// </summary>
        public Action<bool> AugmentHold { get; set; }

        /// <summary>단계가 바뀌었다 (안내 화면 갱신).</summary>
        public event Action<TutorialStep> StepChanged;

        public GeneratorService Generators => _generators;

        private static TutorialStep Normalize(int raw)
        {
            if (raw == (int)TutorialStep.Done) return TutorialStep.Done;
            if (raw < (int)TutorialStep.OrderIntro || raw > (int)TutorialStep.AugmentIntro) return TutorialStep.NotStarted;
            return (TutorialStep)raw;
        }

        // ───────── 연결 ─────────

        /// <summary>
        /// 마을 1개에 연결한다 (마을 시작·저장 복원 직후, 보드 조작 전). 튜토리얼 마을이 아니면 연결만 풀고 false.
        /// generators 는 늦게 만들어지면 AttachGenerators 로 붙인다.
        /// </summary>
        public bool Bind(string villageId, BoardModel board, OrderService orders, AugmentTriggerService triggers,
            GeneratorService generators = null)
        {
            Unbind();
            if (IsFinished || orders == null || villageId != _script.villageId) return false;
            _board = board;
            _orders = orders;
            _triggers = triggers;
            if (_board != null) _board.Merged += OnMerged;
            _orders.OrderCompleted += OnOrderCompleted;
            if (_triggers != null) _triggers.RequestResolved += OnAugmentResolved;
            AttachGenerators(generators);
            Reconcile();
            return true;
        }

        public void AttachGenerators(GeneratorService generators)
        {
            if (ReferenceEquals(_generators, generators)) return;
            if (_generators != null) _generators.Produced -= OnProduced;
            _generators = generators;
            if (_generators != null && _orders != null) _generators.Produced += OnProduced;
        }

        public void Unbind()
        {
            if (_board != null) _board.Merged -= OnMerged;
            if (_orders != null) _orders.OrderCompleted -= OnOrderCompleted;
            if (_triggers != null) _triggers.RequestResolved -= OnAugmentResolved;
            if (_generators != null) _generators.Produced -= OnProduced;
            _board = null;
            _orders = null;
            _triggers = null;
            _generators = null;
            SetHold(false);
        }

        public void Dispose() => Unbind();

        /// <summary>저장 단계와 주문 진행을 맞춘다 (앱 재시작·디버그로 진행이 어긋난 경우).</summary>
        private void Reconcile()
        {
            bool orderDone = _orders.Progress.GetStatus(_script.orderNo) == OrderStatus.Completed;
            TutorialStep target = Step;
            if (orderDone)
            {
                // 납품은 끝났다 (다시 켬) → 첫 증강을 아직 고르지 않았으면 증강 안내, 아니면 끝.
                // 증강 화면은 마을 연결 중(입장 처리)에 이미 열렸으므로 복구율 연출은 다시 하지 않는다.
                bool firstAugmentPending = _triggers != null && _triggers.ResolvedCount == 0 && _triggers.HasPendingRequest;
                target = firstAugmentPending ? TutorialStep.AugmentIntro : TutorialStep.Done;
            }
            else
            {
                if (target == TutorialStep.NotStarted || target > TutorialStep.Deliver) target = TutorialStep.OrderIntro;
            }
            SetStep(target, force: true);
            if (Step == TutorialStep.Merge) CheckMergeDone();
        }

        // ───────── 조작 ─────────

        /// <summary>1단계 안내를 눌렀다 (안내 상자 탭). 1단계가 아니면 무시하고 false.</summary>
        public bool ConfirmOrderIntro()
        {
            if (!IsActive || Step != TutorialStep.OrderIntro) return false;
            SetStep(TutorialStep.TapGenerator);
            return true;
        }

        /// <summary>4-1단계 복구율 안내를 눌렀다 (T-098: 시간이 아니라 터치로 넘긴다). 4-1단계가 아니면 무시하고 false.</summary>
        public bool ConfirmRestoreFx()
        {
            if (!IsActive || Step != TutorialStep.RestoreFx) return false;
            SetStep(TutorialStep.AugmentIntro);
            return true;
        }

        /// <summary>지금 단계가 안내 상자를 눌러 넘기는 단계다 (주문 소개·복구율). 나머지는 안내한 조작으로 넘어간다.</summary>
        public bool IsTapStep => IsActive && (Step == TutorialStep.OrderIntro || Step == TutorialStep.RestoreFx);

        /// <summary>안내 상자 터치로 지금 단계를 넘긴다 (주문 소개·복구율 단계만).</summary>
        public bool ConfirmTapStep() => Step == TutorialStep.OrderIntro ? ConfirmOrderIntro() : ConfirmRestoreFx();

        private void OnProduced(string genId, UnityEngine.Vector2Int cell, ItemRef item)
        {
            if (!IsActive || Step != TutorialStep.TapGenerator || genId != _script.generatorId) return;
            SetStep(TutorialStep.Merge);
            CheckMergeDone();
        }

        private void OnMerged(MergeEvent e)
        {
            if (!IsActive || Step != TutorialStep.Merge) return;
            CheckMergeDone();
        }

        /// <summary>머지 단계: 주문을 낼 아이템이 보드에 있으면 다음 (이전 단계에서 미리 겹쳤어도 넘어간다).</summary>
        private void CheckMergeDone()
        {
            if (Step == TutorialStep.Merge && _orders.CanDeliver(_script.orderNo)) SetStep(TutorialStep.Deliver);
        }

        private void OnOrderCompleted(OrderCompletedEvent e)
        {
            if (!IsActive || e.OrderNo != _script.orderNo || Step >= TutorialStep.RestoreFx) return;
            LastOrderGold = e.GoldGranted;
            SetStep(TutorialStep.RestoreFx);
        }

        private void OnAugmentResolved(AugmentRequest request, string augId)
        {
            if (!IsActive || Step != TutorialStep.AugmentIntro) return;
            SetStep(TutorialStep.Done);
        }

        // ───────── 단계 ─────────

        private void SetStep(TutorialStep step, bool force = false)
        {
            if (step == TutorialStep.AugmentIntro && _triggers != null && !_triggers.HasPendingRequest)
                step = TutorialStep.Done; // 첫 증강이 없는 데이터 → 안내 끝
            bool changed = step != Step;
            Step = step;
            if (changed || force) _store.SaveStep((int)step);
            ApplyHold();
            if (changed || force) StepChanged?.Invoke(step);
        }

        private void ApplyHold() => SetHold(IsActive && Step < TutorialStep.AugmentIntro);

        private void SetHold(bool hold)
        {
            if (_holding == hold) return;
            _holding = hold;
            AugmentHold?.Invoke(hold);
        }

        // ───────── 안내 문구 ─────────

        /// <summary>지금 단계의 안내 문구 (보드 위 안내 상자). 증강 단계·끝은 빈 문자열.</summary>
        /// <summary>
        /// 12-10 가십하버식: 튜토리얼 생산기가 아직 조각이다 → 2단계에서 먼저 조각 2개를 겹치게 안내한다
        /// (단계 값은 그대로 TapGenerator — 저장 파일 단계 번호를 바꾸지 않는다).
        /// </summary>
        public bool NeedsAssembly
        {
            get
            {
                if (_board == null) return false;
                foreach (var pair in _board.Pieces())
                    if (pair.Value.IsFragment && pair.Value.GenId == _script.generatorId) return true;
                return false;
            }
        }

        public string CurrentText
        {
            get
            {
                if (!IsActive) return "";
                switch (Step)
                {
                    case TutorialStep.OrderIntro: return _script.orderIntroText;
                    case TutorialStep.TapGenerator:
                        return NeedsAssembly ? _script.assembleText : _script.FormatTapGenerator(GeneratorService.EnergyPerProduction);
                    case TutorialStep.Merge: return _script.mergeText;
                    case TutorialStep.Deliver: return _script.deliverText;
                    case TutorialStep.RestoreFx: return _script.FormatRestore(LastOrderGold);
                    default: return "";
                }
            }
        }
    }
}
