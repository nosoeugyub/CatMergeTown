using ALBUSDEV.Sound;
using System.Collections;
using UnityEngine;
using static Utill_Eum;

//발차기 , 물주기 등등 트리거
public class ProgressAction : TriggerAction
{
    public FruitTree _FruitTree;

    public string TriggerName;

    // ⭐️ [신규] 이 액션이 완료해야 할 "미션 액션 타입"
    [Header("미션 타입")]
    public MissionClearConditionType MissionActionType;
    public missionClearCondition_Target Missiontpye;

    [Header("트리거 진입 후 액션 시작까지의 지연 시간(초)")]
    public float delayInSeconds = 1.0f;

    [Header("게이지가 0에서 100%까지 차는 데 걸리는 시간(초)")]
    public float durationInSeconds = 3.0f;

    [Header("장착할 아이템(물뿌리게 킥..등등")]
    public EquipmentType type;


    private TaskGauge_Zone gaugePrefab;

    [Tooltip("게이지가 캐릭터 머리 위에 떠 있을 오프셋")]
    public float gaugeOffset;

    // 실행 중인 코루틴과 게이지를 추적하기 위한 변수
    private GameObject activeGaugeInstance;
    Coroutine runningCoroutines;
    // TriggerZone이 매 프레임 호출 (OnTriggerStay)
    public override void Execute(GameObject activator)
    {
        if (runningCoroutines != null)
        {
            return;
        }

        // 새 코루틴 시작
        Coroutine coroutine = StartCoroutine(ProgressCoroutine(activator));
        runningCoroutines = coroutine;
    }

    // TriggerZone이 호출 (OnTriggerExit)
    public override void Stop(GameObject activator)
    {
        // ★★★ [수정 2] 코루틴 강제 중지
        if (runningCoroutines != null)
        {
            StopCoroutine(runningCoroutines);
            runningCoroutines = null;
        }

        // ★★★ [수정 3] 중단 시 게이지가 남아있다면 강제 제거
        if (activeGaugeInstance != null)
        {
            ObjectPool.Instance.ReturnObjectToPool(activeGaugeInstance);
            activeGaugeInstance = null;
        }
    }

    private IEnumerator ProgressCoroutine(GameObject activator)
    {
        // 1. N초 지연
        yield return new WaitForSeconds(delayInSeconds);

        // 2. 캐릭터에게 못 움직이는 이벤트 발송 + 애니메이션 시작
        GameEventManager.CharacterStop_Handler(activator);
        activator.GetComponent<Character>()?.EquipTool(type);
        activator.transform.LookAt(_FruitTree.transform.position); //해당나무를 바라보게
        // 3. 게이지 생성 및 초기화
        GameObject gauge = ObjectPool.Instance.GetObjectFromPool(Utill_String.ZoneTaskGauge);
        gauge.transform.position = _FruitTree.parentZone._gaugeTrf.transform.position;
        gauge.transform.localScale = Utill_Standard.vector3one * 0.02f;
        gauge.gameObject.SetActive(true);
        TaskGauge_Zone zone = null;
        zone = gauge.GetComponent<TaskGauge_Zone>();
        //사운드
      //  _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Fruit_Drop, activator.transform.position);
        zone.Initialize(TriggerName, durationInSeconds,
            () => {

                ObjectPool.Instance.ReturnObjectToPool(gauge.gameObject);

                // ⭐️ [수정] 하드코딩된 'Watering' 대신
                // 인스펙터에서 설정한 MissionActionType을 사용합니다.
                if (type == EquipmentType.WateriongPot)
                {
                    GameEventManager.ReportAction(MissionClearConditionType.Watering, Missiontpye, 1);
                }
                else 
                {
                    GameEventManager.ReportAction(MissionActionType, Missiontpye, 1);
                }

                //존 상태 바꾸기
                //if (_FruitTree.parentZone != null && _FruitTree.parentZone.CurrentState is Orchard_WateringState)
                //{
                //    _FruitTree.parentZone.ChangeState(new Orchard_GrowingState(_FruitTree.parentZone));
                //}
                if (_FruitTree.parentZone != null && _FruitTree.parentZone.CurrentState is Orchard_GrowingState)
                {
                    TriggerFruitDropAndCleanup();
                    //_FruitTree.parentZone.ChangeState(new Orchard_CollectingState(_FruitTree.parentZone));
                    //_FruitTree.KickTrigger.gameObject.SetActive(true);//킥트리거 제거
                    //_FruitTree.WateringTrigger.gameObject.SetActive(false);//킥트리거 제거
                    //  _FruitTree.parentZone.ChangeState(new Orchard_WateringState(_FruitTree.parentZone));
                }
                CleanupAction(activator);
            }
          );


    }
    private void OnDisable()
    {
        // 트리거가 꺼질 때 실행 중이면 강제 중단
        if (runningCoroutines != null)
        {
            StopCoroutine(runningCoroutines);
            runningCoroutines = null;
        }

        // 게이지가 남아 있다면 풀에 반환
        if (activeGaugeInstance != null)
        {
            ObjectPool.Instance.ReturnObjectToPool(activeGaugeInstance);
            activeGaugeInstance = null;
        }
    }
    private void TriggerFruitDropAndCleanup()//나무에서 과일떨어트리기
    {
        _FruitTree.CoconutDrop();
        _FruitTree.KickTrigger.gameObject.SetActive(true);
        _FruitTree.parentZone.ChangeState(new Orchard_CollectingState(_FruitTree.parentZone));
    }

    // 액션이 중지되거나 완료되었을 때 공통 정리 작업
    private void CleanupAction(GameObject activator)
    {
        // 8. 캐릭터 다시 움직일 수 있도록 이벤트 발송
        GameEventManager.CharacterPlay_Handler(activator);

        activator.GetComponent<Character>()?.UnequipTool();
    }
}