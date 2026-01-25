
using UnityEngine;
using static GlobalEnum;

public interface IGetAnchorPosition
{
    public Vector3 GetAnchorPosition(BodyPoint point);

    public Vector3 GetRandomAnchorPosition();
}