using RPGStatSystem;
using System.Collections;
using UnityEngine;
using static GlobalEnum;

public class AttackState : IState<Enemy>
{
    private Transform _target;
    private float _timer;

    //상태 내 데이터 변수
    private float _currentAttackRange;
    private float _currentCoolTime;
    private IState<Enemy> _nextMoveState; // 사거리 벗어날 시 전환될 상태

    private AttackPatternHandler patternHandler;
    private bool _bossMode = false;

    public void Enter(Enemy context)
    {
        _target = context.Target;
        _timer = 0f; // 상태 진입 시 쿨타임 초기화 (필요에 따라 정책 변경 가능)

        InitializeAttackData(context);
    }

    // 진입 시 무기 장착 여부에 따라 데이터를 세팅하는 헬퍼 함수
    private void InitializeAttackData(Enemy context)
    {
        patternHandler = context.GetComponent<AttackPatternHandler>();

        if (patternHandler != null)
        {
            // [보스 모드 진입]
            _bossMode = true;
            _currentAttackRange = context.Stats.GetStatValue(StatType.AttackRange) + 1f;
            _currentCoolTime = context.Stats.GetStatValue(StatType.AttackCoolDown);
        }
        else if (context.CurrentWeapon != null)
        {
            // [무기 공격 모드]
            WeaponStat weaponData = context.CurrentWeapon.GetStatus();

            _currentAttackRange = weaponData.AttackRange;
            _currentCoolTime = weaponData.AttackCoolTime;

            // 애니메이터 세팅
            bool isRanged = context.CurrentWeapon.IsRangedWeapon();
            context.CharacterAnimator.SetBool("IsRanged", isRanged);
        }
        else
        {
            // [맨손 공격 모드]
            _currentAttackRange = context.Stats.GetStatValue(StatType.AttackRange) + 1f; // 기존 코드의 rangeOffset 반영
            _currentCoolTime = context.Stats.GetStatValue(StatType.AttackCoolDown);
        }

        // 돌아갈 상태 설정
        _nextMoveState = new MoveState();
    }

    public void Excute(Enemy context)
    {
        if (_target == null) return;

        context.transform.LookAt(_target);

        // 1. 거리 계산
        float distance = Vector3.Distance(context.transform.position, _target.position);

        // 2. 사거리 이탈 체크 (동적 할당된 _nextMoveState 사용)
        if (distance > _currentAttackRange)
        {
            if(_bossMode)
            {
                Debug.Log("공격 범위 벗어남");
                context.GetCondition(EnemyCondition.LeaveAttackRange);
                return;
            }
            
           
            //context.StateMachine.ChangeState(_nextMoveState);
            return;
        }

        // 3. 쿨타임 및 공격 실행
        // 타이머가 쿨타임보다 크거나 같다면 공격
        if (_timer >= _currentCoolTime)
        {
            context.CharacterAnimator.SetTrigger("Attack");

            // 실제 데미지 처리 (무기/맨손 공통 처리라고 가정)
            context.Attack();

            // 쿨타임만큼 차감하여 주기 유지
            _timer -= _currentCoolTime;
        }

        _timer += Time.deltaTime;
    }

    public void Exit(Enemy context)
    {
        if(_bossMode)
        {
            //패턴 종료
        }
    }
}