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

public class NormalAttackStrategy : IAttackStrategy
{
    public bool IsFinished { get; private set; }

    public float Timer { get; private set; }
    public float WaitTime { get; private set; }

    public EnemyCondition IgnoreCondition => EnemyCondition.None;

    public NormalAttackStrategy(float waitTime = 0)
    {
        IsFinished = false;

        Timer = 0;
        WaitTime = waitTime;
    }


    public void OnAttackStart(Enemy context)
    {
        IsFinished = false;
    }

    public void OnAttackUpdate(Enemy context)
    {
        if (IsFinished) return;

        // 단순 시간 체크 후 종료
        Timer += Time.deltaTime;

        if (WaitTime <= Timer)
        {
            context.Attack();

            IsFinished = true;
        }
    }

    public void OnAttackEnd(Enemy context) { }
}

public class BossAttackStrategy : IAttackStrategy
{
    public bool IsFinished { get; private set; }

    public float Timer { get; private set; }
    public float WaitTime { get; private set; }

    private bool _isWaiting;      // 현재 패턴이 끝나고 대기 중인지 여부


    private EnemyCondition _currentIgnoreCondition = EnemyCondition.None;
    public EnemyCondition IgnoreCondition => _currentIgnoreCondition;

    AttackPatternHandler patternHandler;
    BossPatternState _currentPatternState;


    public BossAttackStrategy(AttackPatternHandler patternHandler, float waitTime = 0)
    {
        this.patternHandler= patternHandler;

        IsFinished = false;
        _isWaiting = true;

        Timer = 0;
        WaitTime = waitTime;
    }

    public void OnAttackStart(Enemy context)
    {
        IsFinished = false;
        _isWaiting = true;

        _currentIgnoreCondition = EnemyCondition.None;

        AttackPatternSO selectedPatternSO = patternHandler.SelectBestPattern(context);

        _currentIgnoreCondition = selectedPatternSO.ignoreConditons;

        _currentPatternState = selectedPatternSO.CreateState(context);
        
    }

    public void OnAttackUpdate(Enemy context)
    {
        // 이미 끝났다면 아무것도 안 함
        if (IsFinished) return;

        // [Step 1] 공격 전 대기 (선딜레이/전조 동작) 중일 때
        if (_isWaiting)
        {
            Timer += Time.deltaTime;

            // 대기 시간이 지났는지 확인
            if (Timer >= WaitTime)
            {
                // 대기가 끝났으므로 공격 패턴 실행 단계로 전환
                _isWaiting = false;
                Timer = 0f; // 타이머 초기화 (습관적으로 해두면 좋습니다)

                if (_currentPatternState != null) _currentPatternState.Enter();
            }
        }
        // [Step 2] 대기 종료 후 실제 공격 패턴 실행 중일 때
        else
        {
            if (_currentPatternState != null)
            {
                _currentPatternState.Execute();

                // 패턴 실행이 끝났는지 확인
                if (_currentPatternState.IsFinished)
                {
                    _currentPatternState.Exit();
                    _currentPatternState = null;

                    // [종료 처리] 공격이 끝났으므로 즉시 전략 종료
                    // (만약 후딜레이도 필요하다면 여기서 다시 _isWaiting = true 로직을 넣어야 함)
                    IsFinished = true;
                    context.LoseCondition(EnemyCondition.Attack);
                }
            }
            else
            {
                // 예외 상황: 실행할 패턴이 없으면 즉시 종료
                IsFinished = true;
                context.LoseCondition(EnemyCondition.Attack);
            }
        }
    }

    public void OnAttackEnd(Enemy context)
    {
        // 강제로 종료되었을 때의 정리 (예: 피격되어 공격 캔슬됨)
        if (_currentPatternState != null)
        {
            _currentPatternState.Exit();
            _currentPatternState = null;
        }
        IsFinished = true;
        _isWaiting = false;
        _currentIgnoreCondition = EnemyCondition.None; // 무시 조건 초기화

        context.LoseCondition(EnemyCondition.Attack);
    }
}
