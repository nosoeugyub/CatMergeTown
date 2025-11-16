using UnityEngine;

public class Orchard_GrowingState : ZoneState
{
    public Orchard_GrowingState(HarvestableZone zone) : base(zone) { }

    private float _growthTimer;      // 1단계: 나무/과일 성장 타이머
    private float _dropDelayTimer; // 2단계: 과일 드랍 대기 타이머
    private bool _isGrowthComplete;  // 성장 완료 플래그 (중복 실행 방지)

    // 성장을 마친 나무의 수를 세는 카운터
    private int _grownTreeCount;



    public override void Enter()
    {
        // 1. 타이머 및 플래그 초기화
        _growthTimer = zone.growthTime;
        _dropDelayTimer = zone.postGrowthDelay; // Zone에 설정된 'N초'
        _isGrowthComplete = false;


        //// 나무가 하나도 없으면 즉시 완료 처리
        //if (zone.requiredProgress == 0)
        //{
        //    _isGrowthComplete = true;
        //    return;
        //}

        // 2. 모든 나무(zoneInteractables)에게 "성장 시작" 신호를 보냅니다.
        //    (나무들이 이 신호를 받아 2단계 성장 애니메이션을 스스로 시작합니다)
        foreach (var interactable in zone.zoneInteractables)
        {
            interactable.GetComponent<IZoneInteractable>()?.OnZoneStateChanged(Utill_Eum.ZoneStateEvent.CoconutGrowing, OnSingleTreeGrowthComplete);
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
            //해당 플레이어는 일반 행동을 돌아가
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
            _isGrowthComplete = true; // ⭐️ 이 플래그가 true로 바뀌는 유일한 곳입니다.
        }

        foreach (var interactable in zone.zoneInteractables)
        {
            interactable.GetComponent<FruitTree>()?.KickTrigger.gameObject.SetActive(true);
        }
    }

    public override void Execute()
    {
        // 1단계: 모든 나무의 성장이 완료될 때까지 아무것도 하지 않고 대기
        // (_isGrowthComplete 플래그는 오직 OnSingleTreeGrowthComplete 콜백에 의해서만 true가 됩니다)
        if (!_isGrowthComplete)
        {
            return; // 아직 모든 나무의 성장이 끝나지 않았으므로, 여기서 함수를 종료하고 다음 프레임을 기다립니다.
        }
        else
        {
           // zone.ChangeState(new Orchard_CollectingState(zone));
        }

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