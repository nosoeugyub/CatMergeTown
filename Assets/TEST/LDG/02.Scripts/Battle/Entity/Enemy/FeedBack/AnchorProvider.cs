using UnityEngine;
using static GlobalEnum;

public class AnchorProvider : MonoBehaviour, IHitAnchorProvider
{
    [System.Serializable]
    public struct Anchor
    {
        public HitAnchorType type;
        public Transform transform;
    }

    [SerializeField] private Anchor[] anchors;

    public Vector3 GetHitAnchorPosition(HitAnchorType type)
    {
        foreach (var a in anchors)
        {
            if (a.type == type && a.transform != null)
                return a.transform.position;
        }

        // fallback
        return transform.position;
    }
}