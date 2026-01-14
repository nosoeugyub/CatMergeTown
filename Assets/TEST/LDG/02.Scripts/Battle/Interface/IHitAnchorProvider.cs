using UnityEngine;
using static GlobalEnum;


public interface IHitAnchorProvider
{
    Vector3 GetHitAnchorPosition(HitAnchorType type);
}