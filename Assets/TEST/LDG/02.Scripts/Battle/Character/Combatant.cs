
using System;

public abstract class Combatant : BaseCharacter, IDamagable
{
    protected bool isDead = false;

    public abstract void Attack();

    public void TakeDamage(int damage)
    {
        Status.TakeDamage(damage);

        //피격 애니메이션 발동

        if (Status.Hp <= 0)
        {
            Die();
        }
    }
}