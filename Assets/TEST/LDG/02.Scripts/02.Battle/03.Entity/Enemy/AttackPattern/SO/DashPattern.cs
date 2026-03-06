using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "BossPattern", menuName = "BattleData/BossAttackPattern/Dash")]
public class DashPattern : AttackPatternSO
{

    [Header("Dash Settings")]
    public float dashSpeed = 20f;
    /// <summary>
    /// 대쉬 상태에서의 공격을 행하는 범위와 경고 범위는 2배 차이 있음!
    /// </summary>
    public float dashRadius = 10f;

    public float maxDashDistance = 50f;

    public LayerMask obstacleMask;


    // 실행 조건 체크
    public override bool CanExecute(Enemy context)
    {
        // 1. 공격 불가능한 상태(예: 피격 중, 사망)면 실행 불가
        if (!context.CanAttack) return false;

        // 2. 타겟이 없으면 실행 불가
        if (context.Target == null) return false;

        // (선택 사항) 거리가 너무 가까우면 돌진 안 함 등의 조건 추가 가능
        // float dist = Vector3.Distance(context.transform.position, context.Target.position);
        // if (dist < 3.0f) return false;

        return true;
    }

    // 돌진 중에는 상태 이상(경직 등)을 무시할지 설정
    public override bool ShouldIgnoreState()
    {
        return true;
    }

    // ★ 팩토리 메서드: 실제 실행 로직(State) 생성
    public override BossPatternState CreateState(Enemy context)
    {
        return new DashPatternState(context, this);
    }
}

