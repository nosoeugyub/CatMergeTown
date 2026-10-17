using System.Collections;
using UnityEngine;

namespace IdleRpg
{
    /// <summary>임시 화살 연출. 진짜 이펙트(Hovl Studio 등)로 교체 예정.</summary>
    public static class ArrowFx
    {
        private static Material arrowMaterial;

        public static IEnumerator Fly(Vector3 from, Vector3 to, float duration)
        {
            GameObject arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arrow.name = "Arrow (temp)";
            Object.Destroy(arrow.GetComponent<Collider>());
            arrow.transform.localScale = new Vector3(0.05f, 0.05f, 0.45f);
            if (arrowMaterial == null) arrowMaterial = PrototypeVisuals.MakeMaterial(new Color(0.95f, 0.9f, 0.7f));
            arrow.GetComponent<Renderer>().sharedMaterial = arrowMaterial;

            float t = 0f;
            Vector3 prev = from;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(0.01f, duration);
                Vector3 pos = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.6f;
                arrow.transform.position = pos;
                if ((pos - prev).sqrMagnitude > 0.0001f) arrow.transform.rotation = Quaternion.LookRotation(pos - prev);
                prev = pos;
                yield return null;
            }
            Object.Destroy(arrow);
        }
    }
}
