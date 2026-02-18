using UnityEngine;
using RPGStatSystem;


public class ExplodeEnemy : Enemy
{
    bool isExploded = false;
    ExplosiveDevice explosiveDevice;


    Renderer targetRenderer;
    MaterialPropertyBlock propBlock;
    
    [SerializeField] private string speedReferenceName = "_Speed";
    [SerializeField] private float currentSpeed = 1.0f;

    private int speedId;

    protected override void Awake()
    {
        base.Awake();
        explosiveDevice = GetComponent<ExplosiveDevice>();

        targetRenderer = GetComponentInChildren<Renderer>();
        propBlock = new MaterialPropertyBlock();

        speedId = Shader.PropertyToID(speedReferenceName);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        isExploded = false;

        explosiveDevice.SetExplosionDamage(characterStats.GetStatValue(StatType.AttackPower));
        explosiveDevice.OnExplosionFinished += Die;

        UpdateBlinkSpeed();

    }
    protected override void OnDisable()
    {
        base.OnDisable();

        explosiveDevice.OnExplosionFinished -= Die;
        UpdateBlinkSpeed();
    }

    public override void Attack()
    {
        Debug.Log("점화 시작");

        //공격 시 다른 상태로 전환 방지를 위해 상태 고정
        GetCondition(GlobalEnum.EnemyCondition.LockCondition);
        //여기에서는 단순히 점화를 하는 것
        explosiveDevice.Activate(this.transform);
        UpdateBlinkSpeed(10f);

        isExploded = true;
    }

    public override void Die()
    {
        //폭발이 진행되고 있다면 작업 중지 용 메서드 필요
        explosiveDevice.Cancel();
        base.Die();
    }

    public void UpdateBlinkSpeed(float newSpeed = 0f)
    {
        currentSpeed = newSpeed;

        // 1. 현재 렌더러의 프로퍼티 블록을 가져옵니다.
        targetRenderer.GetPropertyBlock(propBlock);

        // 2. 값을 수정합니다.
        propBlock.SetFloat(speedId, currentSpeed);

        // 3. 수정된 블록을 다시 렌더러에 세팅합니다.
        targetRenderer.SetPropertyBlock(propBlock);
    }

}