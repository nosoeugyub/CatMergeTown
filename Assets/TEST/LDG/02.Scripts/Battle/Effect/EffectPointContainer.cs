
using System.Collections.Generic;
using UnityEngine;
using static GlobalEnum;

//이펙트를 적용해야 하는 경우 적용할 이펙트에 대한 위치 정보를 관리해주는 클래스(저장 및 반환)
//현재는 무기타입 별 파티클 포인트만 적용합니다.(enum 타입을 변환해서 좀 더 범용적으로 사용가능)
public class EffectPointContainer : MonoBehaviour
{
    //실제 게임 로직에서 사용할 딕셔너리
    private Dictionary<WeaponType, Transform> pointDict;


    private void Awake()
    {
        RefreshPoints();
    }

    /// <summary>
    /// 하위 오브젝트들을 검색해서 타입을 키값으로 딕셔너리에 등록함
    /// </summary>
    [ContextMenu("Auto Find Points")] // 인스펙터 우클릭으로도 실행 가능
    public void RefreshPoints()
    {
        pointDict = new Dictionary<WeaponType, Transform>();

        // 내 하위(자식, 자손 포함)에 있는 모든 EffectPoint 컴포넌트를 찾음
        EffectPoint[] foundPoints = GetComponentsInChildren<EffectPoint>(true); // true: 비활성화된 오브젝트도 포함

        foreach (var point in foundPoints)
        {
            if (pointDict.ContainsKey(point.type))
            {
                Debug.LogWarning($"[EffectPointContainer] 중복된 타입 발견: {point.type} (무시됨)");
                continue;
            }

            pointDict.Add(point.type, point.transform);
        }

        Debug.Log($"[EffectPointContainer] {pointDict.Count}개의 포인트가 등록되었습니다.");
    }

    /// <summary>
    /// 타입 별 파티클을 생성시킬 위치 반환
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public Transform GetParticlePoint(WeaponType type)
    {
        if (pointDict.TryGetValue(type, out Transform point))
        {
            return point;
        }

        // 예외 처리: 설정 안 된 경우 그냥 플레이어 위치 반환
        Debug.LogWarning($"{type} 타입에 대한 파티클 위치가 설정되지 않았습니다. 플레이어 위치를 반환합니다.");
        return this.transform;
    }
}