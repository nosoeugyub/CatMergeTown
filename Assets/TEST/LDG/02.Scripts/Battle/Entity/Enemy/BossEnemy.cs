
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GlobalEnum;

public class BossEnemy : Enemy
{
    //보스 전용 기능
    //특수 공격, 체력 바 띄워주기
    //추적 우선도 적용
    //보상을 줘야함(단순 경험치 외 아이템 드랍)

    //특수 공격 종류(공격 패턴을 단순 랜덤이 아닌 특정 데이터(플레이어 위치, 체력 등등)를 이용한 확률 기반으로)
    //특정 범위 공격(좀 더 범용적으로 사용 가능하도록)
    //돌진

    //현재 보스의 상태(Enum)
    private BossState currentState = BossState.None; 

    //공격 상태가 되었을 때 패턴 매니저가 패턴을 선택하고 실행
    private BossPatternHandler bossPatternHandler; //보스 패턴 관리자
    private BossPatternState currentPatternState = null; //현재 실행 중인 패턴

    protected override void Awake()
    {
        base.Awake();

        bossPatternHandler = GetComponent<BossPatternHandler>();

    }

    protected override void OnEnable()
    {
        base.OnEnable();

        //보스가 등장했다는 것을 알림
        BattleEventBus.Instance.Publish(new BossSpawnEvent(gameObject.GetInstanceID(), Status.Name, Status.Hp));
    }



    protected override void UpdateAI()
    {
        // 현재 패턴이 실행 중일 때
        if (currentPatternState != null)
        {
            // 1. [New] 상태 체크: 현재 상태가 패턴의 무시 목록(ignoreStates)에 없는 치명적인 상태인지 확인
            // selectedPatternSO는 CreateState할 때 사용했던 원본 SO 참조
            if (currentPatternState.ShouldStop(currentState))
            {
                Debug.Log($"[Pattern Break] 상태 {currentState} 발생으로 인해 패턴 중단!");
                currentPatternState.Exit();
                currentPatternState = null;
                return;
            }

            // 2. 정상 실행
            currentPatternState.Execute();

            if (currentPatternState.IsFinished)
            {
                currentPatternState.Exit();
                currentPatternState = null;
                // 이후 Idle 등으로 전환
            }
        }
        else
        {
            base.UpdateAI();
        }
    }

    public override void Attack()
    {
        // 1. 핸들러에게 적합한 패턴(SO)을 요청 (this를 넘겨줌)
        BossAttackPatternSO selectedSO = bossPatternHandler.SelectBestPattern(this);

        if (selectedSO != null)
        {
            // 2. SO를 통해 실행 로직(State) 객체 생성 (여기서 this 주입됨)
            currentPatternState = selectedSO.CreateState(this);

            // 3. 패턴 시작
            currentPatternState.Enter();
        }
    }

    public override void BeAttacked(int damage)
    {
        base.BeAttacked(damage);

        //보스의 체력이 깎였다고 호출
        BattleEventBus.Instance.Publish(new BossHealthEvent(gameObject.GetInstanceID(), currentHP));
    }
    public override void Die()
    {
        BattleEventBus.Instance.Publish(new BossDefeatEvent(gameObject.GetInstanceID()));

        if (isDead) { return; }
        isDead = true;
        stateMachine.ChangeState(new DeadState(this));


    }

}