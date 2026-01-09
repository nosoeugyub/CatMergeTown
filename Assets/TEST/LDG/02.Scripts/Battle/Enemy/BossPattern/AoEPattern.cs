

using UnityEngine;

[CreateAssetMenu(fileName = "BossPattern", menuName = "BattleData/BossPattern/AoE")]
public class AoEPattern : BossPatternSO
{
    [Header("Explosion Settings")]
    [SerializeField] private float explosionRadius = 5.0f; // 폭발 반경
    [SerializeField] private LayerMask targetLayer;

    private float _timer;
    private Vector3 targetPos;
    private TelegraphVisualizer visualizer;

    private bool _hasAttacked = false;

    public override bool CanExecute(Enemy context)
    {
        return true;
    }

    public override void Enter(Enemy context)
    {
        //장판 패턴 공격 영역 보여주기
        IsFinished = false;
        _timer = 0f;

        targetPos = context.Target.position;

        visualizer = ObjectPool.Instance.GetObjectFromPool(telegraphData.effectPrefabName).GetComponent<TelegraphVisualizer>();
        visualizer.gameObject.SetActive(true);
        visualizer.Initialize(telegraphData, telegraphData.rotationOffset, context.transform, context.Target);

    }

    public override void Execute(Enemy context)
    {
        _timer += Time.deltaTime;

        if (_timer < telegraphData.duration)
        {
            // 대기 시간: 데칼 가시성 유지 및 기 모으는 연출
            return;
        }

        if (!_hasAttacked)
        {
            _hasAttacked = true;
            //장판 패턴 파티클 및 공격하기
            Vector3 spawnPos = new Vector3(targetPos.x, 0, targetPos.z);
            Instantiate(AttackEffectObj, spawnPos, Quaternion.identity);
            //SphereCast로 현재 내부에 있는 대상에 데미지 입히기(지속적이기 보다는 1회성으로만 한번)
            Collider[] hitColliders = Physics.OverlapSphere(targetPos, explosionRadius, targetLayer);

            if (hitColliders.Length > 0)
            {
                foreach (Collider hit in hitColliders)
                {
                    Debug.Log($"폭발 휘말림: {hit.name}");

                    // 데미지 처리 (예시: 상대방에게 IDamageable 인터페이스가 있다고 가정)
                    // var targetHealth = hit.GetComponent<IDamageable>();
                    // if (targetHealth != null)
                    // {
                    //     targetHealth.TakeDamage(explosionDamage);
                    // }
                }
            }
        }
        if (_timer >= duration)
        {
            IsFinished = true;
        }
    }

    public override void Exit(Enemy context)
    {
        _hasAttacked = false;
    }

    public override bool ShouldIgnoreState()
    {
        return true;
    }
}