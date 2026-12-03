using System.Collections.Generic;
using System.Linq;
using CatMergeTown.UI;
using Coffee.UIEffects;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// UIEffect 셰이더 변형 등록 (12-03). UIEffect v5 는 프로젝트 설정의 ShaderVariantCollection 에 등록된 변형만 빌드에 넣는다.
    /// 우리 연출(UiFx 디졸브·광택)은 코드로만 만들어서 에디터가 자동으로 알 수 없으므로, 같은 설정으로 재질을 만들어 직접 등록한다.
    /// - 메뉴: CatMergeTown/Setup/Register UI Fx Shader Variants
    /// - 조립(Assemble) 단계 "UI 셰이더 연출" 이 자동으로 실행한다.
    /// </summary>
    public static class CatMergeTownUiFxSetup
    {
        [MenuItem("CatMergeTown/Setup/Register UI Fx Shader Variants")]
        public static void RegisterShaderVariants()
        {
            var settings = UIEffectProjectSettings.instance;
            UIEffectProjectSettings.shaderRegistry.InitializeIfNeeded(settings);
            var svc = UIEffectProjectSettings.shaderVariantCollection;
            if (svc == null)
            {
                Debug.LogError("[CMT-UIFX] UIEffect ShaderVariantCollection 을 찾지 못했다.");
                return;
            }

            int added = 0;
            foreach (var v in Variants())
            {
                if (svc.Contains(v)) continue;
                svc.Add(v);
                added++;
            }
            EditorUtility.SetDirty(svc);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CMT-UIFX] UIEffect 셰이더 변형 등록: 새로 {added}개 (전체 {svc.variantCount}개)");
        }

        /// <summary>UiFx 가 실제로 쓰는 셰이더 변형들 (디졸브·광택).</summary>
        public static List<ShaderVariantCollection.ShaderVariant> Variants()
        {
            var result = new List<ShaderVariantCollection.ShaderVariant>();
            var go = new GameObject("UiFxVariantProbe", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var img = CmtImage.CreateSolidImage(go, Color.white); // 재질 키워드만 읽는 임시 그림
                var fx = go.AddComponent<UIEffect>();
                UiFx.ConfigureDissolve(fx);
                fx.transitionRate = 0.5f;
                AddFrom(img, result);
                UiFx.ConfigureShine(fx);
                fx.transitionRate = 0.5f;
                AddFrom(img, result);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
            return result;
        }

        private static void AddFrom(Graphic g, List<ShaderVariantCollection.ShaderVariant> list)
        {
            var mat = g.materialForRendering;
            if (mat == null || mat.shader == null) return;
            var keywords = mat.shaderKeywords.Where(k => !k.Contains("_EDITOR") && !k.Contains("EDITOR_")).ToArray();
            list.Add(new ShaderVariantCollection.ShaderVariant { shader = mat.shader, keywords = keywords });
        }
    }
}
