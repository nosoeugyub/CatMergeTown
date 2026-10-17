using UnityEngine;

namespace IdleRpg
{
    /// <summary>에디터 빌더와 런타임이 같이 쓰는 비주얼 헬퍼.</summary>
    public static class PrototypeVisuals
    {
        public static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = new Material(shader) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            return material;
        }

        /// <summary>렌더러 바운드 기준으로 오브젝트 높이를 targetHeight에 맞춘다. 에셋마다 스케일이 달라서 필요.</summary>
        public static float FitToHeight(GameObject root, float targetHeight)
        {
            if (!TryGetBounds(root, out Bounds bounds) || bounds.size.y < 0.0001f) return 1f;
            float factor = targetHeight / bounds.size.y;
            root.transform.localScale *= factor;
            return factor;
        }

        public static bool TryGetBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (!found)
                {
                    bounds = r.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            return found;
        }

        public static GameObject MakeFallbackUnit(string name, Color color, float height)
        {
            GameObject unit = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            unit.name = name;
            Object.DestroyImmediate(unit.GetComponent<Collider>());
            unit.GetComponent<Renderer>().sharedMaterial = MakeMaterial(color);
            unit.transform.localScale = new Vector3(height * 0.45f, height * 0.5f, height * 0.45f);
            // 캡슐 피벗이 중앙이라 자식으로 감싸서 발 기준으로 맞춘다
            GameObject root = new GameObject(name);
            unit.transform.SetParent(root.transform, false);
            unit.transform.localPosition = Vector3.up * height * 0.5f;
            return root;
        }
    }
}
