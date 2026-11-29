using System;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// T-051: 한글 TMP 폰트 에셋을 만들고 게임 전체에 적용한다.
    /// 메뉴 CatMergeTown/Setup/Korean TMP Font (All Steps) 한 번이면 아래를 차례로 한다.
    ///   1) TMP Essential Resources(셰이더·TMP Settings)가 없으면 패키지에서 가져와
    ///      Assets/CatMergeTown/ThirdParty/TextMesh Pro 로 옮긴다 (CatMergeTown 폴더 밖에 새 에셋을 두지 않기 위해).
    ///   2) KS X 1001 글자 목록 파일이 없으면 만든다.
    ///   3) NotoSansCJKkr-Regular(T-050, OFL)로 SDF 폰트 에셋을 만든다
    ///      (KS X 1001 한글 2,350자 + ASCII + KS X 1001 1·2행 기호 + 게임 문구에 쓰인 글자). 정적(Static) 아틀라스.
    ///   4) TMP Settings 기본 폰트를 이 에셋으로 바꾼다.
    ///   5) 씬·프리팹에 저장된 TMP_Text 가 있으면 폰트를 이 에셋으로 바꾼다.
    /// 배치 모드: -executeMethod CatMergeTown.Editor.CatMergeTownFontSetup.SetupFromCommandLine
    /// 런타임 글자는 CmtText 가 이 에셋을 Resources 에서 읽어 쓴다.
    /// </summary>
    public static class CatMergeTownFontSetup
    {
        public const string SourceFontPath = "Assets/CatMergeTown/Art/Fonts/NotoSansCJKkr-Regular.otf";
        public const string FontAssetFolder = "Assets/CatMergeTown/Resources/CatMergeTown/Fonts";
        public const string FontAssetName = "CatMergeTownKR SDF";
        public const string FontAssetPath = FontAssetFolder + "/" + FontAssetName + ".asset";

        public const string TmpPackageName = "com.unity.textmeshpro";
        public const string TmpEssentialsDefaultFolder = "Assets/TextMesh Pro";
        public const string ThirdPartyFolder = "Assets/CatMergeTown/ThirdParty";
        public const string TmpEssentialsFolder = ThirdPartyFolder + "/TextMesh Pro";

        // 아틀라스 생성 값 (도구 값 — 게임 수치 아님). 2,700자 안팎이 4096×2048 한 장에 들어가는 크기.
        public const int SamplingPointSize = 40;
        public const int AtlasPadding = 5;
        public const int AtlasWidth = 4096;
        public const int AtlasHeight = 2048;

        private const string PendingKey = "CatMergeTown.FontSetup.PendingAfterImport";

        [MenuItem("CatMergeTown/Setup/Korean TMP Font (All Steps)")]
        public static void SetupAll()
        {
            if (FindTmpSettings() == null)
            {
                if (!ImportTmpEssentials()) return;
                // 가져오기 완료 콜백이 이미 이어서 했으면 끝
                if (!SessionState.GetBool(PendingKey, false)) return;
                // 아직 가져오는 중이면 OnImportCompleted 가 이어서 한다
                if (FindTmpSettings() == null) return;
                SessionState.SetBool(PendingKey, false); // 동기로 끝난 경우 (배치 모드 등)
            }
            ContinueAfterEssentials();
        }

        /// <summary>배치 모드 진입점.</summary>
        public static void SetupFromCommandLine()
        {
            SetupAll();
            if (SessionState.GetBool(PendingKey, false))
                Debug.LogWarning("[CatMergeTown] TMP Essential Resources 가져오기가 끝나지 않았다. 다시 실행할 것.");
        }

        [MenuItem("CatMergeTown/Setup/Korean TMP Font - Rebuild Font Asset Only")]
        public static void RebuildFontAssetOnly()
        {
            if (FindTmpSettings() == null)
            {
                Debug.LogError("[CatMergeTown] TMP Settings 가 없다. 'Korean TMP Font (All Steps)' 를 먼저 실행할 것.");
                return;
            }
            var font = BuildFontAsset();
            if (font == null) return;
            ApplyDefaultFont(font);
            ApplyToSerializedTexts(font);
        }

        private static void ContinueAfterEssentials()
        {
            MoveEssentialsIntoCatMergeTown();
            if (!File.Exists(CatMergeTownFontCharset.ToFullPath(CatMergeTownFontCharset.HangulFile)))
            {
                CatMergeTownFontCharset.WriteKsX1001Files();
                AssetDatabase.Refresh();
            }
            var font = BuildFontAsset();
            if (font == null) return;
            ApplyDefaultFont(font);
            ApplyToSerializedTexts(font);
            Debug.Log($"[CatMergeTown] 한글 TMP 폰트 적용 완료: {FontAssetPath} (글자 {font.characterTable.Count}개)");
        }

        // ───────── 1) TMP Essential Resources ─────────

        public static TMP_Settings FindTmpSettings()
        {
            var guid = AssetDatabase.FindAssets("t:TMP_Settings").FirstOrDefault();
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<TMP_Settings>(AssetDatabase.GUIDToAssetPath(guid));
        }

        private static bool ImportTmpEssentials()
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + TmpPackageName);
            if (info == null)
            {
                Debug.LogError($"[CatMergeTown] {TmpPackageName} 패키지가 없다 (Packages/manifest.json 확인).");
                return false;
            }
            string package = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            if (!File.Exists(package))
            {
                Debug.LogError("[CatMergeTown] TMP Essential Resources 패키지 파일이 없다: " + package);
                return false;
            }
            SessionState.SetBool(PendingKey, true);
            AssetDatabase.ImportPackage(package, false);
            AssetDatabase.Refresh();
            return true;
        }

        [InitializeOnLoadMethod]
        private static void RegisterImportCallback()
        {
            AssetDatabase.importPackageCompleted -= OnImportCompleted;
            AssetDatabase.importPackageCompleted += OnImportCompleted;
            AssetDatabase.importPackageFailed -= OnImportFailed;
            AssetDatabase.importPackageFailed += OnImportFailed;
        }

        private static void OnImportCompleted(string packageName)
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            if (packageName.IndexOf("TMP Essential", StringComparison.OrdinalIgnoreCase) < 0) return;
            SessionState.SetBool(PendingKey, false);
            AssetDatabase.Refresh();
            ContinueAfterEssentials();
        }

        private static void OnImportFailed(string packageName, string error)
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.SetBool(PendingKey, false);
            Debug.LogError($"[CatMergeTown] {packageName} 가져오기 실패: {error}");
        }

        /// <summary>기본 위치(Assets/TextMesh Pro)의 Essentials 를 CatMergeTown/ThirdParty 아래로 옮긴다.</summary>
        public static void MoveEssentialsIntoCatMergeTown()
        {
            if (!AssetDatabase.IsValidFolder(TmpEssentialsDefaultFolder)) return;
            if (AssetDatabase.IsValidFolder(TmpEssentialsFolder))
            {
                Debug.LogWarning($"[CatMergeTown] {TmpEssentialsFolder} 가 이미 있어 {TmpEssentialsDefaultFolder} 를 옮기지 않았다. 하나만 남길 것.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(ThirdPartyFolder)) AssetDatabase.CreateFolder("Assets/CatMergeTown", "ThirdParty");
            string error = AssetDatabase.MoveAsset(TmpEssentialsDefaultFolder, TmpEssentialsFolder);
            if (!string.IsNullOrEmpty(error)) Debug.LogError("[CatMergeTown] TMP Essentials 이동 실패: " + error);
        }

        // ───────── 3) 폰트 에셋 ─────────

        public static TMP_FontAsset BuildFontAsset()
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (source == null)
            {
                Debug.LogError("[CatMergeTown] 원본 폰트가 없다: " + SourceFontPath);
                return null;
            }

            var chars = CatMergeTownFontCharset.FullCharacterSet();

            EnsureFolder(FontAssetFolder);
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(FontAssetPath) != null) AssetDatabase.DeleteAsset(FontAssetPath);

            var font = TMP_FontAsset.CreateFontAsset(source, SamplingPointSize, AtlasPadding, GlyphRenderMode.SDFAA,
                AtlasWidth, AtlasHeight, AtlasPopulationMode.Dynamic, true);
            if (font == null)
            {
                Debug.LogError("[CatMergeTown] TMP_FontAsset.CreateFontAsset 실패 (TMP 셰이더가 없으면 Essentials 부터).");
                return null;
            }
            font.name = FontAssetName;

            // 먼저 디스크에 저장해 두어야 글자를 넣을 때 새 아틀라스 장을 하위 에셋으로 붙일 수 있다.
            AssetDatabase.CreateAsset(font, FontAssetPath);
            font.atlasTextures[0].name = FontAssetName + " Atlas";
            AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
            font.material.name = FontAssetName + " Material";
            AssetDatabase.AddObjectToAsset(font.material, font);

            var unicodes = chars.Select(c => (uint)c).ToArray();
            font.TryAddCharacters(unicodes, out uint[] missing);

            // 여러 장이 된 아틀라스도 하위 에셋으로 붙인다.
            for (int i = 0; i < font.atlasTextures.Length; i++)
            {
                var tex = font.atlasTextures[i];
                if (tex == null || AssetDatabase.Contains(tex)) continue;
                tex.name = $"{FontAssetName} Atlas {i}";
                AssetDatabase.AddObjectToAsset(tex, font);
            }

            // 정적 아틀라스: 원본 폰트 파일(OTF)을 빌드에 넣지 않고, 실행 중 아틀라스가 바뀌지 않는다.
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath);

            if (missing != null && missing.Length > 0)
            {
                var sb = new StringBuilder();
                foreach (var cp in missing) sb.Append(CatMergeTownFontCharset.Describe((int)cp)).Append(' ');
                Debug.LogError($"[CatMergeTown] 원본 폰트에 없는 글자 {missing.Length}개: {sb}");
            }
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        }

        // ───────── 4) TMP 기본 폰트 ─────────

        public static void ApplyDefaultFont(TMP_FontAsset font)
        {
            var settings = FindTmpSettings();
            if (settings == null || font == null) return;
            var so = new SerializedObject(settings);
            var prop = so.FindProperty("m_defaultFontAsset");
            if (prop == null)
            {
                Debug.LogError("[CatMergeTown] TMP Settings 에 m_defaultFontAsset 이 없다 (TMP 버전 확인).");
                return;
            }
            prop.objectReferenceValue = font;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        // ───────── 5) 씬·프리팹에 저장된 TMP_Text ─────────

        public static void ApplyToSerializedTexts(TMP_FontAsset font)
        {
            if (font == null) return;

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/CatMergeTown" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || !asset.GetComponentsInChildren<TMP_Text>(true).Any(t => t.font != font)) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) t.font = font;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/CatMergeTown" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var loaded = EditorSceneManager.GetSceneByPath(path);
                bool wasLoaded = loaded.IsValid() && loaded.isLoaded;
                var scene = wasLoaded ? loaded : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                bool changed = false;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t.font == font) continue;
                    t.font = font;
                    EditorUtility.SetDirty(t);
                    changed = true;
                }
                if (changed) EditorSceneManager.SaveScene(scene);
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void EnsureFolder(string assetFolder)
        {
            var parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
