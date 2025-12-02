
using UnityEngine;

public interface IDamagable
{
    Vector3 Position { get; }

    void TakeDamage(int damage);
}