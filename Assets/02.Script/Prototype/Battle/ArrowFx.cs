using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IdleRpg
{
    /// <summary>임시 투사체 연출(화살/마법구). 진짜 이펙트(Hovl Studio 등)로 교체 예정.</summary>
    public static class ArrowFx
    {
        private static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        public static IEnumerator Fly(Vector3 from, Vector3 to, float duration, Color color, bool orb)
        {
            GameObject shot = GameObject.CreatePrimitive(orb ? PrimitiveType.Sphere : PrimitiveType.Cube);
            shot.name = orb ? "Orb (temp)" : "Arrow (temp)";
            Object.Destroy(shot.GetComponent<Collider>());
            shot.transform.localScale = orb ? Vector3.one * 0.28f : new Vector3(0.05f, 0.05f, 0.45f);
            if (!materials.TryGetValue(color, out Material material))
            {
                material = PrototypeVisuals.MakeMaterial(color);
                materials[color] = material;
            }
            shot.GetComponent<Renderer>().sharedMaterial = material;
            // 쏜 유닛이 비행 중 파괴되면 코루틴이 끊기므로 안전하게 자동 삭제도 걸어둔다
            Object.Destroy(shot, duration + 0.5f);

            float arc = orb ? 0.2f : 0.6f;
            float t = 0f;
            Vector3 prev = from;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(0.01f, duration);
                Vector3 pos = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * arc;
                shot.transform.position = pos;
                if ((pos - prev).sqrMagnitude > 0.0001f) shot.transform.rotation = Quaternion.LookRotation(pos - prev);
                prev = pos;
                yield return null;
            }
            if (shot != null) Object.Destroy(shot);
        }
    }
}
