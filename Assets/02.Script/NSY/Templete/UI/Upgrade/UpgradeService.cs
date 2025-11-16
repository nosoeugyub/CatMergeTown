using DG.Tweening.Core.Easing;
using UnityEngine;
using static Utill_Eum;
// using YourCurrencySystem; // 💡 실제 재화 관리 클래스의 네임스페이스

public class UpgradeService : MonoBehaviour
{
    public static UpgradeService Instance { get; private set; }

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // ❌ private int playerMoney = 10000; (하드코딩된 값 대신 실제 재화 시스템 사용)

    /// <summary>
    /// 업그레이드 요청을 처리하고 성공 여부를 bool로 반환합니다. (홀드 로직용)
    /// </summary>
    /// <returns>업그레이드 성공 시 true, 실패(재화/만렙) 시 false</returns>
    public bool RequestUpgrade(UpgradeData buildingData, Utill_Eum.UpgradeItemType key, UpgradeUIContent uiContent , BaseCraft _basecraft)
    {
        // 1. 다음 레벨 정보 예측
        UpgradeItem nextItem = buildingData.GetUpgradeItem(key);

        // 2. 조건 확인 (만렙)
        // (UpgradeData에 CanUpgrade 같은 만렙 확인 메서드가 있다고 가정)
        if (!buildingData.CanUpgrade(key))
        {
            Debug.Log($"[Upgrade Failed] 최대 레벨 도달: {key}");
            // 💡 실패해도 UI 갱신은 필수 (버튼 비활성화를 위해)
            if (uiContent != null) uiContent.UpdateDisplay();
            return false; // 👈 실패 반환
        }

        // 3. 조건 확인 (재화)
        // 💡 실제 재화 시스템(GameManager 등)을 연동해야 합니다.
        LargeNumber currentGold = CurrencyManager.Instance.GetAmount(CurrencyType.Money);
        if (currentGold < nextItem.Cost)
        {
            Debug.Log($"[Upgrade Failed] 재화 부족: {nextItem.Cost} 필요.");
            // 💡 실패해도 UI 갱신은 필수 (버튼 비활성화를 위해)
            if (uiContent != null) uiContent.UpdateDisplay();
            return false; // 👈 실패 반환
        }

        // 4. 모든 조건 충족 (업그레이드 실행)

        // A. 재화 차감 (TrySpendMoney 같은 안전한 함수 사용 권장)
        CurrencyManager.Instance.SubtractCurrency(CurrencyType.Money, nextItem.Cost);
        // B. 데이터 갱신
        buildingData.ApplyUpgrade(key);

        //업그레이드 이펙트 + 연출
        Vector3 _tmeppos = Utill_Standard.vector3one;
        switch (buildingData.BuildingType)
        {
            case FacilityKey.FruitZone:
                break;
            case FacilityKey.JuiceMaker:
                _tmeppos = CraftManager.Instance.GetJuiceMaker(_basecraft.CraftNumber).gameObject.transform.position;
                break;
            case FacilityKey.DisplayStand:
                break;
            case FacilityKey.SalesCounter:
                break;
        }
        //이펙트
        GameObject particle = ObjectPool.Instance.GetObjectFromPool(Utill_String.BlenderUpgradeParticle);
        //_tmeppos.z = -0.34f;
        //_tmeppos.y = -0.5f;
        particle.transform.SetParent(CraftManager.Instance.GetJuiceMaker(_basecraft.CraftNumber).transform);
        particle.transform.localPosition = new Vector3(0, -.5f, 0);
        particle.transform.localRotation = Quaternion.identity;
        //particle.transform.position = _tmeppos;
        particle.gameObject.SetActive(true);
        _ = ObjectPool.Instance.ReturnObjectToPool(particle, 2f);

        // C. 데이터 영구 저장 (필요시)
        // SaveManager.Instance.SaveUpgradeData(buildingData);

        // D. UI 갱신 
        if (uiContent != null) uiContent.UpdateDisplay();

        // E. 이벤트 방송
        GameEventManager.UpgardeComplete_Handler(buildingData);

        // F. 성공 반환
        return true; // 👈 성공 반환
    }
}