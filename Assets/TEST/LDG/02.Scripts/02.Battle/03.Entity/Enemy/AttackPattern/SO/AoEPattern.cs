using UnityEngine;

// 1. [Data] 설정값 관리 및 State 생성자 역할
[CreateAssetMenu(fileName = "AoEPattern", menuName = "BattleData/BossPattern/AoE")]
public class AoEPattern : AttackPatternSO
{
    [Header("AoE Specific Settings")]
    public float explosionRadius = 5.0f;


    // 거리 체크 등 조건 검사
    public override bool CanExecute(Enemy context)
    {
        if (context.Target == null) return false;
        // 예: 타겟과의 거리가 20 이하일 때만 가능
        return Vector3.Distance(context.transform.position, context.Target.position) <= 15f;
    }

    public override bool ShouldIgnoreState() => true;

    // ★ 실행 요청 시 State 객체 생성 (데이터 SO 자신을 넘겨줌)
    public override BossPatternState CreateState(Enemy context)
    {
        return new AoEPatternState(context, this);
    }
}

