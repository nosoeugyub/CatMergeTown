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

    BossPatternHandler patternHandler;
    BossPatternState _currentPatternState;


    public BossAttackStrategy(BossPatternHandler patternHandler, float waitTime = 0)
    {
        this.patternHandler= patternHandler;

        IsFinished = false;

        Timer = 0;
        WaitTime = waitTime;
    }

    public void OnAttackStart(Enemy context)
    {
        _currentIgnoreCondition = EnemyCondition.None;

        BossAttackPatternSO selectedPatternSO = patternHandler.SelectBestPattern(context);

        _currentIgnoreCondition = selectedPatternSO.ignoreConditons;

        _currentPatternState = selectedPatternSO.CreateState(context);
        _currentPatternState?.Enter();
    }

    public void OnAttackUpdate(Enemy context)
    {
        // 이미 끝났다면 아무것도 안 함
        if (IsFinished) return;

        // [Step 1] 아직 패턴 실행 중일 때
        if (!_isWaiting)
        {
            if (_currentPatternState != null)
            {
                _currentPatternState.Execute();

                // 패턴 실행이 끝났는지 확인
                if (_currentPatternState.IsFinished)
                {
                    _currentPatternState.Exit();
                    _currentPatternState = null;

                    // 패턴이 끝났으면 바로 IsFinished를 true로 하지 않고, 대기 상태로 전환
                    _isWaiting = true;
                    Timer = 0f;
                }
            }
            else
            {
                // 예외 상황: 패턴 상태가 없으면 즉시 종료
                IsFinished = true;
            }
        }
        // [Step 2] 패턴 종료 후 대기(후딜레이) 중일 때
        else
        {
            Timer += Time.deltaTime;

            // 대기 시간이 지났는지 확인
            if (Timer >= WaitTime)
            {
                // 대기 시간까지 모두 끝났으므로 최종적으로 전략 종료 선언
                IsFinished = true;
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
    }
}
