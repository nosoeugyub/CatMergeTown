using System;
using UnityEngine;
using static Utill_Eum;

public class Facility : MonoBehaviour
{
    [SerializeField] private FacilityType _facilityType;
    public FacilityType Type => _facilityType;

    public void Initialize()
    {
        string key = _facilityType.ToString();

        // 🔧 [수정 2] 이미 존재하면 덮어쓰기 또는 유지
        if (!FacilityManager.Instance.FacilityData.ContainsKey(key))
        {
            FacilityManager.Instance.FacilityData.Add(key, new FacilityData());
        }
        else
        {
            // 🔧 [옵션 A] 기존 데이터 유지 (권장)
            //Debug.Log($"[Facility] 시설 이미 존재: {key} (기존 데이터 유지)");

            // 🔧 [옵션 B] 강제 초기화 (필요시 주석 해제)
            // FacilityData[key] = new FacilityData();
            // Debug.Log($"[Facility] 시설 재초기화: {key}");
        }
    }

    // 🔧 [추가] 씬 전환 시 초기화 메서드 (필요시 사용)
    public static void ClearAllFacilities()
    {
        FacilityManager.Instance.FacilityData?.Clear();
        Debug.Log("[Facility] 모든 시설 데이터 초기화");
    }

    public void SetLineController(LineController lineController)
    {
        string key = _facilityType.ToString();

        // 🔧 [추가] 키가 없으면 생성
        if (!FacilityManager.Instance.FacilityData.ContainsKey(key))
        {
            FacilityManager.Instance.FacilityData[key] = new FacilityData();
            //Debug.LogWarning($"[Facility] SetLineController: 키 없음, 생성함 - {key}");
        }

        FacilityManager.Instance.FacilityData[key].SetLineController(lineController);
        //Debug.Log($"[Facility] LineController 설정 완료: {key}");
    }
}

[Serializable]
public class FacilityType
{
    public FacilityKey facilityKey;
    public JuiceType juiceType;

    public override string ToString()
    {
        return $"{facilityKey}_{juiceType}";
    }

    // 🔧 [추가] Equals 오버라이드 (Dictionary 키 비교 안정화)
    public override bool Equals(object obj)
    {
        if (obj is FacilityType other)
        {
            return facilityKey == other.facilityKey && juiceType == other.juiceType;
        }
        return false;
    }

    public override int GetHashCode()
    {
        return ToString().GetHashCode();
    }
}

[Serializable]
public class FacilityData
{
    public bool isBuildComplete = false;
    public int upgradeLevel = -1;
    public LineController lineController;

    public void IsBuild()
    {
        isBuildComplete = true;
        upgradeLevel = 0;
        //Debug.Log($"[FacilityData] 건설 완료, Level: {upgradeLevel}");
    }

    public void SetLineController(LineController lineController)
    {
        this.lineController = lineController;
        //Debug.Log($"[FacilityData] LineController 할당됨: {lineController != null}");
    }

    public void Upgrade()
    {
        if (!isBuildComplete)
        {
            Debug.LogWarning("[FacilityData] 건설 미완료 상태에서 업그레이드 시도");
            return;
        }
        upgradeLevel += 1;
        //Debug.Log($"[FacilityData] 업그레이드 완료, Level: {upgradeLevel}");
    }
}