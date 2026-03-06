// 2. [Logic] 실제 런타임 실행 로직
using UnityEngine;

public class AoEPatternState : BossPatternState
{
    private AoEPattern _data; // 설정값 참조용
    private float _timer;
    private bool _hasAttacked;
    private bool _hasSpawnedEffect; // 이펙트 생성 여부 체크
    private Vector3 _targetPos;
    private TelegraphVisualizer _visualizer; // 범위 표시기 참조

    // 생성자에서 데이터(SO)를 주입받음
    public AoEPatternState(Enemy context, AoEPattern data) : base(context, data)
    {
        _data = data;
        ignoreConditons = data.ignoreConditons;
    }
    public override void Enter()
    {
        // 변수 초기화 (매번 새로 생성되므로 안전함)
        IsFinished = false;
        _timer = 0f;
        _hasAttacked = false;
        _hasSpawnedEffect = false;
        _targetPos = context.Target.position;

        // 공격 범위 표시(Telegraph) 생성
        if (!string.IsNullOrEmpty(_data.telegraphData.effectPrefabName))
        {
            var obj = ObjectPool.Instance.GetObjectFromPool(_data.telegraphData.effectPrefabName);
            if (obj != null)
            {
                _visualizer = obj.GetComponent<TelegraphVisualizer>();
                if (_visualizer != null)
                {
                    float diameter = _data.explosionRadius * 2f;
                    Vector3 finalScale = new Vector3(diameter, diameter, diameter);

                    _visualizer.gameObject.SetActive(true);
                    _visualizer.transform.position = new Vector3(_targetPos.x, 0.1f, _targetPos.z); // 약간 띄워서 표시
                    _visualizer.Initialize(_data.telegraphData, finalScale, _data.telegraphData.rotationOffset, context.transform, context.Target);
                }
            }
        }
    }

    public override void Execute()
    {
        base.Execute();

        _timer += Time.deltaTime;

        // 1. 이펙트 생성 타이밍 체크 (데미지 판정과는 별도로 동작)
        if (!_hasSpawnedEffect && _timer >= _data.effectData.spawnTime)
        {
            SpawnEffect();
        }

        // 2. 대기 시간(Telegraph Duration) 체크 - 공격(데미지) 판정 시점
        if (_timer < _data.telegraphData.duration)
        {
            // 아직 공격 판정 전
            return;
        }

        // 3. 공격 판정 실행 (한 번만)
        if (!_hasAttacked)
        {
            PerformAttack();
        }

        // 4. 전체 지속 시간 종료 체크
        if (_timer >= _data.timingData.duration)
        {
            IsFinished = true;
        }
    }

    protected override void SpawnEffect()
    {
        _hasSpawnedEffect = true;

        if (string.IsNullOrEmpty(_data.effectData.effectPrefabName)) return;

        Vector3 spawnPos = new Vector3(_targetPos.x, 0, _targetPos.z);

        // [변경] Instantiate -> ObjectPool 사용으로 수정
        // 이펙트 프리팹 이름을 키값으로 사용하여 풀에서 가져옵니다.
        GameObject effectObj = ObjectPool.Instance.GetObjectFromPool(_data.effectData.effectPrefabName);

        if (effectObj != null)
        {
            effectObj.transform.position = spawnPos;
            effectObj.transform.rotation = Quaternion.identity;
            effectObj.SetActive(true);

            // 참고: 가져온 이펙트 오브젝트는 파티클이 끝난 후 스스로 비활성화(SetActive(false))되어 
            // 풀로 돌아가는 로직(예: ParticleSystem의 Stop Action)이 있어야 정상적으로 재사용됩니다.
        }
    }

    protected override void PerformAttack()
    {
        _hasAttacked = true;

        // 범위 데미지 처리
        Collider[] hitColliders = Physics.OverlapSphere(_targetPos, _data.explosionRadius, _data.attackData.targetLayer);
        foreach (Collider hit in hitColliders)
        {
            Debug.Log($"[AoE Hit] {hit.name}에게 {_data.attackData.damage} 데미지");

            // 데미지 + 피격 효과 처리
            if (hit.TryGetComponent<IHitReceiver>(out var hitReceiver))
            {
                HitContext hitContext = new HitContext { damage = _data.attackData.damage, effectData = _data.hitEffectData, hitPoint = hit.transform.position };
                hitReceiver.OnHit(hitContext);
            }


        }
    }

    public override void Exit()
    {
        base.Exit();

        // 범위 표시기 반환 (비활성화 시 보통 풀로 돌아가도록 설계됨)
        if (_visualizer != null && _visualizer.gameObject.activeSelf)
        {
            _visualizer.gameObject.SetActive(false);
        }

        //context.StateMachine.ChangeState(new MoveState());

        Debug.Log("AoE Pattern 종료 및 정리 완료");
    }
}