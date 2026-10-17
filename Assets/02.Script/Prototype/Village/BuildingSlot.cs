using System.Collections;
using UnityEngine;

namespace IdleRpg
{
    public enum BuildingType
    {
        Inn,
        Workshop,
    }

    /// <summary>마을 건물 한 칸. 폐허/복구 비주얼만 토글하고, 비용·효과는 IdleGameManager가 관리한다.</summary>
    public sealed class BuildingSlot : MonoBehaviour
    {
        [SerializeField] private BuildingType type;
        [SerializeField] private string displayName = "여관";
        [SerializeField] private GameObject ruinedVisual;
        [SerializeField] private GameObject restoredVisual;
        [SerializeField] private ParticleSystem repairFx;

        public BuildingType Type => type;
        public string DisplayName => displayName;
        public bool IsRepaired { get; private set; }

        public void Setup(BuildingType buildingType, string label, GameObject ruined, GameObject restored)
        {
            type = buildingType;
            displayName = label;
            ruinedVisual = ruined;
            restoredVisual = restored;
        }

        public void SetRepaired(bool repaired, bool animate)
        {
            IsRepaired = repaired;
            if (ruinedVisual != null) ruinedVisual.SetActive(!repaired);
            if (restoredVisual != null)
            {
                restoredVisual.SetActive(repaired);
                if (repaired && animate) StartCoroutine(PopIn(restoredVisual.transform));
            }
            if (repaired && animate && repairFx != null) repairFx.Play();
        }

        private static IEnumerator PopIn(Transform target)
        {
            Vector3 finalScale = target.localScale;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.45f;
                // easeOutBack
                float c = 1.70158f;
                float p = t - 1f;
                float k = 1f + (c + 1f) * p * p * p + c * p * p;
                target.localScale = new Vector3(finalScale.x, finalScale.y * Mathf.Max(0.01f, k), finalScale.z);
                yield return null;
            }
            target.localScale = finalScale;
        }
    }
}
