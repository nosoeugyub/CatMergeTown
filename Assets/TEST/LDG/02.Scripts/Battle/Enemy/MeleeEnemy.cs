using System;
using UnityEngine;
using UnityEngine.ProBuilder.MeshOperations;

[RequireComponent(typeof(SteeringMovement))]
public class MeleeEnemy : Enemy
{
    private Transform wayPoint;

    public void SetWayPoint(Transform wayPoint)
    {
        this.wayPoint = wayPoint;

        movement.SetDestination(wayPoint.transform.position);

        //무기 착용 상태에따라 상태 분기
        ChaseTarget(wayPoint);
    }

    protected override void Update()
    {
        //base.Update();
    }

    protected virtual void FixedUpdate()
    {
        stateMachine.FixedUpdate();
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

    public override void Move()
    {
        movement.SetTacticalTarget(target, canAttack);
    }



}