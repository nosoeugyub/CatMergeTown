
public class ExplodeEnemy : Enemy
{
    bool isExploded = false;

    ExplosiveDevice explosiveDevice;

    protected override void Awake()
    {
        base.Awake();
        explosiveDevice = GetComponent<ExplosiveDevice>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        isExploded = false;

        explosiveDevice.OnExplosionFinished += Die;
    }
    protected override void OnDisable()
    {
        base.OnDisable();

        explosiveDevice.OnExplosionFinished -= Die;

    }

    public override void Attack()
    {
        //여기에서는 단순히 점화를 하는 것
        explosiveDevice.Activate(this.transform);
        isExploded = true;
    }

    public override void Die()
    {
        //폭발이 진행되고 있다면 작업 중지 용 메서드 필요
        explosiveDevice.Cancel();
        base.Die();
    }

}