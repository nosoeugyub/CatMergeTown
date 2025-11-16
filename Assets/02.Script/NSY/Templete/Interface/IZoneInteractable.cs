using System;
using UnityEngine;
using static Utill_Eum;

public interface IZoneInteractable
{
    /// <summary>
    /// 이 오브젝트가 속한 부모 Zone을 설정합니다.
    /// </summary>
    void SetParentZone(HarvestableZone zone);

    /// <summary>
    /// Zone의 상태가 변경될 때 호출되어, 자신을 활성화/비활성화/변경합니다.
    /// </summary>
    void OnZoneStateChanged(ZoneStateEvent stateName, Action onComplete = null);
}