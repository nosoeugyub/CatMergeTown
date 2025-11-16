using UnityEngine;

public class FreeRoamState : PlayerState
{
    public FreeRoamState(PlayerController player) : base(player) { }

    public override void OnUpdate()
    {
        // 이동 로직은 PlayerController의 Update에서 항상 처리되므로 여기선 비워둡니다.
        // 또는 이 상태일 때만 이동 가능하게 할 수도 있습니다.
    }
}
