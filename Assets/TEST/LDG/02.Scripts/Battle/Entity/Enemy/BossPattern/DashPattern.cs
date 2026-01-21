using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "BossPattern", menuName = "BattleData/BossAttackPattern/Dash")]
public class DashPattern : BossAttackPatternSO
{

    [Header("Dash Settings")]
    public float dashSpeed = 20f;
    /// <summary>
    /// 대쉬 상태에서의 공격을 행하는 범위와 경고 범위는 2배 차이 있음!
    /// </summary>
    public float dashRadius = 10f;




    // 실행 조건 체크
    public override bool CanExecute(Enemy context)
    {
        // 1. 공격 불가능한 상태(예: 피격 중, 사망)면 실행 불가
        if (!context.CanAttack) return false;

        // 2. 타겟이 없으면 실행 불가
        if (context.Target == null) return false;

        // (선택 사항) 거리가 너무 가까우면 돌진 안 함 등의 조건 추가 가능
        // float dist = Vector3.Distance(context.transform.position, context.Target.position);
        // if (dist < 3.0f) return false;

        return true;
    }

    // 돌진 중에는 상태 이상(경직 등)을 무시할지 설정
    public override bool ShouldIgnoreState()
    {
        return true;
    }

    // ★ 팩토리 메서드: 실제 실행 로직(State) 생성
    public override BossPatternState CreateState(Enemy context)
    {
        return new DashPatternState(context, this);
    }
}

// 2. [Logic] 실제 실행 로직 (State Class)
public class DashPatternState : BossPatternState
{
    private DashPattern _data; // 설정값 참조
    private float _timer;
    private Vector3 _dashDirection; // 돌진 방향 (Enter 시점에 고정)
    private TelegraphVisualizer _visualizer; // 범위 표시기

    // 구조 통일을 위한 추가 변수
    private bool _hasSpawnedEffect;
    private HashSet<int> _hitTargets; // 돌진 중 중복 피격 방지용

    public DashPatternState(Enemy context, DashPattern data) : base(context, data.ignoreConditons)
    {
        _data = data;
        _hitTargets = new HashSet<int>();
        ignoreConditons = data.ignoreConditons;
    }

    public override void Enter()
    {
        IsFinished = false;
        _timer = 0f;
        _hasSpawnedEffect = false;
        _hitTargets.Clear();

        // 1. 돌진 방향 계산 및 고정 (시작할 때 타겟이 있는 방향)
        if (context.Target != null)
        {
            Vector3 dir = (context.Target.position - context.transform.position);
            dir.y = 0; // 높이 차이 무시 (수평 돌진)
            _dashDirection = dir.normalized;

            // (선택) 돌진 방향으로 보스 회전
            context.transform.rotation = Quaternion.LookRotation(_dashDirection);
        }
        else
        {
            _dashDirection = context.transform.forward;
        }

        // 2. 범위 표시(Telegraph) 실행 (ObjectPool 사용)
        if (!string.IsNullOrEmpty(_data.telegraphData.effectPrefabName))
        {
            var obj = ObjectPool.Instance.GetObjectFromPool(_data.telegraphData.effectPrefabName);
            if (obj != null)
            {
                _visualizer = obj.GetComponent<TelegraphVisualizer>();
                if (_visualizer != null)
                {
                    _visualizer.gameObject.SetActive(true);
                    _visualizer.Initialize(_data.telegraphData, _data.telegraphData.rotationOffset, context.transform, context.Target);
                }
            }
        }
    }

    public override void Execute()
    {
        _timer += Time.deltaTime;

        // 1. 이펙트 생성 타이밍 체크 (SpawnEffect 분리)
        if (!_hasSpawnedEffect && _timer >= _data.effectData.spawnTime)
        {
            SpawnEffect();
        }

        // 2. 대기 시간 (Telegraph Duration) 동안은 이동하지 않음
        if (_timer < _data.telegraphData.duration)
        {
            // 기 모으는 애니메이션이나 효과 연출 가능
            return;
        }

        // 3. 실제 돌진 이동 (Transform 이동)
        context.transform.position += _dashDirection * _data.dashSpeed * Time.deltaTime;

        // 4. 공격 판정 수행 (PerformAttack 분리) - 돌진은 이동 중에 계속 판정
        PerformAttack();

        // 5. 종료 조건 체크 (총 지속 시간 도달)
        if (_timer >= _data.timingData.duration)
        {
            IsFinished = true;
        }
    }

    // AoEPatternState와 동일한 구조의 메서드
    protected override void SpawnEffect()
    {
        _hasSpawnedEffect = true;

        if (string.IsNullOrEmpty(_data.effectData.effectPrefabName)) return;

        // ObjectPool을 사용하여 이펙트 생성
        GameObject effectObj = ObjectPool.Instance.GetObjectFromPool(_data.effectData.effectPrefabName);
        if (effectObj != null)
        {
            effectObj.transform.position = context.transform.position; // 보스 위치에서 생성
            effectObj.transform.rotation = Quaternion.LookRotation(_dashDirection); // 돌진 방향 보기
            effectObj.SetActive(true);
        }
    }

    // AoEPatternState와 동일한 구조의 메서드 (돌진 특성에 맞춰 지속 체크)
    protected override void PerformAttack()
    {
        Collider[] hits = Physics.OverlapSphere(context.transform.position, _data.dashRadius, _data.attackData.targetLayer);
        foreach (var hit in hits)
        {
            int id = hit.GetInstanceID();
            // 이미 이번 돌진에서 맞은 대상은 제외
            if (!_hitTargets.Contains(id))
            {
                _hitTargets.Add(id);
                Debug.Log($"[Dash Hit] {hit.name}에게 {_data.attackData.damage} 데미지");


                // 데미지 + 피격 효과 처리
                if (hit.TryGetComponent<IHitReceiver>(out var hitReceiver))
                {
                    HitContext hitContext = new HitContext { damage = _data.attackData.damage, effectData = _data.hitEffectData };
                    hitReceiver.OnHit(hitContext);
                }


            }
        }
    }

    public override void Exit()
    {
        // 정리 작업: 범위 표시기 끄기
        if (_visualizer != null && _visualizer.gameObject.activeSelf)
        {
            _visualizer.gameObject.SetActive(false);
        }

        //context.StateMachine.ChangeState(new MoveState());


        Debug.Log($"{_data.patternName} 돌진 패턴 종료");
    }
}