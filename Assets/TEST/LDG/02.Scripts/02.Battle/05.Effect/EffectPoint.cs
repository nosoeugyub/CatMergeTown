using UnityEngine;
using static GlobalEnum;

public class EffectPoint : MonoBehaviour
{
    [field : SerializeField] public WeaponType type { get; private set; }
}