using UnityEngine;
using static GlobalEnum;

public class EnemyHitState : EnemyState
{
    private float _timer;
    private readonly float _duration;

    public EnemyHitState(Enemy context, HitContext hitData) : base(context)
    {
        // 데이터로부터 경직(넉백) 지속 시간을 가져옵니다.
        _duration = hitData.effectData.knockbackDuration;
    }

    public override void Enter()
    {
        _timer = 0f;

        Debug.Log("Entered Hit State. Duration: " + _duration);

        // 2. 피격 즉시 이동 정지
        context.StopMove();
    }

    /// <summary>
    /// 부모의 Execute()에서 UpdateDistanceConditions() 실행 후 호출됩니다.
    /// </summary>
    protected override void OnExecute()
    {
        // 3. 시간 대기 로직
        _timer += Time.deltaTime;

        if (_timer >= _duration)
        {
            // 경직 시간이 종료되면 피격 조건 해제
            // EnemyRootState의 CheckTransitions가 다음 프레임에 적절한 상태로 전환시킵니다.

            Debug.Log("해제");
            context.LoseCondition(EnemyCondition.Hit);
        }
    }

    public override void Exit()
    {
        
    }

    /// <summary>
    /// 피격(경직) 상태일 때는 타겟과의 거리에 따른 상태 변화를 무시하도록 오버라이드합니다.
    /// </summary>
    protected override void UpdateDistanceConditions()
    {
        // 피격 중에는 공격 범위 이탈이나 추적 등의 플래그를 갱신하지 않고 유지합니다.
        // 만약 피격 중에도 실시간으로 타겟과의 거리를 계산해야 한다면 base.UpdateDistanceConditions()를 호출하세요.
    }

    
}