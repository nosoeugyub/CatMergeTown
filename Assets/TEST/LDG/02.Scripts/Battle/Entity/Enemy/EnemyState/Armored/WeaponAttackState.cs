using System.Collections;
using UnityEngine;


public class WeaponAttackState : IState<Enemy>
{
    // 무기 스탯 정보를 담을 변수
    private WeaponStat weaponData;
    private Transform _target;

    // 쿨타임 계산을 위한 타이머
    private float _timer;


    public WeaponAttackState()
    {

    }

    // 생성자: 타겟과 무기 정보를 초기화합니다.
    public WeaponAttackState(Enemy enemy, Transform target)
    {
        this._target = target;

        // 현재 적이 들고 있는 무기의 Status를 가져옵니다.
        if (enemy.CurrentWeapon != null)
        {
            this.weaponData = enemy.CurrentWeapon.GetStatus();

            if (!enemy.CurrentWeapon.IsRangedWeapon())
            {
                enemy.CharacterAnimator.SetBool("IsRanged", false);
            }
            else
            {
                enemy.CharacterAnimator.SetBool("IsRanged", true);
            }


        }
        else
        {
            Debug.LogWarning("무기 없음");
        }
    }

    public void Enter(Enemy context)
    {
        //Debug.Log("무기 공격 상태 돌입");
        _timer = 0f;
    }

    public void Excute(Enemy context)
    {
        if (_target == null) return;

        context.transform.LookAt(context.Target);

        // 1. 거리 계산
        float distance = Vector3.Distance(context.transform.position, _target.position);

        // 무기 사거리보다 멀어지면 다시 추적(Move) 상태로 전환
        // WeaponData가 null일 경우를 대비해 안전장치를 두는 것이 좋습니다.
        float range = weaponData.AttackRange;

        if (distance > range)
        {
            context.StateMachine.ChangeState(new ArmoredMoveState());
            return;
        }

        // 2. 공격 쿨타임 계산 및 실행
        float coolTime = weaponData.AttackCoolTime;

        if (_timer >= coolTime)
        {
            // 애니메이션 트리거

            context.CharacterAnimator.SetTrigger("Attack");

            //현재 애니메이션 파일이 임포트되지 않아서 단순 호출로 대체
            context.Attack();


            // 공격 후 타이머 차감 (누적 오차 방지) 혹은 0으로 초기화
            _timer -= coolTime;
        }

        // 시간 누적
        _timer += Time.deltaTime;
    }

    public void Exit(Enemy Context)
    {
        //Debug.Log("무기 공격 상태 종료");
        // 필요하다면 공격 애니메이션을 캔슬하거나 리셋하는 로직 추가
    }
}
