using System.Collections.Generic;
using UnityEngine;
using static GlobalEnum;


[System.Serializable]
public struct AnchorPoint
{
    public BodyPoint pointType;
    public Transform anchorTransform;
}

public class EntityAnchorHandler : MonoBehaviour, IGetAnchorPosition
{
    [Header("커스텀 앵커 설정 (비워두면 자동 계산)")]
    [SerializeField] private List<AnchorPoint> customAnchors;

    // 빠른 검색을 위한 딕셔너리
    private Dictionary<BodyPoint, Transform> _anchorDict;
    private Collider _collider;

    private void Awake()
    {
        _collider = GetComponent<Collider>();
        _anchorDict = new Dictionary<BodyPoint, Transform>();

        // 리스트를 딕셔너리로 변환하여 초기화
        foreach (var anchor in customAnchors)
        {
            if (anchor.anchorTransform != null && !_anchorDict.ContainsKey(anchor.pointType))
            {
                _anchorDict.Add(anchor.pointType, anchor.anchorTransform);
            }
        }
    }

    /// <summary>
    /// 외부에서 이 함수 하나만 호출하면 됩니다.
    /// </summary>
    public Vector3 GetAnchorPosition(BodyPoint point)
    {
        // 1. 직접 설정한 앵커가 있는지 확인
        if (_anchorDict.TryGetValue(point, out Transform targetTransform))
        {
            return targetTransform.position;
        }

        // 2. 설정이 없다면 '규칙'에 따라 자동 계산 (Fallback)
        return CalculateDefaultPosition(point);
    }

    public Vector3 GetRandomAnchorPosition()
    {
        //랜덤으로 위치 좌표를 받아서 적용하기
        BodyPoint[] points = (BodyPoint[])System.Enum.GetValues(typeof(BodyPoint));
        BodyPoint point = points[Random.Range(0, points.Length)];

        
        return GetAnchorPosition(point);
    }

    private Vector3 CalculateDefaultPosition(BodyPoint point)
    {
        // 콜라이더가 없다면 그냥 자신의 위치 반환
        if (_collider == null) return transform.position;

        Bounds bounds = _collider.bounds;

        switch (point)
        {
            case BodyPoint.Head:
                // 중심에서 Y축으로 높이의 절반만큼 위로 (머리)
                return bounds.center + new Vector3(0, bounds.extents.y, 0);

            case BodyPoint.Feet:
                // 중심에서 Y축으로 높이의 절반만큼 아래로 (발 밑)
                return bounds.center - new Vector3(0, bounds.extents.y, 0);

            case BodyPoint.LeftHand:
                // 중심에서 X축으로 너비의 절반만큼 왼쪽으로 (왼손)
                return bounds.center - new Vector3(bounds.extents.x, 0, 0);

            case BodyPoint.RightHand:
                // 중심에서 X축으로 너비의 절반만큼 오른쪽으로 (오른손)
                return bounds.center + new Vector3(bounds.extents.x, 0, 0);

            case BodyPoint.Center:
            default:
                // 기본값은 콜라이더의 정중앙
                return bounds.center;
        }
    }
}