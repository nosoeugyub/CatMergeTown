// 2. [Logic] 실제 실행 로직 (State Class)
using System.Collections.Generic;
using UnityEngine;

public class DashPatternState : BossPatternState
{
    private DashPattern _data; // 설정값 참조
    private float _timer;
    private Vector3 _dashDirection; // 돌진 방향 (Enter 시점에 고정)
    private TelegraphVisualizer _visualizer; // 범위 표시기

    // 구조 통일을 위한 추가 변수
    private bool _hasSpawnedEffect;
    private HashSet<int> _hitTargets; // 돌진 중 중복 피격 방지용

    private Vector3 _targetDashPosition; // 최종 돌진 목표 지점


    public DashPatternState(Enemy context, DashPattern data) : base(context, data)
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
            dir.y = 0;
            _dashDirection = dir.normalized;
            context.transform.rotation = Quaternion.LookRotation(_dashDirection);
        }
        else
        {
            _dashDirection = context.transform.forward;
        }

        int enemyLayerMask = 1 << context.gameObject.layer;
        int collisionMask = ~enemyLayerMask; // Enemy 레이어만 제외하고 모두 포함

        // 3. 거리 계산 (Raycast)
        float finalDistance = _data.maxDashDistance;
        Vector3 rayStart = context.transform.position + Vector3.up * 0.5f;

        // Raycast를 쏠 때 위에서 만든 collisionMask를 적용합니다.
        if (Physics.Raycast(rayStart, _dashDirection, out RaycastHit hit, _data.maxDashDistance, _data.obstacleMask))
        {
            // 장애물에 부딪힌 경우에만 해당 지점까지의 거리 적용
            finalDistance = Mathf.Max(0, hit.distance - 0.5f);
        }

        // 4. 최종 목표 지점 확정
        _targetDashPosition = context.transform.position + (_dashDirection * finalDistance);

        // 5. 범위 표시 실행
        if (!string.IsNullOrEmpty(_data.telegraphData.effectPrefabName))
        {
            var obj = ObjectPool.Instance.GetObjectFromPool(_data.telegraphData.effectPrefabName);
            if (obj != null)
            {
                _visualizer = obj.GetComponent<TelegraphVisualizer>();
                if (_visualizer != null)
                {
                    _visualizer.gameObject.SetActive(true);

                    // 스케일 계산: Z축(길이)을 계산된 거리로 조절
                    Vector3 dynamicScale = _data.telegraphData.baseScale;
                    dynamicScale.y = finalDistance;

                    _visualizer.Initialize(_data.telegraphData, dynamicScale, context.transform.eulerAngles, context.transform, context.Target);
                }
            }
        }


        //// 2. 범위 표시(Telegraph) 실행 (ObjectPool 사용)
        //if (!string.IsNullOrEmpty(_data.telegraphData.effectPrefabName))
        //{
        //    var obj = ObjectPool.Instance.GetObjectFromPool(_data.telegraphData.effectPrefabName);
        //    if (obj != null)
        //    {
        //        _visualizer = obj.GetComponent<TelegraphVisualizer>();
        //        if (_visualizer != null)
        //        {
        //            _visualizer.gameObject.SetActive(true);
        //            _visualizer.Initialize(_data.telegraphData, _data.telegraphData.rotationOffset, context.transform, context.Target);
        //        }
        //    }
        //}
    }

    public override void Execute()
    {
        base.Execute();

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
        context.transform.position = Vector3.MoveTowards(
         context.transform.position,
         _targetDashPosition,
         _data.dashSpeed * Time.deltaTime
     );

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
        // 1. 박스 판정의 설정값 (데이터에서 가져오거나 상수로 지정)
        float dashWidth = 2.0f;  // 보스의 좌우 공격 너비
        float dashHeight = 2.0f; // 공격 높이
        float dashForward = 1.5f; // 보스 앞쪽으로 얼마나 더 멀리 판정을 잡을지

        // 2. 박스의 중심점 (보스의 위치에서 약간 앞쪽으로 보정)
        Vector3 boxCenter = context.transform.position + (context.transform.forward * (dashForward * 0.5f));

        // 3. 박스의 크기 (HalfExtents이므로 실제 크기의 절반값 전달)
        Vector3 halfExtents = new Vector3(dashWidth * 0.5f, dashHeight * 0.5f, dashForward * 0.5f);

        // 4. 박스 회전 (보스의 현재 회전값과 일치)
        Quaternion boxRotation = context.transform.rotation;

        // 5. 판정 실행
        Collider[] hits = Physics.OverlapBox(boxCenter, halfExtents, boxRotation, _data.attackData.targetLayer);

        foreach (var hit in hits)
        {
            int id = hit.GetInstanceID();
            if (!_hitTargets.Contains(id))
            {
                _hitTargets.Add(id);

                if (hit.TryGetComponent<IHitReceiver>(out var hitReceiver))
                {
                    HitContext hitContext = new HitContext
                    {
                        damage = _data.attackData.damage,
                        effectData = _data.hitEffectData,
                        hitPoint = hit.ClosestPoint(context.transform.position) // 가장 가까운 충돌 지점
                    };
                    hitReceiver.OnHit(hitContext);
                }
                Debug.Log($"[Dash Hit] {hit.name} 피격!");
            }
        }
    }

    //protected override void PerformAttack()
    //{
    //    Collider[] hits = Physics.OverlapSphere(context.transform.position, _data.dashRadius, _data.attackData.targetLayer);
    //    foreach (var hit in hits)
    //    {
    //        int id = hit.GetInstanceID();
    //        // 이미 이번 돌진에서 맞은 대상은 제외
    //        if (!_hitTargets.Contains(id))
    //        {
    //            _hitTargets.Add(id);
    //            Debug.Log($"[Dash Hit] {hit.name}에게 {_data.attackData.damage} 데미지");


    //            // 데미지 + 피격 효과 처리
    //            if (hit.TryGetComponent<IHitReceiver>(out var hitReceiver))
    //            {
    //                HitContext hitContext = new HitContext { damage = _data.attackData.damage, effectData = _data.hitEffectData, hitPoint = hit.transform.position };
    //                hitReceiver.OnHit(hitContext);
    //            }


    //        }
    //    }
    //}

    public override void Exit()
    {
        base.Exit();

        // 정리 작업: 범위 표시기 끄기
        if (_visualizer != null && _visualizer.gameObject.activeSelf)
        {
            _visualizer.gameObject.SetActive(false);
        }

        //context.StateMachine.ChangeState(new MoveState());


        Debug.Log($"{_data.patternName} 돌진 패턴 종료");
    }
}