// Farming_GrowingState.cs (수정 완료)
using System.Collections.Generic; // ⭐️ List<IInteractable>을 위해 추가
using UnityEngine;

public class Farming_GrowingState : ZoneState
{
    public Farming_GrowingState(HarvestableZone zone) : base(zone) { }

    private float _growthTimer;      // 1단계: 나무/과일 성장 타이머
    private float _dropDelayTimer; // 2단계: 과일 드랍 대기 타이머

    private bool _isFruitDropped;  // 과일 드랍 완료 플래그 (중복 실행 방지)

    // 성장을 마친 나무의 수를 세는 카운터
    private int _grownTreeCount;

    public override void Enter()
    {
        // 1. 타이머 및 플래그 초기화
        _growthTimer = zone.growthTime;
        _dropDelayTimer = zone.postGrowthDelay; // Zone에 설정된 'N초'
        zone.IsGrowthComplete = false;
        _grownTreeCount = 0; // ⭐️ 카운터 초기화
        _isFruitDropped = false;

        // 나무가 하나도 없으면 즉시 완료 처리
        if (zone.requiredProgress == 0)
        {
            zone.IsGrowthComplete = true;
            return;
        }

        // 2. 모든 나무(zoneInteractables)에게 "성장 시작" 신호를 보냅니다.
        foreach (var interactable in zone.zoneInteractables)
        {
            interactable.GetComponent<IZoneInteractable>()?.OnZoneStateChanged(Utill_Eum.ZoneStateEvent.GrowingStart, OnSingleTreeGrowthComplete);
        }

        //해당영역안에 플레이어가 있다면
        if (zone.PlayerCararcterInZone != null)
        {
            //해당 플레이어는 일반 행동을 돌아가
            zone.PlayerCararcterInZone.UnequipTool();
            zone.PlayerCararcterInZone.ChangeAnimationState(Utill_Eum.CharacterAnimState.Idle);
        }

        if (zone.WorkerCharacterInZone != null)
        {
            //해당 워커는 일반 행동을 돌아가
            zone.WorkerCharacterInZone.UnequipTool();
            zone.WorkerCharacterInZone.ChangeAnimationState(Utill_Eum.CharacterAnimState.Idle);
        }
    }

    /// <summary>
    /// FruitTree의 TaskGauge가 완료될 때마다 호출되는 콜백 함수입니다.
    /// </summary>
    private void OnSingleTreeGrowthComplete()
    {
        _grownTreeCount++;
        Debug.Log($"나무 성장 완료: {_grownTreeCount}/{zone.requiredProgress}");

        // 모든 나무가 성장을 마쳤는지 확인
        if (_grownTreeCount >= zone.requiredProgress)
        {
            zone.IsGrowthComplete = true; // ⭐️ 이 플래그가 true로 바뀌는 유일한 곳입니다.
        }
    }

    public override void Execute()
    {
        // 1단계: 모든 나무의 성장이 완료될 때까지 대기
        if (!zone.IsGrowthComplete)
        {
            return; // 아직 성장이 안 끝났음
        }

        // 2단계: 성장이 모두 완료되면, 과일 드랍 대기 타이머 실행
        if (!_isFruitDropped)
        {
            _dropDelayTimer -= Time.deltaTime;
            if (_dropDelayTimer <= 0)
            {
                _isFruitDropped = true;

                // ⭐️ 1. 나무에서 드랍된 '모든 아이템의 목록'을 받아옵니다.
                List<IInteractable> allDroppedItems = TriggerFruitDropAndCleanup();

                // ⭐️ 2. 이 목록을 '수집 상태'의 생성자로 전달합니다.
                zone.ChangeState(new Farming_CollectingState(zone, allDroppedItems));
            }
        }
    }

    /// <summary>
    /// ⭐️ [수정] 모든 나무 객체를 순회하며 과일을 떨어뜨리도록 명령하고,
    /// ⭐️ '드랍된 아이템의 전체 목록'을 반환합니다.
    /// </summary>
    /// <returns>밭 전체에 드랍된 아이템의 List<IInteractable></returns>
    private List<IInteractable> TriggerFruitDropAndCleanup()
    {
        // ⭐️ 1. 드랍된 모든 아이템을 담을 리스트
        List<IInteractable> allDroppedItems = new List<IInteractable>();

        foreach (var interactable in zone.zoneInteractables)
        {
            var tree = interactable.GetComponent<FruitTree>();
            if (tree != null)
            {
                // ⭐️ 2. FruitTree의 DropFruitsAndDisable()이 반환하는
                // ⭐️ 아이템 리스트를 전체 목록에 추가(AddRange)합니다.
                allDroppedItems.AddRange(tree.DropFruitsAndDisable());
            }
        }

        // ⭐️ 3. 전체 목록을 반환합니다.
        return allDroppedItems;
    }

    public override void Exit()
    {
        // (새싹 비주얼 비활성화)
    }

    public override void OnProgressReport(Utill_Eum.ZoneStateEvent eventType, GameObject reporter) { }

    public override void OnPlayerTrigger(Character character, bool isEnter)
    {
        // 성장 중에는 플레이어가 할 일이 없으므로 도구 해제
        if (isEnter)
        {
            // (혹시 모르니 다른 도구 해제)
        }
    }
}