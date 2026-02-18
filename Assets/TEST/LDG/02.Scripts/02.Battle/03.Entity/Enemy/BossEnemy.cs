using static GlobalEnum;
using RPGStatSystem;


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
    

    //공격 상태가 되었을 때 패턴 매니저가 패턴을 선택하고 실행
    private AttackPatternHandler bossPatternHandler; //보스 패턴 관리자

    protected override void Awake()
    {
        bossPatternHandler = GetComponent<AttackPatternHandler>();
        base.Awake();

        enemyType = EnemyType.Boss;
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        //보스가 등장했다는 것을 알림
        BattleEventBus.Instance.Publish(new BossSpawnEvent(gameObject.GetInstanceID(), characterStats.characterName, characterStats.GetStatValue(StatType.MaxHealth)));
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        BattleEventBus.Instance.Publish(new BossDefeatEvent(gameObject.GetInstanceID()));
    }

    public override void InitAttackStrategy()
    {
        // 보스 전용 공격 전략 할당(패턴에 대한 총 재생 시간, 다음 공격 대기 시간) 전달
        attackStrategy = new BossAttackStrategy(bossPatternHandler, characterStats.GetStatValue(StatType.AttackCoolDown));
    }

    public override void Attack()
    {
        CharacterAnimator.SetTrigger("Attack");
    }

    public override void BeAttacked(float damage)
    {
        //isAttacked = true;

        //보스의 체력이 깎였다고 호출(보스에게는 피격 상태를 주입 받지 않음)
        BattleEventBus.Instance.Publish(new BossHealthEvent(gameObject.GetInstanceID(), currentHP));

        //base.BeAttacked(damage);
    }
    public override void Die()
    {
        BattleEventBus.Instance.Publish(new BossDefeatEvent(gameObject.GetInstanceID()));

        base.Die();
    }
}