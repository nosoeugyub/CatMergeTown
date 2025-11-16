using Unity.VisualScripting;
using UnityEngine;
using static Utill_Eum;
//업그레이드 ui (연출포함야여 띄우는 트리거)
public class UpgradetTriggerAction : TriggerAction
{
    public BaseCraft craft;
    GameObject UI_FacilityUpgrade_obj;
    private bool _isInit = false;
    private bool _pooling = false;

    public void OnEnable()
    {
        if (_pooling == false)
        {
            _pooling = true;
            
            return;
        }
        if (_isInit) return;
        _isInit = true;
        UI_FacilityUpgrade_obj = ObjectPool.Instance.GetObjectFromPool(PoolType.UI_FacilityUpgrade.ToString());
        BuildingUpgradeUI ui = UI_FacilityUpgrade_obj.GetComponent<BuildingUpgradeUI>();
        ui.Set_Craft(craft);
        //ui 셋팅 초기화 현재 건물의 데이터값으로 초기화 //부모 오브젝
        ui.SetDataAndRefresh(craft._Upgradedata);
        //하단에서 생성 0.1초만에 원하는 위치로 나오게됨

        ObjectPool.Instance.ReturnObjectToPool(UI_FacilityUpgrade_obj);
        UI_FacilityUpgrade_obj = null;
    }

    public override void Execute(GameObject activator)
    {
        if (_isInit == true && UI_FacilityUpgrade_obj == null)
        {
            UI_FacilityUpgrade_obj = ObjectPool.Instance.GetObjectFromPool(PoolType.UI_FacilityUpgrade.ToString());
            BuildingUpgradeUI ui = UI_FacilityUpgrade_obj.GetComponent<BuildingUpgradeUI>();
            ui.Set_Craft(craft);
            //ui 셋팅 초기화 현재 건물의 데이터값으로 초기화 //부모 오브젝
            ui.SetDataAndRefresh(craft._Upgradedata);
            //하단에서 생성 0.1초만에 원하는 위치로 나오게됨
            ui.Open();

            
            
        }
        else
        {
            return;
        }
    }


    public override void Stop(GameObject activator)
    {
        BuildingUpgradeUI ui = UI_FacilityUpgrade_obj.GetComponent<BuildingUpgradeUI>();
        ui.Close();
        ObjectPool.Instance.ReturnObjectToPool(UI_FacilityUpgrade_obj);
        UI_FacilityUpgrade_obj = null;


        //업그레이드 튜토리얼끝
        //딸기블랜더 업그레이드 튜토리얼
        GameEventManager.NotifyTutorialConditionMet(
TutorialCondition.StrawberryJuiceMaker_8,
TutorialAction.Upgrade // 
   );
    }
}