// ZoneState.cs
using UnityEngine;
using static Utill_Eum;

// 모든 구역 상태의 기반이 될 추상 클래스
public abstract class ZoneState
{
    protected HarvestableZone zone; // 이 상태를 소유한 Zone
    protected float timer;          // 상태별 타이머 (성장 시간 등)

    // ⭐️ 1. 이 상태에 진입했을 때 필요한 도구를 정의합니다.
    // 자식 클래스에서 이 부분을 재정의(override)하게 됩니다.
    public virtual EquipmentType RequiredTool => EquipmentType.None;

    // ⭐️ 2. 이 상태에서 플레이어가 재생해야 할 애니메이션 Bool 파라미터 이름을 정의합니다.
    public virtual string RequiredAnimationBool => null; // null이면 애니메이션 없음

    public ZoneState(HarvestableZone zone)
    {
        this.zone = zone;
    }

    /// <summary>
    /// 이 상태가 시작될 때 1회 호출
    /// </summary>
    public abstract void Enter();

    /// <summary>
    /// 이 상태가 활성화된 동안 매 프레임 호출 (Update)
    /// </summary>
    public abstract void Execute();

    /// <summary>
    /// 이 상태가 종료될 때 1회 호출
    /// </summary>
    public abstract void Exit();

    /// <summary>
    /// Zone의 자식 오브젝트(SeedPlot, FruitTree 등)로부터 이벤트를 전달받음
    /// </summary>
    public abstract void OnProgressReport(ZoneStateEvent eventType, GameObject reporter);

    /// <summary>
    /// 플레이어가 Zone에 진입/이탈 시 호출
    /// </summary>
    public abstract void OnPlayerTrigger(Character character, bool isEnter);
}