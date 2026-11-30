using CatMergeTown.UI;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 글자 넘침 방지 설정 에셋 (T-052). 런타임이 Resources 로 읽으므로 Resources 아래에 만든다.
    /// 에셋이 없어도 코드 기본값(TextFitConfig.DefaultRules)으로 같은 동작을 하지만, 값을 고칠 때는 에셋을 만들어 고친다.
    /// </summary>
    public static class CatMergeTownTextFitSetup
    {
        public const string AssetPath = CatMergeTownSceneBuilder.Root + "/Resources/" + TextFitConfig.ResourcePath + ".asset";

        [MenuItem("CatMergeTown/Setup/Text Fit Config")]
        public static void CreateMenu()
        {
            var config = EnsureAsset();
            Selection.activeObject = config;
            Debug.Log($"[CatMergeTown] 글자 넘침 설정: {AssetPath} (최소 {config.readableMinSize}, 칸별 규칙 {config.rules.Count}개)");
        }

        /// <summary>설정 에셋을 찾고 없으면 기본값으로 만든다. 이미 있으면 빠진 칸별 규칙만 기본값으로 채운다.</summary>
        public static TextFitConfig EnsureAsset()
        {
            var config = AssetDatabase.LoadAssetAtPath<TextFitConfig>(AssetPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<TextFitConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
            }
            else
            {
                bool changed = false;
                foreach (var rule in TextFitConfig.DefaultRules())
                {
                    if (config.TryGetRule(rule.slot, out _)) continue;
                    config.rules.Add(rule);
                    changed = true;
                }
                if (changed) EditorUtility.SetDirty(config);
            }
            AssetDatabase.SaveAssets();
            TextFitConfig.ResetActive();
            return config;
        }
    }
}
