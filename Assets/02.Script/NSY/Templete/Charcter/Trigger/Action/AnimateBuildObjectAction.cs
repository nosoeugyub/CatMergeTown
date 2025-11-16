// Scripts/Triggers/Actions/AnimateBuildObjectAction.cs (최종 수정본)
using ALBUSDEV.Sound;
using DB;
using DG.Tweening;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public class AnimateBuildObjectAction : TriggerAction
{
    [Header("Facility")]
    [SerializeField] private Facility _facility;

    [Header("생성할 건물 또는 오브젝트의 '프리팹(Prefab)'을 연결하세요.")]
    public PoolType buildingPrefab; // 변수 이름을 더 명확하게 변경

    [Header("생성한 건물이 등장할 위치")]
    [SerializeField] private Transform _spawnTrf;

    [Header("나타나는 데 걸리는 시간")]
    public float buildDuration = 1f;

    public GameObject GenerateFacility()
    {
        string key = default;
        string[] tempKey = null;
        switch(buildingPrefab)
        {
            case PoolType.AppleDisplayStand:
            case PoolType.BlueberryDisplayStand:
            case PoolType.CoconutDisplayStand:
            case PoolType.LemonDisplayStand:
            case PoolType.StrawberryDisplayStand:
                tempKey = buildingPrefab.ToString().Split("DisplayStand");
                key = $"[{tempKey[0]}]DisplayStand";
                break;
            case PoolType.AppleJuiceMaker:
            case PoolType.BlueberryJuiceMaker:
            case PoolType.CoconutJuiceMaker:
            case PoolType.LemonJuiceMaker:
            case PoolType.StrawberryJuiceMaker:
                tempKey = buildingPrefab.ToString().Split("JuiceMaker");
                key = $"[{tempKey[0]}]JuiceMaker";
                break;
            default:
                key = buildingPrefab.ToString();
                break;
        }

        GameObject newBuilding = ObjectPool.Instance.GetObjectFromPool(key);
        newBuilding.transform.position = _spawnTrf.position;
        newBuilding.transform.rotation = _spawnTrf.rotation;
        newBuilding.SetActive(true);

        if (newBuilding.TryGetComponent(out LineController lineController))
        {
            _facility.SetLineController(lineController);
        }

        List<HarvestableZone> harvestablesZones = new List<HarvestableZone>(newBuilding.GetComponentsInChildren<HarvestableZone>()); 
        foreach (var zone in harvestablesZones) 
        { 
            zone.InitializeZone(); 
        }

        BaseCraft caft;
        if (newBuilding.TryGetComponent<BaseCraft>(out caft))
        {
            if (caft != null)
            {
                CraftManager.Instance.AddCraft(caft);
            }
        }

        return newBuilding;
    }

    private void GenerateEffect()
    {
        if (buildingPrefab == PoolType.SalesCounter) return;
        GameObject effect = ObjectPool.Instance.GetObjectFromPool(Utill_String.Confeti_fx);
        effect.transform.position = _spawnTrf.transform.position;
        effect.SetActive(true);
        _ = ObjectPool.Instance.ReturnObjectToPool(effect, 2f);
    }

    public override void Execute(GameObject activator)
    {
        // 1. 생성할 프리팹이나, 트리거(activator)가 비어있는지 안전하게 확인합니다.
        if (/*buildingPrefab == null ||*/ activator == null)
        {
            Debug.LogError(/*"Building Prefab 또는 */"Activator가 지정되지 않았습니다!");
            return;
        }

        // 2. 생성될 위치와 회전값을 'activator'(트리거 자신)의 것으로 설정합니다.
        //Vector3 spawnPosition = this.gameObject.transform.position;
        //spawnPosition.y = 0.5f;
        //Quaternion spawnRotation = this.gameObject.transform.rotation;

        // 3. 지정된 위치와 회전값으로 프리팹의 '복제품(Instance)'을 생성합니다.
        GameObject newBuilding = GenerateFacility();
        GenerateEffect();


        //미션체크1 //해당 데이터 의 과일에따라  missionClearCondition_Target.Strawberry 할당
        //미션체크2 /해당 건설 데이터가 블랜더면 BuildJuiceBlender 진열대면 /BuildDisplay
        HandleMissionReport();

        // 4. 생성된 복제품(newBuilding)에 애니메이션을 적용합니다.
        // (프리팹의 스케일 값을 기준으로 애니메이션을 실행하는 것이 더 안정적입니다.)
        Vector3 originalScale = newBuilding.transform.localScale;
        newBuilding.transform.localScale = Vector3.zero;
        newBuilding.transform.DOScale(originalScale, buildDuration).SetEase(Ease.OutBounce);


        //튜토리얼 체크
        switch (buildingPrefab)
        {
            case PoolType.BlueBerryTreeZone:
                break;
            case PoolType.LemonTreeZoneGroup:
                break;
            case PoolType.AppleJuiceMaker:
                break;
            case PoolType.StrawberryJuiceMaker:
                GameEventManager.NotifyTutorialConditionMet(
                    TutorialCondition.StrawberryJuiceMaker_0,
                    TutorialAction.BuildJuiceBlender);
                break;
            case PoolType.BlueberryJuiceMaker:
                break;
            case PoolType.LemonJuiceMaker:
                break;
            case PoolType.CoconutJuiceMaker:
                break;
            case PoolType.SalesCounter:
                break;
            case PoolType.AppleDisplayStand:
                break;
            case PoolType.StrawberryDisplayStand:
                GameEventManager.NotifyTutorialConditionMet(
                  TutorialCondition.StrawberryJuiceDisplay_1,
                  TutorialAction.BuildDisplay);
                break;
            case PoolType.BlueberryDisplayStand:
                break;
            case PoolType.LemonDisplayStand:
                break;
            case PoolType.CoconutDisplayStand:
                break;
            
        }


        //// 5. 이 액션은 한 번만 실행되어야 하므로, 트리거 자체를 비활성화합니다.
        //if (newBuilding.TryGetComponent(out LineController lineController))
        //{
        //    _facility.SetLineController(lineController);
        //}

        ////6 craftmanager에게 할당
        //BaseCraft caft;
        //if (newBuilding.TryGetComponent<BaseCraft>(out caft))
        //{
        //    if (caft != null)
        //    {
        //        CraftManager.Instance.AddCraft(caft);
        //    }
        //}

        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Build, this.transform.position);
        GetComponent<ProgressTriggerZone>().canvas.gameObject.SetActive(false);
    }

    public override void Stop(GameObject activator)
    {
        //throw new System.NotImplementedException();
    }
    /// <summary>
    /// 이 시설(Facility)의 건설 정보를 미션 매니저에게 보고합니다.
    /// </summary>
    public void HandleMissionReport()
    {
        MissionClearConditionType actionType = MissionClearConditionType.Seed;
        missionClearCondition_Target targetType = missionClearCondition_Target.Strawberry;

        // 미션체크2: 이 건물이 블렌더인지, 진열대인지 확인
        switch (_facility.Type.facilityKey)
        {
            case FacilityKey.FruitZone:
                actionType = MissionClearConditionType.ZoneOpen;
                break;
            case FacilityKey.JuiceMaker:
                actionType = MissionClearConditionType.BuildJuiceBlender;
                break;
            case FacilityKey.DisplayStand:
                actionType = MissionClearConditionType.BuildDisplay;
                break;
            case FacilityKey.SalesCounter:
                break;
        }
        switch (_facility.Type.juiceType)
        {
            case JuiceType.None:
                targetType = missionClearCondition_Target.Apple;
                break;
            case JuiceType.Apple:
                targetType = missionClearCondition_Target.Apple;
                break;
            case JuiceType.Strawberry:
                targetType = missionClearCondition_Target.Strawberry;
                break;
            case JuiceType.Blueberry:
                targetType = missionClearCondition_Target.Blueberry;
                break;
            case JuiceType.Lemon:
                targetType = missionClearCondition_Target.Lemon;
                break;
            case JuiceType.Coconut:
                targetType = missionClearCondition_Target.Coconut;
                break;
        }


        if (TryGetComponent(out MissionTriggerSystem missionTrigger))
        {
            missionTrigger.OnComplete();
        }
        //// 미션 리포트 실행
        //GameEventManager.ReportAction(
        //    actionType, // 예: BuildJuiceBlender
        //    targetType, // 예: Strawberry
        //    1           // 1회 건설
        //);

    }
}