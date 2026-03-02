
using UnityEngine;

public interface IDamageable
{
    Vector3 Position { get; }

    bool IsDead { get; } //사망 여부 확인용
    void TakeDamage(float damage);

    void TakeHeal(float healAmount);
}