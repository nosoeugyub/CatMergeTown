using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 씬·프리팹에 저장된 Image 설정을 규격표(Art/README_ResourceSpec.md §3)에 맞춘다 (T-073).
    ///   - Border 가 있는 스프라이트(버튼·패널·팝업·카드·슬롯·HUD 바) → Sliced
    ///   - 아이템·생산기·증강 아이콘과 증강 카드 틀(Art/Items · Art/Augments) → Simple + Preserve Aspect
    /// 화면 코드는 CmtImage 로 처음부터 맞게 만들고, 이 도구는 이미 저장된 오브젝트를 다시 맞추는 안전망이다.
    /// 씬 조립(CatMergeTownSceneAssembler)의 마지막 단계로 실행된다. 맞는 Image 는 건드리지 않으므로 여러 번 실행해도 파일이 더 바뀌지 않는다.
    /// - 메뉴: CatMergeTown/Setup/Apply Image Settings (Sliced · Preserve Aspect)
    /// </summary>
    public static class CatMergeTownImageSettings
    {
        /// <summary>이 폴더의 그림을 쓰는 Image 는 아이콘 규칙(Simple + Preserve Aspect)을 따른다.</summary>
        public static readonly string[] IconFolders =
        {
            CatMergeTownSceneBuilder.Root + "/Art/Items/",
            CatMergeTownSceneBuilder.Root + "/Art/Augments/",
        };

        public static bool IsIconSprite(Sprite sprite)
        {
            if (sprite == null) return false;
            var path = AssetDatabase.GetAssetPath(sprite);
            return !string.IsNullOrEmpty(path) && IconFolders.Any(f => path.StartsWith(f, StringComparison.Ordinal));
        }

        /// <summary>Image 하나를 규칙에 맞춘다. 바꿨으면 true.</summary>
        public static bool Fix(Image img)
        {
            if (img == null || img.sprite == null) return false;
            bool changed = false;
            if (IsIconSprite(img.sprite))
            {
                if (img.type != Image.Type.Simple) { img.type = Image.Type.Simple; changed = true; }
                if (!img.preserveAspect) { img.preserveAspect = true; changed = true; }
            }
            else if (CmtImage.HasBorder(img.sprite))
            {
                if (img.type != Image.Type.Sliced) { img.type = Image.Type.Sliced; changed = true; }
                if (img.preserveAspect) { img.preserveAspect = false; changed = true; }
            }
            if (changed) EditorUtility.SetDirty(img);
            return changed;
        }

        /// <summary>root 아래 모든 Image (꺼진 것 포함) 를 맞춘다. 바꾼 개수.</summary>
        public static int ApplyTo(GameObject root) =>
            root == null ? 0 : root.GetComponentsInChildren<Image>(true).Count(img => Fix(img));

        public static int ApplyTo(Scene scene) => scene.GetRootGameObjects().Sum(go => ApplyTo(go));

        /// <summary>CatMergeTown 폴더의 모든 프리팹을 맞춘다. 바꾼 Image 개수.</summary>
        public static int ApplyToPrefabs()
        {
            int total = 0;
            foreach (var path in PrefabPaths())
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int n = ApplyTo(root);
                    if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                    total += n;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            return total;
        }

        public static List<string> PrefabPaths() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { CatMergeTownSceneBuilder.Root })
                .Select(AssetDatabase.GUIDToAssetPath).ToList();

        /// <summary>메인 씬과 프리팹을 맞추고 저장한다 (씬 조립 단계).</summary>
        public static void ApplyToMainSceneAndPrefabs()
        {
            var scene = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
                scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            int inScene = ApplyTo(scene);
            if (inScene > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            int inPrefabs = ApplyToPrefabs();
            Debug.Log($"[CatMergeTown] Image 설정 맞춤 (T-073): 씬 {inScene}개 · 프리팹 {inPrefabs}개 수정");
        }

        [MenuItem("CatMergeTown/Setup/Apply Image Settings (Sliced · Preserve Aspect)")]
        public static void ApplyFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ApplyToMainSceneAndPrefabs();
        }
    }
}
