using System.Collections.Generic;
using UnityEngine;
using static GlobalEnum;

public interface IAttackStrategy
{
    public bool IsFinished { get; } // 공격이 끝났는지 여부

    public float Timer { get; } // 타이머
    public float WaitTime { get; } // 다음 공격 대기 시간


    void OnAttackStart(Enemy context);  // 공격 시작 시 (애니메이션 재생 등)
    void OnAttackUpdate(Enemy context);              // 매 프레임 실행 (보스 패턴 타이머 등)
    void OnAttackEnd(Enemy context);                 // 공격 종료 시 정리

    EnemyCondition IgnoreCondition { get; }

}