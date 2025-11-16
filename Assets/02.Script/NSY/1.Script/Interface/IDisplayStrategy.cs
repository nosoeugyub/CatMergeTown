using UnityEngine;
using System.Collections;

public interface IDisplayStrategy
{
    IEnumerator Display(GameObject item, Vector3 startPos, Transform targetSlot, float targetScale);
}