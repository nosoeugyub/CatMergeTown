// 1. 공격 범위 표시에 필요한 데이터를 정의하는 클래스 (직렬화 가능)
using UnityEngine;
using static GlobalEnum;

// 1. 공격 범위 표시에 필요한 데이터를 정의하는 클래스 (직렬화 가능)
[System.Serializable]
public class TelegraphData
{
    [Header("기본 설정")]
    [Tooltip("표시할 범위의 모양 프리팹 (Quad, Circle 등 Mesh 포함)")]
    public string effectPrefabName;
    [Tooltip("공격 준비 시간 (이펙트가 유지되는 시간)")]
    public float duration = 1.0f;
    [Tooltip("공격 범위의 크기 (반지름 또는 스케일)")]
    public Vector3 baseScale = Vector3.one;

    [Header("시각적 연출")]
    [Tooltip("사용할 메테리얼 (비워두면 프리팹 기본값 사용)")]
    public Material overrideMaterial;
    [Tooltip("시작 색상 (투명도 포함)")]
    public Color startColor = new Color(1, 0, 0, 0.2f);
    [Tooltip("공격 직전 색상 (투명도 포함)")]
    public Color endColor = new Color(1, 0, 0, 0.8f);
    [Tooltip("애니메이션 커브 (점점 커지거나 채워지는 느낌)")]
    public AnimationCurve progressCurve = AnimationCurve.Linear(0, 0, 1, 1);

    [Header("위치/회전 옵션")]
    [Tooltip("지면과 겹침 방지를 위한 Y축 오프셋")]
    public float yOffset = 0.05f;
    [Tooltip("프리팹 자체의 기본 회전 보정값 (예: Quad가 서있을 때 90도 눕히기)")]
    public Vector3 rotationOffset = Vector3.zero;
    [Tooltip("시전자의 위치를 따라갈지 여부 (움직이는 적의 몸에서 나가는 공격)")]
    public bool followOwnerPosition = false;

    [Header("조준(Aim) 옵션")]
    [Tooltip("활성화 시, 목표물(AimTarget)을 향해 회전함")]
    public bool lookAtTarget = false;
    [Tooltip("활성화 시, 공격 전까지 목표물을 계속 추적하며 회전 (유도)")]
    public bool trackTarget = false;
    [Tooltip("목표물을 바라볼 때 위아래 기울기를 무시하고 수평 유지 (바닥 장판용)")]
    public bool lockYAxis = true;

    [Header("위치 설정")]
    public TelegraphPositionMode positionMode = TelegraphPositionMode.Owner;

}