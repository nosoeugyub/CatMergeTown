// Scripts/Equipment/IEquipable.cs
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public interface IPlayerable
{
     float InteractionRange { get; set; } //플레이어 상호작용을 + 해주는 오브젝트

    // 장비 데이터 설정 (초기화)
    void Initialize(EquipmentData data);

    // 장비 사용 로직 (DOTween, 이펙트 포함)
    IEnumerator UseTool(ActionType action, IInteractable target, Action onActionComplete);

    EquipmentType GetType();

    // 장착 시
    void OnEquip();

    // 해제 시
    void OnUnequip();
}