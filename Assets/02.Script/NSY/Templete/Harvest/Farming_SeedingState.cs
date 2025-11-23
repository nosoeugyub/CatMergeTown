using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public class Farming_SeedingState : ZoneState
{
    // Zone 안에 있는 플레이어 캐릭터 참조
    private Character _playerCharacter;
    private Character _workerCharacter;
 
    

    // 이미 씨앗이 심어진 곳을 추적하기 위한 Set (중복 방지)
    private readonly HashSet<GameObject> _seededPlots = new HashSet<GameObject>();

    public Farming_SeedingState(HarvestableZone zone) : base(zone) { }

    public override void Enter()
    {
        Debug.Log("FarmingZone: 씨앗 심기 상태 진입");

        // 1. 진행 상황 및 추적용 Set 초기화
        zone.currentProgress = 0;
        zone.requiredProgress = zone.zoneInteractables.Count;
        _seededPlots.Clear();

        // 2. 모든 상호작용 지점을 '씨앗 심기 전' 상태로 설정
        foreach (var interactable in zone.zoneInteractables)
        {
            interactable.GetComponent<IZoneInteractable>()?.OnZoneStateChanged(Utill_Eum.ZoneStateEvent.SeedingEnter);
        }

        if (zone.PlayerCararcterInZone != null)
        {
            zone.PlayerCararcterInZone.Set_Speed(1f);
        }
    }

    public override void Execute()
    {
        if (zone.currentProgress >= zone.requiredProgress)
        {
            if (zone.PlayerCararcterInZone != null)
            {
                zone.PlayerCararcterInZone.Set_Speed(3);
            }
            Debug.Log("모든 씨앗을 심었습니다. 성장 상태로 전환합니다.");
            zone.ChangeState(new Farming_GrowingState(zone));
        }
        // 플레이어가 Zone 안에 없으면 아무것도 하지 않음
        if (zone.PlayerCararcterInZone == null && zone.WorkerCharacterInZone == null) return;

        // 모든 나무 자리를 순회
        foreach (var plot in zone.zoneInteractables)
        {
            // 아직 씨앗이 심어지지 않은 곳이라면
            if (!_seededPlots.Contains(plot))
            {
                if (zone.PlayerCararcterInZone != null)
                {
                    PlantSeeding(zone.PlayerCararcterInZone);
                }

                if (zone.WorkerCharacterInZone!= null)
                {
                    PlantSeeding(zone.WorkerCharacterInZone);
                }

                void PlantSeeding(Character character)
                {
                    // 플레이어와의 거리 계산
                    float distance = Vector3.Distance(character.transform.position, plot.transform.position);

                    // 플레이어가 설정된 반경(seedingRadius) 안에 들어왔다면
                    if (distance <= zone.seedingRadius)
                    {
                        // 해당 위치에 씨앗을 심는 로직 실행
                        PlantSeedAt(plot);
                    }
                }
            }
        }
    }

    public bool IsSeeding(GameObject zoneInteractable)
    {
        bool isSeeding = _seededPlots.Contains(zoneInteractable);

        return isSeeding;
    }

    //씨앗을 심는 로직
    private void PlantSeedAt(GameObject plot)
    {
        // 1. 이미 심었으면 중복 실행 방지
        if (_seededPlots.Contains(plot))
        {
            return;
        }

        // 2. Set에 먼저 추가
        _seededPlots.Add(plot);
        int currentSeedCount = _seededPlots.Count;
        //씨앗 이펙트
        if (zone.PlayerCararcterInZone != null && zone.PlayerCararcterInZone is PlayerController playerCtrl)
        {
            // 플레이어 주변에서 심어진 것인지 대략적인 거리 체크 (직원이 심는데 플레이어 몸에서 나가면 안 되니까)
            if (Vector3.Distance(playerCtrl.transform.position, plot.transform.position) <= zone.seedingRadius)
            {
                // 여기서 호출하면 CharacterSeeding.cs의 쿨타임(0.3초)에 맞춰서 촤르륵 나갑니다.
                playerCtrl.TriggerSeedingVisual();
            }
        }



        // ⭐️ [변경] 튜토리얼 매니저에서 "현재" 튜토리얼 정보를 가져옵니다.
        TutorialData currentTutorial = TutorialManager.Instance.GetCurrentTutorial();

        // 3. "진행도 텍스트" 이벤트 방송
        // ⭐️ [변경] "씨앗 N개 심기"(TutorialAction.Seeds) 튜토리얼이 *활성 상태*일 때만 방송합니다.
        if (currentTutorial != null && currentTutorial.Action == TutorialAction.Seeds)
        {
            GameEventManager.NotifySeedProgressUpdated(currentSeedCount, TutorialManager.Instance.SEED_TUTORIAL_GOAL);
        }

        #region 하나심기 튜토리얼로직
        // 4. "하나 심기" 튜토리얼 이벤트 (TutorialAction.Seed)
        // ⭐️ [변경] "씨앗 1개 심기"(TutorialAction.Seed) 튜토리얼이 *활성 상태*일 때만 방송합니다.
        if (currentTutorial != null && currentTutorial.Action == TutorialAction.Seed)
        {
            if (zone.Zone_FruitType == Utill_Eum.JuiceType.Strawberry &&
                      currentTutorial.Condition == TutorialCondition.Strawberry_9)
            {
                GameEventManager.NotifyTutorialConditionMet(
                  TutorialCondition.Strawberry_9, TutorialAction.Seed);
            }
        }
        #endregion

        // 5. "N개 심기 완료" 튜토리얼 이벤트 (TutorialAction.Seeds)
        // ⭐️ [변경] "씨앗 N개 심기"(TutorialAction.Seeds) 튜토리얼이 *활성 상태*이고, *목표 개수*를 채웠을 때 방송합니다.
        if (currentTutorial != null && currentTutorial.Action == TutorialAction.Seeds &&
            currentSeedCount == TutorialManager.Instance.SEED_TUTORIAL_GOAL)
        {
            if (zone.Zone_FruitType == Utill_Eum.JuiceType.Strawberry &&
                      currentTutorial.Condition == TutorialCondition.Strawberry_2)
            {
                Debug.Log("⭐️ 12개 씨앗 심기 튜토리얼 완료! (딸기)");
                GameEventManager.NotifyTutorialConditionMet(
                  TutorialCondition.Strawberry_2,
                  TutorialAction.Seeds
                );
            }
            // (필요하다면 다른 과일 N개 완료 조건도 추가...)
        }

        // 6. 씨앗 상태 변경 (튜토리얼과 무관하게 항상 실행)
        plot.GetComponent<IZoneInteractable>()?.OnZoneStateChanged(Utill_Eum.ZoneStateEvent.SeedingProgress);

        // 7. 미션 체크 (✅ 반드시 바깥에 있어야 함)
        missionClearCondition_Target tpye = missionClearCondition_Target.Coconut;
        switch (zone.Zone_FruitType)
        {
            case JuiceType.None:
                break;
            case JuiceType.Apple:
                tpye = missionClearCondition_Target.Apple;
                break;
            case JuiceType.Strawberry:
                tpye = missionClearCondition_Target.Strawberry;
                break;
            case JuiceType.Blueberry:
                tpye = missionClearCondition_Target.Blueberry;
                break;
            case JuiceType.Lemon:
                tpye = missionClearCondition_Target.Lemon;
                break;
            case JuiceType.Coconut:
                tpye = missionClearCondition_Target.Coconut;
                break;
            default:
                break;
        }

        // 8. 미션 리포트 (✅ 반드시 바깥에 있어야 함)
        GameEventManager.ReportAction(Utill_Eum.MissionClearConditionType.Seed, tpye, 1);
    }

    public override void Exit()
    {
        // 이 상태가 종료될 때, 플레이어가 여전히 Zone 안에 있다면 씨 뿌리기 애니메이션을 중지합니다.
        if (_playerCharacter != null)
        {
      
        }
    }

    /// <summary>
    /// 플레이어가 Zone에 들어오거나 나갈 때 애니메이션만 제어합니다.
    /// </summary>
    public override void OnPlayerTrigger(Character character, bool isEnter)
    {
        var animator = character.GetComponentInChildren<CharacterAnimator>();

        if (isEnter)
        {
            if (character.gameObject.layer == LayerMask.NameToLayer("Player"))
            {
                // 플레이어 진입  // 씨 뿌리는 애니메이션 시작
                _playerCharacter = character;
                _playerCharacter.EquipTool(Utill_Eum.EquipmentType.Seed);
                _playerCharacter.Set_Speed(1f);
            }
        }     
        else
        {
            // 플레이어 이탈
            if (character.gameObject.layer == LayerMask.NameToLayer("Player") && zone.PlayerCararcterInZone != null)
            {
                _playerCharacter?.UnequipTool();
                _playerCharacter = null;
            }

        }
    }

    public override void OnProgressReport(Utill_Eum.ZoneStateEvent eventType, GameObject reporter) { }

}

