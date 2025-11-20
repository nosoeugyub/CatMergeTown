// Scripts/Equipment/ToolComponent.cs
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public class ToolComponent : MonoBehaviour, IPlayerable
{
    [Header("연출에 사용될 위치(ex 청소기 입구..)")]
    public Transform Actiontr;

    public EquipmentType _epuipmenttpye; 
    public EquipmentData _data;

    // DOTween 연출을 위한 멤버 변수 (예시)
    public Transform _toolModelTrf; // 장비 모델의 Transform
    public float actionRadius; // 장비 영역 반지름

    private static readonly int MaxColliders = 60;
    private static Collider[] _resultsBuffer = new Collider[MaxColliders];

    public float _InteractionRange;
    public float InteractionRange { get => _InteractionRange; set => _InteractionRange = value; }

    public void Initialize(EquipmentData data)
    {
        _data = data;
        // 프리팹 인스턴스화 등 초기화 로직
        
    }

    public void OnEquip()
    {
        // 장착 시 로직 (예: 모델 활성화)
        gameObject.SetActive(true);
    }

    public void OnUnequip()
    {
        // 해제 시 로직 (예: 모델 비활성화)
        //gameObject.SetActive(false);
    }


    public IEnumerator UseTool(ActionType action, IInteractable targets, Action onActionComplete)
    {
        if (!_data.availableActions.HasFlag(action))
        {
            onActionComplete?.Invoke();
            yield break;
        }

        // 1. 장비 데이터로부터 전략 객체를 가져옵니다.
        IActionStrategy strategy = _data.GetStrategy();
        if (strategy == null)
        {
            onActionComplete?.Invoke();
            yield break;
        }

        // 2. 장비 데이터의 영역 설정값으로 실제 대상 탐색 (NonAlloc 사용)
        Vector3 center = _toolModelTrf.position;
        float radius = actionRadius;

        int harvestableLayer = LayerMask.GetMask("HarvestableObject");

        // 3. 탐색된 대상 처리 (NonAlloc 결과 배열을 numFound 개수만큼만 순회)
        yield return strategy.ExecuteAction(_data, _toolModelTrf, targets, onActionComplete);

        onActionComplete?.Invoke();
    }

    EquipmentType IPlayerable.GetType()
    {
        return _data.type;
    }

    private void OnDrawGizmos()
    {
        // 1. Editor에서만 실행되도록 체크
        if (!Application.isEditor) return;

        // 2. _toolModelTrf가 null이 아닌지 확인하여 안전하게 위치를 설정
        // 이 위치가 Gizmo 구체의 중심이 됩니다.
        Vector3 gizmoCenter;

        if (_toolModelTrf != null)
        {
            gizmoCenter = _toolModelTrf.position;
        }
        else
        {
            // _toolModelTrf가 null이면, 컴포넌트 자체의 위치를 사용하거나 Gizmo를 그리지 않습니다.
            // 여기서는 안전하게 그리지 않도록 하겠습니다.
            return;
        }

        float radius = actionRadius;

        // 4. Gizmo 색상 및 그리기 설정
        Gizmos.color = new Color(0f, 1f, 0f, 0.4f); // 투명한 녹색

        // 💡 Gizmos.DrawSphere를 사용하여 탐색 영역을 시각화합니다.
        Gizmos.DrawSphere(gizmoCenter, radius);

        // 5. (선택적) 탐색 영역의 윤곽선을 그립니다.
        Gizmos.color = new Color(0f, 1f, 0f, 1f); // 불투명한 녹색
        Gizmos.DrawWireSphere(gizmoCenter, radius);
    }

 
}