using System;
using UnityEngine;
using UnityEngine.ProBuilder.MeshOperations;

public class MeleeEnemy : Enemy
{
    //지금은 기존 적 클래스랑 코드 똑같아요

    //Enemy클래스 내의 Awake에서 적 정보 초기화를 진행해서 여기에서 한번 더 변경해도 괜찮을 것 같음
    private Transform wayPoint;

    public void SetWayPoint(Transform wayPoint)
    {
        this.wayPoint = wayPoint;

        //무기 착용 상태에따라 상태 분기
        ChaseTarget(wayPoint);
    }

    public override void SetAttackPermission(bool _attack)
    {
        if (_attack == false)
        {
            canAttack = _attack;

            if (StateMachine.CurrentState.GetType() != typeof(IdleState))
            {
                stateMachine.ChangeState(new IdleState());
            }
        }
        else
        {
            if (canAttack != _attack)
            {
                canAttack = _attack;

                if (CurrentWeapon != null)
                {
                    stateMachine.ChangeState(new WeaponAttackState());
                }
                else
                {
                    stateMachine.ChangeState(new NoneWeaponAttackState());
                }

            }

        }

        if (canAttack != _attack)
        {
            canAttack = _attack;

            if (_attack == true)
            {
                if (CurrentWeapon != null)
                {
                    stateMachine.ChangeState(new WeaponAttackState());
                }
                else
                {
                    stateMachine.ChangeState(new NoneWeaponAttackState());
                }
            }
            else
            {
                stateMachine.ChangeState(new IdleState());
            }
        }
    }
}