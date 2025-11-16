using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 💡 Strategy Pattern의 인터페이스
public interface IActionStrategy
{
    /// <summary>
    /// 도구의 고유 액션을 수행합니다.
    /// </summary>
    /// <param name="data">도구의 EquipmentData</param>
    /// <param name="userTransform">도구를 사용하는 주체(플레이어/직원)의 Transform</param>
    /// <param name="targets">PlayerInteraction이 탐지한 상호작용 가능 대상 목록</param>
    /// <param name="onComplete">액션 완료 시 호출될 콜백</param>
    IEnumerator ExecuteAction(EquipmentData data, Transform userTransform, IInteractable targets, Action onComplete);
}